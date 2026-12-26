//
// Client-side readouts for nearby Circuit parts.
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
	public Guid PartId;

	/// <summary>
	/// The text last given (so a change is the only thing that rebuilds the scope).
	/// </summary>
	public string Shown;
	public Color Colour;
	public float FontSize;
	public bool Screen;
	public bool Outlined;
	public Vector2 GlassExtent;

	// One optional history renderer per slot, allocated only after a graph has samples.
	// It follows the holder's lifetime, including panel eviction and scene teardown.
	public TextRenderer Trace;
	public Vector2 TraceExtent;
	public bool Graph;

	public void HideGraph()
	{
		if ( !Graph ) return;
		Graph = false;
		if ( Trace.IsValid() ) Trace.GameObject.Enabled = false;
		Shown = null;
	}

	public void ShowGraph( string content, int line, Color color, float font, Vector3 center, Rotation face, float width, float height )
	{
		if ( !Graph || Shown != content || Colour != color || FontSize != font )
		{
			var reading = content.Substring( 0, line );
			var samples = content.Substring( line + 1 );
			if ( !Graph || Colour != color || FontSize != font || Text.TextScope.Text != reading )
			{
				Text.TextScope = new TextRendering.Scope( reading, color, font );
				GlassExtent = Text.TextScope.Measure();
			}
			if ( samples.Length > 0 )
			{
				if ( !Trace.IsValid() )
				{
					var child = new GameObject( Holder, true, "circuit_graph_trace" );
					child.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
					child.NetworkMode = NetworkMode.Never;
					Trace = child.AddComponent<TextRenderer>();
					Trace.Billboard = TextRenderer.BillboardMode.None;
				}
				Trace.TextScope = new TextRendering.Scope( samples, color, font );
				TraceExtent = Trace.TextScope.Measure();
				Trace.GameObject.Enabled = true;
			}
			else if ( Trace.IsValid() ) Trace.GameObject.Enabled = false;
			Graph = true;
			Shown = content;
			Colour = color;
			FontSize = font;
			Text.Billboard = TextRenderer.BillboardMode.None;
		}

		// Keep the number independent of history length. Leave a gap between the two bands.
		var shift = face.Up * (height * 0.22f);
		var band = height * 0.40f;
		var scale = Math.Min( CircuitLookPanels.PanelScale, Math.Min( width / Math.Max( 1f, GlassExtent.x ), band / Math.Max( 1f, GlassExtent.y ) ) );
		Holder.WorldTransform = new Transform( center + shift, face, scale );
		if ( Trace.IsValid() && Trace.GameObject.Enabled )
		{
			var fit = Math.Min( width / Math.Max( 1f, TraceExtent.x ), band / Math.Max( 1f, TraceExtent.y ) );
			Trace.GameObject.WorldTransform = new Transform( center - shift, face, Math.Min( CircuitLookPanels.PanelScale, fit ) );
		}
	}

	/// <summary>
	/// The refresh this panel was last confirmed on (the stalest one is stolen first).
	/// </summary>
	public int Seen;
}

/// <summary>
/// A bounded pool for screen content and instrument readings.
/// Active slots are shared by nearby parts.
/// At most <see cref="MaxPanels"/> exist for the whole scene, shared round the
/// parts within <see cref="Distance"/> of the camera (about 12 metres) — never one panel per part
/// for the whole map. Panels are made once, hidden and re-assigned as the player moves; nothing is
/// networked and nothing is saved. Without a view (a dedicated server, a cameraless editor) it
/// draws nothing, like the wire drawer.
/// <para>
/// Each refresh visits at most <see cref="RefreshPerFrame"/> registered components and frees
/// panels whose parts stopped being visited. Digital screens draw their own pixels.
/// Tests drive <see cref="Refresh"/> and read <see cref="TextFor"/> and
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

	/// <summary>Next local refresh, independent of slot allocation and distance.</summary>
	public int NextRefresh => frame + 1;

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
		var visits = Math.Min( RefreshPerFrame, total );
		for ( var i = 0; i < visits; i++ )
		{
			var target = targets[(cursor + i) % total];
			if ( !target.IsValid() || target.IsDestroyed ) continue;

			var position = target.WorldPosition;
			if ( !CircuitPlacement.IsFinite( position ) ) continue;
			if ( position.DistanceSquared( eye ) > limit ) continue;

			Show( target );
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

	/// <summary>Release this component's reading immediately, even outside the current slice.</summary>
	public void Retire( Guid owner, Guid partId )
	{
		if ( byOwner.TryGetValue( owner, out var slot ) && slot.PartId == partId ) ClearFace( owner );
	}

	void ClearFace( Guid owner )
	{
		if ( byOwner.TryGetValue( owner, out var idle ) )
		{
			idle.HideGraph();
			if ( idle.Holder.IsValid() ) idle.Holder.Enabled = false;
			idle.Owner = Guid.Empty;
			idle.Shown = null;
			byOwner.Remove( owner );
		}
	}

	// Only live readouts need text. Gate and Chip markings belong to their meshes.
	void Show( GameObject target )
	{
		var component = target.Components.Get<CircuitComponent>( FindMode.Enabled | FindMode.InSelf );
		if ( component is null || component.FirstPanelRefresh == frame ||
			component is CircuitMonitor || component is CircuitFeedCamera || component is CircuitKeypad ||
			component is CircuitButton || component is CircuitLamp || component is CircuitIndicator ||
			component is CircuitDigitalScreen || component is CircuitChipComponent ||
			component.CatalogId == "chip" || component.CatalogId?.StartsWith( "gate." ) == true )
		{
			ClearFace( target.Id );
			return;
		}

		var renderer = target.Components.Get<ModelRenderer>( FindMode.Enabled | FindMode.InSelf );
		var model = renderer?.Model;
		var look = CircuitLooks.Find( component.CatalogId, CircuitDistrict.Read( target ) );
		if ( look is null || model is null || model.IsError || model.Name != look.ModelPath )
		{
			ClearFace( target.Id );
			return;
		}

		string text;
		Color color;
		float font;
		var scale = PanelScale;
		if ( component is CircuitScreen screen )
		{
			if ( screen.Dark )
			{
				ClearFace( target.Id );
				return;
			}
			var idle = string.IsNullOrEmpty( screen.Shown );
			text = idle ? look.Name : screen.Shown;
			color = idle || (look.Face == CircuitLookFace.Console && screen.Ink == Color.White)
				? look.FaceColor : screen.Ink;
			font = idle ? look.NameSize : Math.Max( 4, screen.InkSize );
			if ( screen is CircuitConsoleScreen )
			{
				font = 32f;
				scale = 2.5f * (idle ? 1f : screen.InkSize / 16f) / font;
			}
		}
		else
		{
			text = component is CircuitSoundEmitter speaker ? (speaker.Audible ? "PLAY" : "") : component.FieldText;
			if ( string.IsNullOrEmpty( text ) )
			{
				ClearFace( target.Id );
				return;
			}
			font = 32;
			color = new Color( 0.52f, 1f, 0.71f );
		}

		var transform = target.WorldTransform;
		var normal = transform.Rotation.Forward;
		var up = transform.Rotation.Up;
		var shape = model.Bounds;
		var size = shape.Size;
		var y = 0f;
		var z = 0f;
		var depth = shape.Center.x + size.x * 0.5f;
		var width = size.y - 2.48f;
		var height = size.z * 0.34f;
		if ( component is CircuitScreen )
		{
			y = shape.Center.y;
			z = shape.Center.z + CircuitTvSize.GlassUp;
			width = size.y - 1.4f;
			height = size.z - CircuitTvSize.GlassTrim;
		}
		else if ( component is CircuitTargetFinder || component is CircuitRanger )
		{
			width = 4.15f; height = 0.72f; z = -1.87f; depth = 0.9515f;
		}
		else if ( component is CircuitWeldLatch ) { width = 4f; height = 0.92f; z = -1.89f; depth = 0.789f; }
		else if ( component is CircuitWeight ) { width = 4.45f; height = 1.65f; depth = 2.319f; }
		else if ( component is CircuitNumpadInput || component is CircuitNumpadOutput || component is CircuitPodController )
		{ width = 6.65f; height = 1.9f; depth = 0.679f; }
		else if ( component is CircuitWirelessRadio ) depth = 0.774f;
		else if ( component is CircuitHoverball ) { width = 3.48f; height = 1.75f; }
		else if ( component is CircuitFeedCamera ) { width = 1.2f; height = 0.45f; y = -1.79f; z = 1.39f; depth = 2.02f; }
		else if ( component is CircuitSoundEmitter ) { width = 2.3f; height = 1f; }
		else if ( component is CircuitDataPlug || component is CircuitDataSocket ) { width = 1.1f; height = 0.52f; depth = size.x * 0.5f - (component is CircuitDataPlug ? 1.07f : 0.32f); }
		else if ( component is CircuitHydraulicController )
		{
			// Keep the text rectangle inside the round glass. Give short lengths more height.
			width = 1.52f; height = 1.04f; z = 0.72f;
			color = text == "IDLE" ? new Color( 0.86f, 0.93f, 1f ) : new Color( 0.46f, 1f, 0.91f );
		}
		else if ( component is CircuitForcer || component is CircuitVectorThruster )
		{ width = 1.75f; height = 0.65f; }
		var position = transform.PointToWorld( new Vector3( depth, y, z ) ) + normal * 0.035f;
		var glassWidth = width * transform.Scale.y;
		var glassHeight = height * transform.Scale.z;
		if ( !CircuitPlacement.IsFinite( position ) || !(glassWidth > 0 && glassHeight > 0) )
		{
			ClearFace( target.Id );
			return;
		}

		var slot = SlotFor( target.Id, component );
		if ( slot is null ) return;
		if ( component.CatalogId == "display.graph" )
		{
			var line = text.IndexOf( '\n' );
			if ( line > 0 )
			{
				slot.ShowGraph( text, line, color, font, position, Rotation.LookAt( -normal, up ), glassWidth, glassHeight );
				slot.Seen = frame;
				return;
			}
		}
		slot.HideGraph();
		var outlined = component is CircuitHydraulicController;
		if ( slot.Shown != text || slot.Colour != color || slot.FontSize != font || slot.Outlined != outlined )
		{
			slot.Shown = text;
			slot.Colour = color;
			slot.FontSize = font;
			slot.Outlined = outlined;
			if ( outlined )
			{
				slot.Text.TextScope = new TextRendering.Scope( text, color, font )
				{
					Outline = new TextRendering.Outline { Enabled = true, Size = 1f, Color = Color.Black }
				};
			}
			else slot.Text.TextScope = new TextRendering.Scope( text, color, font );
			slot.GlassExtent = slot.Text.TextScope.Measure();
		}

		var extent = slot.GlassExtent;
		var fitX = glassWidth / Math.Max( 1f, extent.x );
		var fitY = glassHeight / Math.Max( 1f, extent.y );
		scale = Math.Min( scale, Math.Min( fitX, fitY ) );
		slot.Holder.WorldTransform = new Transform( position, Rotation.LookAt( -normal, up ), scale );
		slot.Seen = frame;
	}

	// The slot showing this object, taking a free one or stealing the one whose part is
	// furthest behind on its round-robin visit (its stamp says it was confirmed longest ago).
	CircuitLookPanelSlot SlotFor( Guid id, CircuitComponent component )
	{
		if ( byOwner.TryGetValue( id, out var mine ) ) return mine;

		var screen = component is CircuitScreen;
		CircuitLookPanelSlot oldest = null;
		for ( var i = 0; i < panels.Count; i++ )
		{
			var slot = panels[i];
			if ( slot.Owner == Guid.Empty )
			{
				byOwner[id] = slot;
				slot.Owner = id;
				slot.PartId = component.Id;
				slot.Screen = screen;
				slot.Shown = null;
				if ( !slot.Holder.Enabled ) slot.Holder.Enabled = true;
				return slot;
			}

			// A nearby instrument reading must never evict the live text of a screen.
			if ( slot.Screen && !screen ) continue;
			if ( oldest is null || (oldest.Screen && !slot.Screen)
				|| (oldest.Screen == slot.Screen && slot.Seen < oldest.Seen) ) oldest = slot;
		}

		// All busy: take the stalest (the pool is a ring over whatever is nearest the player).
		if ( oldest is null ) return null;

		oldest.HideGraph();
		byOwner.Remove( oldest.Owner );
		byOwner[id] = oldest;
		oldest.Owner = id;
		oldest.PartId = component.Id;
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
			slot.HideGraph();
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
			slot.Text.Billboard = TextRenderer.BillboardMode.None;
			panels.Add( slot );
		}
	}
}
