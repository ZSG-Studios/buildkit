//
// The name and tag strip on every nearby Circuit part, set into the nameplate modelled into its casing:
// the part's name, or its custom Wire label. A casing with no nameplate shows nothing; text never floats.
//

/// <summary>What one part's tag should say and where it goes.</summary>
public sealed class CircuitLabelBoard
{
	public string Name;
	public Vector2 Size;
	public Vector3 Center;
	/// <summary>What the board rides on: the part itself, or a door's fitting.</summary>
	public GameObject Anchor;
	/// <summary>Stays upright while the part turns under it.</summary>
	public bool Upright;
	/// <summary>Degrees the plate leans back from facing straight out.</summary>
	public float Pitch;
	public Color Ink;
	public Color Tag;
}

/// <summary>One pooled board. Client-only: never saved, never networked.</summary>
public sealed class CircuitLabelSlot
{
	public GameObject Root;
	public GameObject Trim;
	public TextRenderer Text;
	public Guid Owner;
	public GameObject Part;
	public GameObject Anchor;
	public bool Upright;
	public float Pitch;
	public Vector3 At;
	public Rotation Facing;
	public Vector3 Center;
	public string Full = "";
	public string Shown;
	public int Window;
	public float Scale;
	public Vector2 Extent;
	public Color Ink;
	public Color Tag;
}

/// <summary>
/// Draws at most <see cref="MaxLabels"/> boards, on the parts nearest the camera within
/// <see cref="Distance"/>. One per scene, made by Ensure; a dedicated server has no camera and draws nothing.
/// </summary>
public sealed class CircuitLabelScreens : Component
{
	public const int MaxLabels = 64;
	public const float Distance = 400;
	/// <summary>Characters the ticker moves each second.</summary>
	public const float ScrollSpeed = 5f;
	/// <summary>How often the nearest parts are picked again.</summary>
	public const float PickInterval = 0.5f;
	// A pick is spread over frames so a big build never pays for it all at once.
	const int ScanPerFrame = 64;
	const int DescribePerFrame = 16;
	const int PlacePerFrame = 8;

	const float FontSize = 48f;
	/// <summary>The smallest text a long name shrinks to on a nameplate before it scrolls instead.</summary>
	public const float SmallestText = 0.35f;
	// What a plate keeps clear: its two ends, and the tag strip under the text.
	const float EndMargin = 0.4f;
	const float StripMargin = 0.18f;
	// Regular strokes are under a pixel on a small plate and whole letters drop out.
	static TextRendering.Scope Style( string text, Color colour ) => new TextRendering.Scope( text, colour, FontSize ) { FontWeight = 700 };
	const string Gap = "   ";

	// Nameplates modelled into the casings (Buildkit · Models, tools/Circuit/Seamless.py): the
	// recessed face's centre, width and height in mesh units, the same in every district variant.
	// x, y, z, width, height.
	static readonly Dictionary<string, float[]> Plates = new()
	{
		["button"] = new[] { 0.33f, 0, -2.235f, 3.2f, 1f },
		["cctv"] = new[] { 2.06f, 0, -1.78f, 3.2f, 1f },
		["chip"] = new[] { 0.54f, 0, 2.14f, 3.2f, 1f },
		["constant"] = new[] { 0.62f, 0, -2.395f, 3.2f, 1f },
		["door_handle"] = new[] { 0.46f, 0, 1.6f, 3.2f, 1f },
		["door_handle_base"] = new[] { 0.46f, 0, 1.6f, 3.2f, 1f },
		["door_handle_reverse"] = new[] { 0.46f, 0, 1.6f, 3.2f, 1f },
		["door_key"] = new[] { 0.46f, 0, 1.92f, 3.2f, 1f },
		["door_key_base"] = new[] { 0.46f, 0, 1.92f, 3.2f, 1f },
		["door_key_reverse"] = new[] { 0.46f, 0, 1.92f, 3.2f, 1f },
		["door_keypad"] = new[] { 1.32f, 0, 1.59f, 3.2f, 1f },
		["door_keypad_base"] = new[] { 1.32f, 0, 1.59f, 3.2f, 1f },
		["door_keypad_reverse"] = new[] { 1.32f, 0, 1.59f, 3.2f, 1f },
		["door_smart"] = new[] { 1.28f, 0, 1.83f, 3.2f, 1f },
		["door_smart_base"] = new[] { 1.28f, 0, 1.83f, 3.2f, 1f },
		["door_smart_reverse"] = new[] { 1.28f, 0, 1.83f, 3.2f, 1f },
		["forcer"] = new[] { -1.7f, 0, -3.12f, 3.2f, 1f },
		["gate"] = new[] { 0.97f, 0, -3.06f, 3.2f, 1f },
		["gps"] = new[] { 0.62f, 0, -2.395f, 3.2f, 1f },
		["gyroscope"] = new[] { 0.62f, 0, -2.73f, 3.2f, 1f },
		["hoverball"] = new[] { 3.35f, 0, 1.64f, 3.2f, 1f },
		["hydraulic"] = new[] { -4.96f, 0, -1.14f, 3.2f, 1f },
		["indicator"] = new[] { -0.3f, 0, -1.908f, 3.2f, 1f },
		["keypad"] = new[] { 0.744f, 0, 4.15f, 3.2f, 1f },
		["lamp"] = new[] { -0.63f, 0, -3.29f, 3.2f, 1f },
		["latch"] = new[] { 0.79f, 0, 2.5f, 3.2f, 1f },
		["magnet"] = new[] { -0.14f, 0, -4.2f, 3.2f, 1f },
		["object_info"] = new[] { 0.72f, 0, -2.75f, 3.2f, 1f },
		["player_info"] = new[] { 0.72f, 0, -2.75f, 3.2f, 1f },
		["prop_control"] = new[] { 0.72f, 0, -2.2f, 3.2f, 1f },
		["zone"] = new[] { 0.72f, 0, -3.1f, 3.2f, 1f },
		["monitor"] = new[] { 0.67f, 0, -10.86f, 3.2f, 1f },
		["notifier"] = new[] { 0.005f, 0, -3.35f, 3.2f, 1f },
		["numpad"] = new[] { 0.68f, 0, -1.71f, 3.2f, 1f },
		["plug"] = new[] { -0.83f, 0, -2.2f, 3.2f, 1f },
		["pod"] = new[] { 0.68f, 0, -1.71f, 3.2f, 1f },
		["radio"] = new[] { 0.62f, 0, -2.045f, 3.2f, 1f },
		["ranger"] = new[] { 0.94f, 0, 2.14f, 3.2f, 1f },
		["servo"] = new[] { 0.19f, 0, -4.05f, 3.2f, 1f },
		["socket"] = new[] { -0.16f, 0, -2.2f, 3.2f, 1f },
		["sound_emitter"] = new[] { 0.16f, 0, -4.03f, 3.2f, 1f },
		["speedometer"] = new[] { 0.62f, 0, -2.73f, 3.2f, 1f },
		["target_finder"] = new[] { 0.94f, 0, 2.14f, 3.2f, 1f },
		["vector_thruster"] = new[] { -4.38f, 0, -2.13f, 3.2f, 1f },
		["weight"] = new[] { 2.32f, 0, -2.05f, 3.2f, 1f },
		["wheel"] = new[] { 2.92f, 0, 0, 3.2f, 1f },
	};

	// Each district's own atlas swatches: dark screen, lettering and key accent, industrial first.
	public static Color InkColour( int district ) => district == 1 ? Swatch( 0xFFF5D7 ) : district == 2 ? Swatch( 0xEFFBFF ) :
		district == 3 ? Swatch( 0xFFE4AB ) : Swatch( 0xEDE9D0 );
	public static Color AccentColour( int district ) => district == 1 ? Swatch( 0xE6AA59 ) : district == 2 ? Swatch( 0x54CEDE ) :
		district == 3 ? Swatch( 0xEDA32E ) : Swatch( 0xE3A22F );
	static Color Swatch( int rgb ) => new( ((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f );

	/// <summary>The modelled nameplate for a mesh path: x, y, z, width, height; or null.</summary>
	public static float[] Plate( string model )
	{
		var name = model.Substring( model.LastIndexOf( '/' ) + 1 ).Replace( ".vmdl", "" );
		foreach ( var district in new[] { "_residential", "_commercial", "_underground" } )
			if ( name.EndsWith( district ) ) name = name.Substring( 0, name.Length - district.Length );
		return Plates.ContainsKey( name ) ? Plates[name] : null;
	}

	readonly List<CircuitLabelSlot> slots = new();
	readonly Dictionary<Guid, CircuitLabelSlot> byOwner = new();
	readonly List<GameObject> pending = new();
	readonly List<GameObject> near = new();
	readonly List<GameObject> owners = new();
	readonly List<CircuitLabelBoard> boards = new();
	List<GameObject> nearest = new();
	Vector3 eye;
	int stage;
	int cursor;
	float nextPick;

	public const string ObjectName = "circuit_label_screens";

	/// <summary>The scene's label pool, made on first use. Never saved or networked.</summary>
	public static CircuitLabelScreens Ensure( Scene scene )
	{
		var existing = scene.GetAll<CircuitLabelScreens>().FirstOrDefault();
		if ( existing.IsValid() ) return existing;
		var go = new GameObject( true, ObjectName );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<CircuitLabelScreens>();
	}

	/// <summary>How many boards are on a part now.</summary>
	public int ShownCount => byOwner.Count;

	/// <summary>The whole name on a part's board, or null when it has none.</summary>
	public string TextFor( GameObject part ) => part is not null && byOwner.ContainsKey( part.Id ) ? byOwner[part.Id].Full : null;

	/// <summary>The characters on the plate right now, or null when the part has no board.</summary>
	public string WindowFor( GameObject part ) => part is not null && byOwner.ContainsKey( part.Id ) ? byOwner[part.Id].Shown : null;

	/// <summary>The board's object for a part, or null.</summary>
	public GameObject BoardFor( GameObject part ) => part is not null && byOwner.ContainsKey( part.Id ) ? byOwner[part.Id].Root : null;

	protected override void OnUpdate()
	{
		if ( Scene.IsEditor ) return;
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;

		if ( stage != 0 ) Step( ScanPerFrame, DescribePerFrame, PlacePerFrame );
		else if ( Time.Now >= nextPick || Time.Now < nextPick - PickInterval ) Begin();

		foreach ( var slot in byOwner.Values )
		{
			// A fitting can be retired between picks; its board goes with it.
			if ( !slot.Anchor.IsValid() )
			{
				if ( slot.Root.Enabled ) slot.Root.Enabled = false;
				continue;
			}
			// A carried part or a swinging door takes its board with it.
			if ( Moved( slot ) ) Position( slot );
			Scroll( slot, Time.Now );
		}
	}

	/// <summary>Picks and places everything now. Tests call this; play spreads the same work over frames.</summary>
	public void Refresh()
	{
		Begin();
		while ( stage != 0 ) Step( int.MaxValue, int.MaxValue, int.MaxValue );
	}

	/// <summary>Starts a pick from where the camera is.</summary>
	public void Begin()
	{
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;
		eye = camera.WorldPosition;
		pending.Clear();
		foreach ( var pair in CircuitWireRegistry.State().Objects ) pending.Add( pair.Value );
		near.Clear();
		owners.Clear();
		boards.Clear();
		cursor = 0;
		stage = 1;
	}

	/// <summary>One frame's share of a pick. False once the pick is finished.</summary>
	public bool Step( int scan, int describe, int place )
	{
		if ( stage == 1 )
		{
			for ( ; cursor < pending.Count && scan > 0; cursor++, scan-- )
			{
				var part = pending[cursor];
				if ( !part.IsValid() || part.Scene != Scene ) continue;
				var position = part.WorldPosition;
				if ( !CircuitPlacement.IsFinite( position ) ) continue;
				if ( position.DistanceSquared( eye ) <= Distance * Distance ) near.Add( part );
			}
			if ( cursor >= pending.Count ) stage = 2;
		}
		else if ( stage == 2 )
		{
			// One distance per part: the script runtime makes a comparing sort costly.
			nearest = near.Where( x => x.IsValid() ).OrderBy( x => x.WorldPosition.DistanceSquared( eye ) ).Take( MaxLabels * 2 ).ToList();
			cursor = 0;
			stage = 3;
		}
		else if ( stage == 3 )
		{
			for ( ; cursor < nearest.Count && owners.Count < MaxLabels && describe > 0; cursor++, describe-- )
			{
				var part = nearest[cursor];
				if ( !part.IsValid() ) continue;
				var board = Describe( part, eye );
				if ( board is null ) continue;
				owners.Add( part );
				boards.Add( board );
			}
			if ( cursor < nearest.Count && owners.Count < MaxLabels ) return true;
			// Free before placing, so the pool never outgrows its limit.
			var keep = new HashSet<Guid>();
			foreach ( var part in owners )
				if ( part.IsValid() ) keep.Add( part.Id );
			foreach ( var owner in byOwner.Keys.Where( x => !keep.Contains( x ) ).ToArray() ) Free( owner );
			cursor = 0;
			stage = 4;
		}
		else if ( stage == 4 )
		{
			for ( ; cursor < owners.Count && place > 0; cursor++ )
			{
				var part = owners[cursor];
				var board = boards[cursor];
				if ( !part.IsValid() || !board.Anchor.IsValid() ) continue;
				var slot = SlotFor( part.Id );
				if ( slot.Part == part && slot.Anchor == board.Anchor && slot.Full == board.Name &&
					slot.Extent == board.Size && slot.Tag == board.Tag &&
					slot.Root.Enabled && !Moved( slot ) ) continue;
				Place( slot, part, board );
				place--;
			}
			if ( cursor >= owners.Count )
			{
				stage = 0;
				nextPick = Time.Now + PickInterval;
			}
		}
		return stage != 0;
	}

	/// <summary>What a device is called until a player types a tag.</summary>
	public static string DefaultName( CircuitComponent part ) =>
		part is CircuitDoorDevice door ? DoorName( door.Hardware ) : CircuitLooks.Metadata( part.CatalogId )?.Name;

	/// <summary>
	/// The modelled nameplate a part's tag goes in as x, y, z, width, height, or null: without one there is no tag.
	/// Circuit's own casings come from the table; another addon's part states its own.
	/// </summary>
	public static float[] PlateFor( CircuitComponent part, Model model )
	{
		if ( model is null || model.IsError ) return null;
		if ( model.Name.StartsWith( CircuitField.Root ) ) return Plate( model.Name );
		var centre = part.NameplateCentre;
		var size = part.NameplateSize;
		var pitch = part.NameplatePitch;
		// A leaning plate reaches along x as well as z.
		var lean = MathF.Abs( MathF.Sin( pitch * MathF.PI / 180f ) ) * size.y * 0.5f;
		var rise = MathF.Abs( MathF.Cos( pitch * MathF.PI / 180f ) ) * size.y * 0.5f;
		var low = model.Bounds.Mins - new Vector3( 0.1f, 0.1f, 0.1f );
		var high = model.Bounds.Maxs + new Vector3( 0.1f, 0.1f, 0.1f );
		// A plate reaching outside its model would hang in the air. Written so that NaN is refused too.
		if ( !(size.x > EndMargin && size.y > StripMargin && pitch >= -90f && pitch <= 90f &&
			centre.x - lean >= low.x && centre.x + lean <= high.x &&
			centre.y - size.x * 0.5f >= low.y && centre.y + size.x * 0.5f <= high.y &&
			centre.z - rise >= low.z && centre.z + rise <= high.z) ) return null;
		return new[] { centre.x, centre.y, centre.z, size.x, size.y };
	}

	// The name, the nameplate's size and its centre in the part's own space, or null for no tag.
	static CircuitLabelBoard Describe( GameObject part, Vector3 eye )
	{
		var component = part.Components.Get<CircuitComponent>( FindMode.Enabled | FindMode.InSelf );
		if ( component is null ) return null;
		var name = component.WireLabel;
		var door = component as CircuitDoorDevice;
		if ( string.IsNullOrEmpty( name ) ) name = DefaultName( component );
		if ( string.IsNullOrEmpty( name ) ) return null;
		// A door's part is the door itself: its board goes on the fitting, not on the leaf.
		if ( door is not null ) return Paint( OnFitting( door, name, eye ), door, door.District );
		var district = CircuitDistrict.Read( part );

		var renderer = part.Components.Get<ModelRenderer>( FindMode.Enabled | FindMode.InSelf );
		var plate = PlateFor( component, renderer?.Model );
		if ( plate is null ) return null;
		return Paint( new CircuitLabelBoard
		{
			Anchor = part, Name = name, Size = new Vector2( plate[3], plate[4] ),
			Center = new Vector3( plate[0], plate[1], plate[2] ), Upright = component is CircuitWheel,
			Pitch = renderer.Model.Name.StartsWith( CircuitField.Root ) ? 0f : component.NameplatePitch
		}, component, district );
	}

	// The model's own colours; the strip takes the player's tag colour when one is set.
	static CircuitLabelBoard Paint( CircuitLabelBoard board, CircuitComponent part, int district )
	{
		if ( board is null ) return null;
		board.Ink = InkColour( district );
		board.Tag = part.TagColor.a > 0 ? part.TagColor.WithAlpha( 1 ) : AccentColour( district );
		return board;
	}

	// Door fittings have no catalogue look, and the script cannot translate their titles.
	static string DoorName( string hardware )
	{
		if ( hardware == "handle" ) return "Door handle";
		if ( hardware == "key" ) return "Key lock";
		if ( hardware == "keypad" ) return "Keypad";
		if ( hardware == "smart" ) return "Smart lock";
		return "Door";
	}

	// In the casting's recess on whichever face of the door the camera is on.
	static CircuitLabelBoard OnFitting( CircuitDoorDevice door, string name, Vector3 eye )
	{
		var fitting = CircuitDoorHardware.Fitting( door, false );
		if ( !fitting.IsValid() ) return null;
		if ( Vector3.Dot( eye - fitting.WorldPosition, fitting.WorldRotation.Forward ) < 0 )
			fitting = CircuitDoorHardware.Fitting( door, true );
		var casting = CircuitDoorMount.ModelFor( door.Hardware, door.District );
		if ( !fitting.IsValid() || casting is null || casting.IsError ) return null;
		// Fittings are squeezed sideways on a narrow stile; the board narrows with them.
		var scale = fitting.WorldScale;
		var plate = Plate( casting.Name );
		if ( plate is null ) return null;
		return new CircuitLabelBoard
		{
			Anchor = fitting, Name = name, Size = new Vector2( plate[3] * scale.y / scale.x, plate[4] ),
			Center = new Vector3( plate[0], plate[1], plate[2] )
		};
	}

	static bool Moved( CircuitLabelSlot slot ) =>
		slot.Anchor.IsValid() && (slot.Anchor.WorldPosition != slot.At || slot.Anchor.WorldRotation != slot.Facing);

	void Place( CircuitLabelSlot slot, GameObject part, CircuitLabelBoard board )
	{
		var name = board.Name;
		var size = board.Size;
		slot.Part = part;
		slot.Anchor = board.Anchor;
		slot.Center = board.Center;
		slot.Upright = board.Upright;
		slot.Pitch = board.Pitch;
		slot.Root.Enabled = true;
		slot.Tag = board.Tag;
		if ( slot.Ink != board.Ink ) slot.Shown = null;
		slot.Ink = board.Ink;
		slot.Trim.GetComponent<ModelRenderer>().Tint = board.Tag;
		// The tag strip runs along the bottom of the recessed face.
		Box( slot.Trim, new Vector3( 0.01f, 0, -size.y * 0.5f + 0.07f ), new Vector3( 0.02f, size.x, 0.14f ) );

		var width = size.x - EndMargin;
		if ( slot.Full != name || slot.Extent != size )
		{
			slot.Full = name;
			slot.Extent = size;
			slot.Shown = null;
			var sample = Style( "ABCDEFGHMW", Color.White ).Measure();
			slot.Scale = FittedScale( name, size );
			var whole = Style( name, Color.White ).Measure();
			var fits = whole.x * slot.Scale <= width + 0.001f;
			slot.Window = fits ? 0 : Math.Max( 3, (int)(width / (sample.x * 0.1f * slot.Scale)) );
		}

		Position( slot );
		Scroll( slot, Time.Now );
	}

	static void Position( CircuitLabelSlot slot )
	{
		var transform = slot.Anchor.WorldTransform;
		slot.At = transform.Position;
		slot.Facing = transform.Rotation;
		// A wheel spins about its face: its board holds level above the rim.
		var rotation = slot.Upright ? Rotation.LookAt( transform.Rotation.Forward, Vector3.Up ) : transform.Rotation;
		// The centre is stated in the part's space; only the face of the tag leans.
		var face = rotation * Rotation.FromPitch( -slot.Pitch );
		var normal = face.Forward;
		var up = face.Up;
		var scale = transform.Scale.x;
		slot.Root.WorldTransform = new Transform( new Transform( transform.Position, rotation, transform.Scale ).PointToWorld( slot.Center ), face, scale );
		slot.Text.GameObject.WorldTransform = new Transform(
			slot.Root.WorldPosition + normal * (0.02f * scale) + up * (0.07f * scale),
			Rotation.LookAt( -normal, up ), slot.Scale * scale );
	}

	/// <summary>Text scale for a name on a modelled plate: full height, or shrunk evenly until the whole name fits.</summary>
	public static float FittedScale( string name, Vector2 plate )
	{
		var height = Math.Max( 1f, Style( "ABCDEFGHMW", Color.White ).Measure().y );
		var full = (plate.y - StripMargin) / height;
		var whole = (plate.x - EndMargin) / Math.Max( 1f, Style( name, Color.White ).Measure().x );
		return Math.Max( Math.Min( full, whole ), Math.Min( full, SmallestText / height ) );
	}

	/// <summary>True when a modelled plate shows the whole name standing still.</summary>
	public static bool ShowsWhole( string name, Vector2 plate ) =>
		Style( name, Color.White ).Measure().x * FittedScale( name, plate ) <= plate.x - EndMargin + 0.001f;

	/// <summary>The slice of <paramref name="name"/> on a ticker of <paramref name="window"/> characters at <paramref name="time"/>.</summary>
	public static string Ticker( string name, int window, float time )
	{
		if ( window <= 0 ) return name;
		var loop = name + Gap;
		var start = (int)(Math.Max( 0f, time ) * ScrollSpeed) % loop.Length;
		var text = new System.Text.StringBuilder();
		for ( var i = 0; i < window; i++ ) text.Append( loop[(start + i) % loop.Length] );
		// Never show half of a surrogate pair at either end.
		if ( text.Length > 0 && char.IsLowSurrogate( text[0] ) ) text[0] = ' ';
		if ( text.Length > 0 && char.IsHighSurrogate( text[text.Length - 1] ) ) text[text.Length - 1] = ' ';
		return text.ToString();
	}

	static void Scroll( CircuitLabelSlot slot, float time )
	{
		var text = Ticker( slot.Full, slot.Window, time );
		if ( text == slot.Shown ) return;
		slot.Shown = text;
		slot.Text.TextScope = Style( text, slot.Ink );
	}

	static void Box( GameObject go, Vector3 position, Vector3 size )
	{
		var model = go.GetComponent<ModelRenderer>().Model;
		var unit = model.Bounds.Size;
		go.LocalPosition = position;
		go.LocalScale = new Vector3( size.x / unit.x, size.y / unit.y, size.z / unit.z );
	}

	CircuitLabelSlot SlotFor( Guid owner )
	{
		if ( byOwner.ContainsKey( owner ) && byOwner[owner].Root.IsValid() ) return byOwner[owner];
		var slot = slots.FirstOrDefault( x => x.Owner == Guid.Empty && x.Root.IsValid() );
		if ( slot is null )
		{
			slots.RemoveAll( x => !x.Root.IsValid() );
			slot = Make();
			slots.Add( slot );
		}
		slot.Owner = owner;
		slot.Full = "";
		byOwner[owner] = slot;
		return slot;
	}

	void Free( Guid owner )
	{
		if ( !byOwner.ContainsKey( owner ) ) return;
		var slot = byOwner[owner];
		byOwner.Remove( owner );
		slot.Owner = Guid.Empty;
		slot.Shown = null;
		if ( slot.Root.IsValid() ) slot.Root.Enabled = false;
	}

	CircuitLabelSlot Make()
	{
		var root = Child( null, "circuit_label" );
		var text = Child( root, "circuit_label_text" ).AddComponent<TextRenderer>();
		text.Billboard = TextRenderer.BillboardMode.None;
		return new CircuitLabelSlot
		{
			Root = root,
			Trim = Panel( root, AccentColour( 0 ) ),
			Text = text
		};
	}

	GameObject Panel( GameObject parent, Color tint )
	{
		var go = Child( parent, "circuit_label_plate" );
		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/box.vmdl" );
		renderer.Tint = tint;
		renderer.RenderType = ModelRenderer.ShadowRenderType.Off;
		return go;
	}

	GameObject Child( GameObject parent, string name )
	{
		var go = new GameObject( true, name );
		if ( parent is not null ) go.SetParent( parent, false );
		else go.SetParent( GameObject, false );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go;
	}
}
