//
// Client-side view: the parts' name panels and the screens' lit faces, near the local player.
//

/// <summary>
/// One slot of the panel pool: a world-text object (never saved, never networked), the object it
/// currently names (or none), the text it was last given, and the refresh it was last confirmed
/// on.
/// </summary>
public sealed class CircuitLookPanelSlot
{
	/// <summary>
	/// The panel object (a child of the pool, made hidden and enabled while in use).
	/// </summary>
	public GameObject Holder;

	/// <summary>
	/// Its world text.
	/// </summary>
	public TextRenderer Text;

	/// <summary>
	/// The object this panel currently shows, or Guid.Empty when free.
	/// </summary>
	public Guid Owner;

	/// <summary>
	/// The text last given (so a change is the only thing that rebuilds the scope).
	/// </summary>
	public string Shown;
	public Color Colour;
	public float FontSize;
	public bool Screen;

	/// <summary>
	/// The refresh this panel was last confirmed on (the stalest one is stolen first).
	/// </summary>
	public int Seen;
}

/// <summary>
/// One pooled panel of world text for everything Circuit writes near the player: a part's name on
/// its face, or, for a screen near the player, its live content (the text screen's text, the
/// console's lines). At most <see cref="MaxPanels"/> exist for the whole scene, shared round the
/// parts within <see cref="Distance"/> of the camera (about 12 metres) — never one panel per part
/// for the whole map. Panels are made once, hidden and re-assigned as the player moves; nothing is
/// networked and nothing is saved. Without a view (a dedicated server, a cameraless editor) it
/// draws nothing, like the wire drawer.
/// <para>
/// Each refresh visits at most <see cref="RefreshPerFrame"/> registered component objects (round
/// robin, the wire drawer's pattern), shows a panel for each one near enough, and frees the
/// panels whose parts stopped being visited. A screen with content shows its face instead of its
/// name; a digital screen keeps its name (its pixels are drawn on its amber face by the screen
/// itself). Tests drive <see cref="Refresh"/> and read <see cref="TextFor"/> and
/// <see cref="ShownCount"/>, so nothing depends on this component's OnUpdate being run.
/// </para>
/// </summary>
public sealed class CircuitLookPanels : Component
{
	/// <summary>
	/// The panels object's name.
	/// </summary>
	public const string ObjectName = "circuit_look_panels";

	/// <summary>
	/// How many panels exist for the whole scene.
	/// </summary>
	public const int MaxPanels = 48;

	/// <summary>
	/// How far from the camera a part gets a panel, in units (about 12 metres).
	/// </summary>
	public const float Distance = 500;

	/// <summary>
	/// How many registered parts are tested against <see cref="Distance"/> per refresh.
	/// </summary>
	public const int RefreshPerFrame = 128;

	/// <summary>
	/// The panel transform's scale (the font sizes are relative to this, like the chip label).
	/// </summary>
	public const float PanelScale = 0.25f;

	readonly List<CircuitLookPanelSlot> panels = new();
	readonly Dictionary<Guid, CircuitLookPanelSlot> byOwner = new();
	readonly List<GameObject> targets = new();
	int registryStamp = -1;
	int cursor;
	int frame;

	/// <summary>
	/// The scene's panel pool, made if there isn't one. Hidden, unsaved and unnetworked; on a
	/// machine without a view (a dedicated server) the pool object is made too, like the wire
	/// drawer's, but no panel ever is and its refresh returns at once, so nothing is drawn.
	/// </summary>
	public static CircuitLookPanels Ensure( Scene scene )
	{
		if ( scene is null ) return null;

		var existing = scene.GetAll<CircuitLookPanels>().FirstOrDefault();
		if ( existing.IsValid() ) return existing;

		var go = new GameObject( true, ObjectName );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<CircuitLookPanels>();
	}

	protected override void OnUpdate() => Refresh();

	/// <summary>
	/// One refresh: visit a slice of the registered parts, give each near one its panel (its face
	/// content, else its name), and free the panels whose parts have not been visited for a whole
	/// cycle. Tests call this directly.
	/// </summary>
	public void Refresh()
	{
		frame++;
		var camera = Game.ActiveScene?.Camera;
		if ( camera is null ) return;

		EnsurePanels();

		var registry = CircuitWireRegistry.State();
		if ( registryStamp != registry.Revision )
		{
			registryStamp = registry.Revision;
			targets.Clear();
			foreach ( var pair in registry.Objects )
			{
				if ( pair.Value.IsValid() ) targets.Add( pair.Value );
			}

			cursor = 0;
		}

		var total = targets.Count;
		var eye = camera.WorldPosition;
		if ( total == 0 )
		{
			FreeFar( eye );
			return;
		}

		var limit = Distance * Distance;
		var viewUp = camera.WorldRotation.Up;
		var visits = Math.Min( RefreshPerFrame, total );
		for ( var i = 0; i < visits; i++ )
		{
			var target = targets[(cursor + i) % total];
			if ( !target.IsValid() || target.IsDestroyed ) continue;

			var position = target.WorldPosition;
			if ( !CircuitPlacement.IsFinite( position ) ) continue;
			if ( position.DistanceSquared( eye ) > limit ) continue;

			Show( target, viewUp );
		}

		cursor = (cursor + visits) % total;

		// Freed by distance, not by visits: a panel whose part went away or was carried out of
		// range hands back at once, however long the round robin over a full server takes.
		FreeFar( eye );
	}

	/// <summary>
	/// What the panels show right now, for tests: the text shown for an object (its name or its
	/// face content), or null when it has no panel.
	/// </summary>
	public string TextFor( GameObject go )
	{
		if ( go is null ) return null;
		return byOwner.TryGetValue( go.Id, out var slot ) ? slot.Shown : null;
	}

	/// <summary>
	/// How many panels are showing something now.
	/// </summary>
	public int ShownCount
	{
		get
		{
			var count = 0;
			for ( var i = 0; i < panels.Count; i++ )
			{
				if ( panels[i].Owner != Guid.Empty ) count++;
			}

			return count;
		}
	}

	// Gives <paramref name="target"/> its panel: the face content of a screen with something to
	// show, else the part's name, positioned just off the face the player sees when placing it.
	void Show( GameObject target, Vector3 viewUp )
	{
		var component = target.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		if ( component is null ) return;

		var look = CircuitLooks.Find( component.CatalogId );
		if ( look is null ) return;

		string text;
		Color color;
		float font;
		var lift = 0f;
		var faceContent = false;

		if ( look.Face != CircuitLookFace.None && component is CircuitScreen screen && !string.IsNullOrEmpty( screen.Shown ) )
		{
			// The lit face: its live content, centred on the face. The screen's own colour
			// setting wins; at its default the console shows terminal green, the text screen white.
			text = screen.Shown;
			faceContent = true;
			color = look.Face == CircuitLookFace.Console && screen.Colour == Color.White ? look.FaceColor : screen.Colour;
			font = look.Face == CircuitLookFace.Console ? 8 : Math.Max( 4, screen.TextSize );
		}
		else
		{
			// The name; on a screen it sits above where the face would light.
			text = look.Name;
			color = CircuitLooks.NameColor;
			font = look.NameSize;
			if ( component is CircuitDigitalScreen digital )
				lift = Math.Max( look.Size.z, digital.Width ) * 0.5f + font * PanelScale;
			else if ( look.Face != CircuitLookFace.None ) lift = look.Size.z * 0.42f;
		}

		var slot = SlotFor( target.Id, component is CircuitScreen );
		if ( slot is null ) return;

		var transform = target.WorldTransform;
		var outOffset = look.Size.y * 0.5f + 0.5f;
		// The whole sphere conveys the signal. Keep its name above the silhouette
		// in the view even when the mounting surface turns the part sideways.
		var position = component is CircuitLamp || component is CircuitIndicator
			? transform.Position + viewUp * (look.Size.z * 0.5f + font * PanelScale)
			: transform.Position + transform.Rotation.Forward * outOffset + transform.Rotation.Up * lift;
		if ( !CircuitPlacement.IsFinite( position ) ) return;

		if ( slot.Shown != text || slot.Colour != color || slot.FontSize != font )
		{
			slot.Shown = text;
			slot.Colour = color;
			slot.FontSize = font;
			slot.Text.TextScope = new TextRendering.Scope( text, color, font );
		}

		// A billboard pivots through the screen housing at oblique viewing angles.
		// Keep live text parallel to its face. Restore billboarding when a slot shows a name.
		var billboard = faceContent ? TextRenderer.BillboardMode.None : TextRenderer.BillboardMode.Always;
		if ( slot.Text.Billboard != billboard ) slot.Text.Billboard = billboard;
		slot.Holder.WorldTransform = new Transform( position, faceContent ? Rotation.LookAt( -transform.Rotation.Forward, transform.Rotation.Up ) : Rotation.Identity, PanelScale );
		slot.Seen = frame;
	}

	// The slot showing this object, taking a free one or stealing the one whose part is
	// furthest behind on its round-robin visit (its stamp says it was confirmed longest ago).
	CircuitLookPanelSlot SlotFor( Guid id, bool screen )
	{
		if ( byOwner.TryGetValue( id, out var mine ) ) return mine;

		CircuitLookPanelSlot oldest = null;
		for ( var i = 0; i < panels.Count; i++ )
		{
			var slot = panels[i];
			if ( slot.Owner == Guid.Empty )
			{
				byOwner[id] = slot;
				slot.Owner = id;
				slot.Screen = screen;
				slot.Shown = null;
				if ( !slot.Holder.Enabled ) slot.Holder.Enabled = true;
				return slot;
			}

			// A nearby gate label must never evict the live text of a screen.
			if ( slot.Screen && !screen ) continue;
			if ( oldest is null || (oldest.Screen && !slot.Screen)
				|| (oldest.Screen == slot.Screen && slot.Seen < oldest.Seen) ) oldest = slot;
		}

		// All busy: take the stalest (the pool is a ring over whatever is nearest the player).
		if ( oldest is null ) return null;

		byOwner.Remove( oldest.Owner );
		byOwner[id] = oldest;
		oldest.Owner = id;
		oldest.Screen = screen;
		oldest.Shown = null;
		return oldest;
	}

	// Match the refresh radius exactly. Outside it the panel no longer follows its part.
	void FreeFar( Vector3 eye )
	{
		var limitSq = Distance * Distance;

		for ( var i = panels.Count - 1; i >= 0; i-- )
		{
			var slot = panels[i];
			if ( slot.Owner == Guid.Empty ) continue;

			var owner = CircuitWireRegistry.Find( slot.Owner );
			var gone = owner is null || owner.IsDestroyed;
			if ( !gone )
			{
				var position = owner.WorldPosition;
				gone = !CircuitPlacement.IsFinite( position ) || position.DistanceSquared( eye ) > limitSq;
			}

			if ( !gone ) continue;

			var id = slot.Owner;
			slot.Holder.Enabled = false;
			slot.Owner = Guid.Empty;
			slot.Shown = null;
			byOwner.Remove( id );
		}
	}

	// Makes the pool once, on the first refresh with a view (panel objects are children, so they
	// die with the pool; nothing is made on a dedicated server).
	void EnsurePanels()
	{
		if ( panels.Count > 0 ) return;

		for ( var i = 0; i < MaxPanels; i++ )
		{
			var holder = new GameObject( GameObject, true, ObjectName + "_" + i );
			holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			holder.Enabled = false;

			var slot = new CircuitLookPanelSlot
			{
				Holder = holder,
				Text = holder.AddComponent<TextRenderer>(),
				Owner = Guid.Empty,
				Shown = null,
				Seen = 0
			};
			slot.Text.Billboard = TextRenderer.BillboardMode.Always;
			panels.Add( slot );
		}
	}
}
