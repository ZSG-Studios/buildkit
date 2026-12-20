/// <summary>
/// What every Circuit component looks like, in one table: for each catalogue entry its model (one
/// of the primitives that ship with the engine), its world size (width across the surface, depth
/// out of it, height up it), its colour, the name readable on it, and whether it has a lit face
/// (the three screens do). The host spawner applies the body look when the part is made, so the
/// model, tint and scale ride the object's own saved, networked state to every machine and a late
/// joiner sees the same; the placement ghost reads the same table, so the player sees the part
/// they are about to place. Names and screen faces are drawn near the player by the pooled
/// <c>CircuitLookPanels</c>, never one panel per part for the whole map.
/// <para>
/// Models are only ones that ship with the engine (no new binary assets): the dev primitives
/// <c>models/dev/box.vmdl</c> and <c>models/dev/sphere.vmdl</c> and the editor camera body
/// <c>models/editor/camera.vmdl</c>, tinted by <see cref="ModelRenderer.Tint"/>. The name strings
/// are English literals: scripts can't resolve phrase keys themselves (<c>Game.Language</c> is
/// unavailable), and the panel text is drawn by the engine's world text renderer.
/// </para>
/// </summary>
public enum CircuitLookFace
{
	/// <summary>No lit face: the name panel is all a player reads on it.</summary>
	None,
	/// <summary>A text screen: its synced <see cref="CircuitScreen.Shown"/> on the face.</summary>
	Text,
	/// <summary>A console screen: its synced lines on the face, in terminal green.</summary>
	Console,
	/// <summary>A digital screen: an amber lit face (its pixels are drawn over it as before).</summary>
	Digital
}

/// <summary>
/// One entry's look: which model, how big, what colour, its name and its face. Size is
/// (width, depth out of the surface, height) in world units. Built with object initializers (the
/// table assigns every field; script constructor calls can't take these arguments) and never
/// mutated afterwards.
/// </summary>
public sealed class CircuitLookEntry
{
	/// <summary>
	/// The catalogue entry this look belongs to.
	/// </summary>
	public string Id { get; set; }

	/// <summary>
	/// The model path (one the engine ships).
	/// </summary>
	public string ModelPath { get; set; }

	/// <summary>
	/// The world size: width across the surface, depth out of it, height up it.
	/// </summary>
	public Vector3 Size { get; set; }

	/// <summary>
	/// The body colour.
	/// </summary>
	public Color Tint { get; set; }

	/// <summary>
	/// The name readable on the part (English; the tools' sheets and chips stay translated).
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// The name's font size at the panels' scale (bigger for the bigger instruments).
	/// </summary>
	public float NameSize { get; set; }

	/// <summary>
	/// Whether it has a lit face, and which kind.
	/// </summary>
	public CircuitLookFace Face { get; set; }

	/// <summary>
	/// The face's colour (the text screens' text, or the digital screen's amber glow).
	/// </summary>
	public Color FaceColor { get; set; }

	/// <summary>
	/// The model, loaded (the engine caches loads; a missing path gives the error model, which the
	/// look tests catch).
	/// </summary>
	public Model Model() => CircuitLooks.Model( ModelPath );
}

/// <summary>
/// The look table's door: find an entry's look, place it on a surface, and the colours the panels
/// and ghosts share with <see cref="CircuitLook"/>.
/// </summary>
public static class CircuitLooks
{
	const string Box = "models/dev/box.vmdl";
	const string Sphere = "models/dev/sphere.vmdl";
	const string Camera = "models/editor/camera.vmdl";

	// Gate categories. Gates are flat chips, coloured by category, name on the face.
	const string Arithmetic = "#5b8dd6";
	const string Comparison = "#e08e3c";
	const string Logic = "#61b04e";
	const string Memory = "#a06fd6";
	const string Timing = "#e6c84a";
	const string Selection = "#43bfa7";
	const string Trig = "#d967a8";
	const string Vectors = "#45b8d1";
	const string Strings = "#c09055";

	static readonly Vector3 Chip = new Vector3( 10, 2.5f, 8 );

	static readonly Dictionary<string, CircuitLookEntry> entries = new()
	{
		// Arithmetic
		["gate.add"] = new CircuitLookEntry { Id = "gate.add", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Add", NameSize = 14 },
		["gate.subtract"] = new CircuitLookEntry { Id = "gate.subtract", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Subtract", NameSize = 14 },
		["gate.multiply"] = new CircuitLookEntry { Id = "gate.multiply", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Multiply", NameSize = 14 },
		["gate.divide"] = new CircuitLookEntry { Id = "gate.divide", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Divide", NameSize = 14 },
		["gate.modulo"] = new CircuitLookEntry { Id = "gate.modulo", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Modulo", NameSize = 14 },
		["gate.power"] = new CircuitLookEntry { Id = "gate.power", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Power", NameSize = 14 },
		["gate.min"] = new CircuitLookEntry { Id = "gate.min", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Min", NameSize = 14 },
		["gate.max"] = new CircuitLookEntry { Id = "gate.max", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Max", NameSize = 14 },
		["gate.negate"] = new CircuitLookEntry { Id = "gate.negate", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Negate", NameSize = 14 },
		["gate.abs"] = new CircuitLookEntry { Id = "gate.abs", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Abs", NameSize = 14 },
		["gate.floor"] = new CircuitLookEntry { Id = "gate.floor", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Floor", NameSize = 14 },
		["gate.ceil"] = new CircuitLookEntry { Id = "gate.ceil", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Ceil", NameSize = 14 },
		["gate.round"] = new CircuitLookEntry { Id = "gate.round", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Round", NameSize = 14 },
		["gate.sqrt"] = new CircuitLookEntry { Id = "gate.sqrt", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Sqrt", NameSize = 14 },
		["gate.clamp"] = new CircuitLookEntry { Id = "gate.clamp", ModelPath = Box, Size = Chip, Tint = Arithmetic, Name = "Clamp", NameSize = 14 },
		// Comparison
		["gate.equal"] = new CircuitLookEntry { Id = "gate.equal", ModelPath = Box, Size = Chip, Tint = Comparison, Name = "Equal", NameSize = 14 },
		["gate.not_equal"] = new CircuitLookEntry { Id = "gate.not_equal", ModelPath = Box, Size = Chip, Tint = Comparison, Name = "Not Equal", NameSize = 14 },
		["gate.less"] = new CircuitLookEntry { Id = "gate.less", ModelPath = Box, Size = Chip, Tint = Comparison, Name = "Less", NameSize = 14 },
		["gate.less_equal"] = new CircuitLookEntry { Id = "gate.less_equal", ModelPath = Box, Size = Chip, Tint = Comparison, Name = "Less or Equal", NameSize = 14 },
		["gate.greater"] = new CircuitLookEntry { Id = "gate.greater", ModelPath = Box, Size = Chip, Tint = Comparison, Name = "Greater", NameSize = 14 },
		["gate.greater_equal"] = new CircuitLookEntry { Id = "gate.greater_equal", ModelPath = Box, Size = Chip, Tint = Comparison, Name = "Greater or Equal", NameSize = 14 },
		// Logic
		["gate.and"] = new CircuitLookEntry { Id = "gate.and", ModelPath = Box, Size = Chip, Tint = Logic, Name = "And", NameSize = 14 },
		["gate.or"] = new CircuitLookEntry { Id = "gate.or", ModelPath = Box, Size = Chip, Tint = Logic, Name = "Or", NameSize = 14 },
		["gate.xor"] = new CircuitLookEntry { Id = "gate.xor", ModelPath = Box, Size = Chip, Tint = Logic, Name = "Xor", NameSize = 14 },
		["gate.not"] = new CircuitLookEntry { Id = "gate.not", ModelPath = Box, Size = Chip, Tint = Logic, Name = "Not", NameSize = 14 },
		["gate.nand"] = new CircuitLookEntry { Id = "gate.nand", ModelPath = Box, Size = Chip, Tint = Logic, Name = "Nand", NameSize = 14 },
		["gate.nor"] = new CircuitLookEntry { Id = "gate.nor", ModelPath = Box, Size = Chip, Tint = Logic, Name = "Nor", NameSize = 14 },
		["gate.xnor"] = new CircuitLookEntry { Id = "gate.xnor", ModelPath = Box, Size = Chip, Tint = Logic, Name = "Xnor", NameSize = 14 },
		// Memory
		["gate.latch"] = new CircuitLookEntry { Id = "gate.latch", ModelPath = Box, Size = Chip, Tint = Memory, Name = "Latch", NameSize = 14 },
		["gate.toggle"] = new CircuitLookEntry { Id = "gate.toggle", ModelPath = Box, Size = Chip, Tint = Memory, Name = "Toggle", NameSize = 14 },
		["gate.counter"] = new CircuitLookEntry { Id = "gate.counter", ModelPath = Box, Size = Chip, Tint = Memory, Name = "Counter", NameSize = 14 },
		// Time
		["gate.timer"] = new CircuitLookEntry { Id = "gate.timer", ModelPath = Box, Size = Chip, Tint = Timing, Name = "Timer", NameSize = 14 },
		["gate.pulse"] = new CircuitLookEntry { Id = "gate.pulse", ModelPath = Box, Size = Chip, Tint = Timing, Name = "Pulse", NameSize = 14 },
		["gate.delay"] = new CircuitLookEntry { Id = "gate.delay", ModelPath = Box, Size = Chip, Tint = Timing, Name = "Delay", NameSize = 14 },
		// Selection
		["gate.if"] = new CircuitLookEntry { Id = "gate.if", ModelPath = Box, Size = Chip, Tint = Selection, Name = "If", NameSize = 14 },
		["gate.select"] = new CircuitLookEntry { Id = "gate.select", ModelPath = Box, Size = Chip, Tint = Selection, Name = "Select", NameSize = 14 },
		// Trigonometry
		["gate.sin"] = new CircuitLookEntry { Id = "gate.sin", ModelPath = Box, Size = Chip, Tint = Trig, Name = "Sin", NameSize = 14 },
		["gate.cos"] = new CircuitLookEntry { Id = "gate.cos", ModelPath = Box, Size = Chip, Tint = Trig, Name = "Cos", NameSize = 14 },
		["gate.tan"] = new CircuitLookEntry { Id = "gate.tan", ModelPath = Box, Size = Chip, Tint = Trig, Name = "Tan", NameSize = 14 },
		["gate.asin"] = new CircuitLookEntry { Id = "gate.asin", ModelPath = Box, Size = Chip, Tint = Trig, Name = "Asin", NameSize = 14 },
		["gate.acos"] = new CircuitLookEntry { Id = "gate.acos", ModelPath = Box, Size = Chip, Tint = Trig, Name = "Acos", NameSize = 14 },
		["gate.atan"] = new CircuitLookEntry { Id = "gate.atan", ModelPath = Box, Size = Chip, Tint = Trig, Name = "Atan", NameSize = 14 },
		["gate.atan2"] = new CircuitLookEntry { Id = "gate.atan2", ModelPath = Box, Size = Chip, Tint = Trig, Name = "Atan2", NameSize = 14 },
		// Vector
		["gate.vector_compose"] = new CircuitLookEntry { Id = "gate.vector_compose", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Compose", NameSize = 14 },
		["gate.vector_split"] = new CircuitLookEntry { Id = "gate.vector_split", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Split", NameSize = 14 },
		["gate.vector_add"] = new CircuitLookEntry { Id = "gate.vector_add", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Add", NameSize = 14 },
		["gate.vector_subtract"] = new CircuitLookEntry { Id = "gate.vector_subtract", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Subtract", NameSize = 14 },
		["gate.vector_scale"] = new CircuitLookEntry { Id = "gate.vector_scale", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Scale", NameSize = 14 },
		["gate.vector_length"] = new CircuitLookEntry { Id = "gate.vector_length", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Length", NameSize = 14 },
		["gate.vector_normalize"] = new CircuitLookEntry { Id = "gate.vector_normalize", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Normalize", NameSize = 14 },
		["gate.vector_dot"] = new CircuitLookEntry { Id = "gate.vector_dot", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Dot", NameSize = 14 },
		["gate.vector_cross"] = new CircuitLookEntry { Id = "gate.vector_cross", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Cross", NameSize = 14 },
		["gate.vector_distance"] = new CircuitLookEntry { Id = "gate.vector_distance", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Vector Distance", NameSize = 14 },
		["gate.angle_compose"] = new CircuitLookEntry { Id = "gate.angle_compose", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Angle Compose", NameSize = 14 },
		["gate.angle_split"] = new CircuitLookEntry { Id = "gate.angle_split", ModelPath = Box, Size = Chip, Tint = Vectors, Name = "Angle Split", NameSize = 14 },
		// String
		["gate.string_concat"] = new CircuitLookEntry { Id = "gate.string_concat", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Concat", NameSize = 14 },
		["gate.string_length"] = new CircuitLookEntry { Id = "gate.string_length", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Text Length", NameSize = 14 },
		["gate.string_upper"] = new CircuitLookEntry { Id = "gate.string_upper", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Upper", NameSize = 14 },
		["gate.string_lower"] = new CircuitLookEntry { Id = "gate.string_lower", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Lower", NameSize = 14 },
		["gate.string_substring"] = new CircuitLookEntry { Id = "gate.string_substring", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Substring", NameSize = 14 },
		["gate.string_find"] = new CircuitLookEntry { Id = "gate.string_find", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Find", NameSize = 14 },
		["gate.string_replace"] = new CircuitLookEntry { Id = "gate.string_replace", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Replace", NameSize = 14 },
		["gate.string_equal"] = new CircuitLookEntry { Id = "gate.string_equal", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Text Equal", NameSize = 14 },
		["gate.number_to_string"] = new CircuitLookEntry { Id = "gate.number_to_string", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Number to Text", NameSize = 14 },
		["gate.string_to_number"] = new CircuitLookEntry { Id = "gate.string_to_number", ModelPath = Box, Size = Chip, Tint = Strings, Name = "Text to Number", NameSize = 14 },
		// Inputs
		["input.button"] = new CircuitLookEntry { Id = "input.button", ModelPath = Box, Size = new Vector3( 10, 4, 10 ), Tint = "#c94f46", Name = "Button", NameSize = 16 },
		["input.constant"] = new CircuitLookEntry { Id = "input.constant", ModelPath = Box, Size = new Vector3( 9, 3, 7 ), Tint = "#d9a53f", Name = "Constant", NameSize = 16 },
		["input.numpad"] = new CircuitLookEntry { Id = "input.numpad", ModelPath = Box, Size = new Vector3( 12, 3, 10 ), Tint = "#3a3f45", Name = "Numpad", NameSize = 16 },
		["input.numpad_output"] = new CircuitLookEntry { Id = "input.numpad_output", ModelPath = Box, Size = new Vector3( 12, 3, 10 ), Tint = "#57a86b", Name = "Numpad Out", NameSize = 14 },
		["input.pod"] = new CircuitLookEntry { Id = "input.pod", ModelPath = Box, Size = new Vector3( 14, 9, 10 ), Tint = "#4a7ab5", Name = "Pod Controller", NameSize = 16 },
		["input.camera"] = new CircuitLookEntry { Id = "input.camera", ModelPath = Camera, Size = new Vector3( 16, 4, 13 ), Tint = "#b9bec4", Name = "Camera", NameSize = 16 },
		// Displays
		["display.lamp"] = new CircuitLookEntry { Id = "display.lamp", ModelPath = Sphere, Size = new Vector3( 9, 9, 9 ), Tint = "#fff1cf", Name = "Lamp", NameSize = 16 },
		["display.indicator"] = new CircuitLookEntry { Id = "display.indicator", ModelPath = Sphere, Size = new Vector3( 6, 6, 6 ), Tint = "#dcdcdc", Name = "Indicator", NameSize = 16 },
		["display.text_screen"] = new CircuitLookEntry { Id = "display.text_screen", ModelPath = Box, Size = new Vector3( 22, 3, 16 ), Tint = "#1d1f22", Name = "Text Screen", NameSize = 10, Face = CircuitLookFace.Text, FaceColor = "#ffffff" },
		["display.digital_screen"] = new CircuitLookEntry { Id = "display.digital_screen", ModelPath = Box, Size = new Vector3( 18, 3, 18 ), Tint = "#141414", Name = "Digital Screen", NameSize = 10, Face = CircuitLookFace.Digital, FaceColor = "#ffb347" },
		["display.console_screen"] = new CircuitLookEntry { Id = "display.console_screen", ModelPath = Box, Size = new Vector3( 22, 3, 16 ), Tint = "#101710", Name = "Console", NameSize = 10, Face = CircuitLookFace.Console, FaceColor = "#54c46f" },
		["display.sound_emitter"] = new CircuitLookEntry { Id = "display.sound_emitter", ModelPath = Box, Size = new Vector3( 12, 6, 12 ), Tint = "#2e3238", Name = "Sound Emitter", NameSize = 16 },
		// Sensors
		["sensor.gps"] = new CircuitLookEntry { Id = "sensor.gps", ModelPath = Sphere, Size = new Vector3( 7, 7, 7 ), Tint = "#3f8fc9", Name = "GPS", NameSize = 16 },
		["sensor.gyroscope"] = new CircuitLookEntry { Id = "sensor.gyroscope", ModelPath = Box, Size = new Vector3( 8, 2, 8 ), Tint = "#7f56c9", Name = "Gyroscope", NameSize = 16 },
		["sensor.speedometer"] = new CircuitLookEntry { Id = "sensor.speedometer", ModelPath = Box, Size = new Vector3( 12, 3, 8 ), Tint = "#d1d3d6", Name = "Speedometer", NameSize = 14 },
		["sensor.ranger"] = new CircuitLookEntry { Id = "sensor.ranger", ModelPath = Box, Size = new Vector3( 4, 10, 4 ), Tint = "#c9c9c9", Name = "Ranger", NameSize = 16 },
		["sensor.target_finder"] = new CircuitLookEntry { Id = "sensor.target_finder", ModelPath = Sphere, Size = new Vector3( 7, 7, 7 ), Tint = "#cf4f44", Name = "Target Finder", NameSize = 16 },
		// Physics
		["physics.forcer"] = new CircuitLookEntry { Id = "physics.forcer", ModelPath = Box, Size = new Vector3( 9, 8, 9 ), Tint = "#5a6b7f", Name = "Forcer", NameSize = 16 },
		["physics.vector_thruster"] = new CircuitLookEntry { Id = "physics.vector_thruster", ModelPath = Box, Size = new Vector3( 6, 11, 6 ), Tint = "#d17f3f", Name = "Thruster", NameSize = 14 },
		["physics.hoverball"] = new CircuitLookEntry { Id = "physics.hoverball", ModelPath = Sphere, Size = new Vector3( 9, 9, 9 ), Tint = "#d04f3f", Name = "Hoverball", NameSize = 16 },
		["physics.hydraulic"] = new CircuitLookEntry { Id = "physics.hydraulic", ModelPath = Box, Size = new Vector3( 4, 12, 4 ), Tint = "#9aa4ad", Name = "Hydraulic", NameSize = 16 },
		["physics.weight"] = new CircuitLookEntry { Id = "physics.weight", ModelPath = Box, Size = new Vector3( 10, 6, 7 ), Tint = "#4a4e54", Name = "Weight", NameSize = 16 },
		["physics.latch"] = new CircuitLookEntry { Id = "physics.latch", ModelPath = Box, Size = new Vector3( 7, 5, 7 ), Tint = "#6fae5f", Name = "Weld Latch", NameSize = 16 },
		// Comms
		["comms.radio"] = new CircuitLookEntry { Id = "comms.radio", ModelPath = Box, Size = new Vector3( 6, 14, 5 ), Tint = "#3a3f45", Name = "Radio", NameSize = 14 },
		["comms.plug"] = new CircuitLookEntry { Id = "comms.plug", ModelPath = Box, Size = new Vector3( 5, 5, 5 ), Tint = "#e0a83c", Name = "Plug", NameSize = 14 },
		["comms.socket"] = new CircuitLookEntry { Id = "comms.socket", ModelPath = Box, Size = new Vector3( 9, 3, 9 ), Tint = "#8a6a2c", Name = "Socket", NameSize = 14 },
		// Chip
		["chip"] = new CircuitLookEntry { Id = "chip", ModelPath = Box, Size = new Vector3( 10, 2, 10 ), Tint = "#23262b", Name = "Chip", NameSize = 14 }
	};

	static readonly Dictionary<string, Model> models = new();

	/// <summary>
	/// The colour of a name panel.
	/// </summary>
	public static readonly Color NameColor = "#f2f2f2";

	/// <summary>
	/// The look of a catalogue entry, or null (a component made before the table covered it keeps
	/// whatever it was spawned with).
	/// </summary>
	public static CircuitLookEntry Find( string catalogId )
	{
		if ( string.IsNullOrEmpty( catalogId ) ) return null;

		return entries.TryGetValue( catalogId, out var look ) ? look : null;
	}

	/// <summary>
	/// A model by path (the engine caches loads).
	/// </summary>
	public static Model Model( string path )
	{
		if ( string.IsNullOrEmpty( path ) ) return null;
		if ( models.TryGetValue( path, out var model ) && model is not null ) return model;

		model = Model.Load( path );
		models[path] = model;
		return model;
	}

	/// <summary>
	/// The placed transform for a surface point whose rotation's forward points out of the
	/// surface: resting on it, facing out of it, scaled so the part measures its look's size
	/// (width across, depth out, height up).
	/// </summary>
	public static Transform Place( Transform surface, CircuitLookEntry look )
	{
		var model = Model( look.ModelPath );
		var bounds = model is null || model.IsError ? Vector3.Zero : model.Bounds.Size;
		var scale = new Vector3(
			bounds.x > 0.001f ? look.Size.y / bounds.x : 1f,
			bounds.y > 0.001f ? look.Size.x / bounds.y : 1f,
			bounds.z > 0.001f ? look.Size.z / bounds.z : 1f );

		return new Transform( surface.Position + surface.Rotation.Forward * (look.Size.y * 0.5f), surface.Rotation, scale );
	}

	/// <summary>
	/// The ghost tint for a look: the part's own colour, at the shared ghost strength
	/// (see <see cref="CircuitLook.Ghost"/>).
	/// </summary>
	public static Color GhostTint( CircuitLookEntry look, bool valid ) => look.Tint * CircuitLook.Ghost( valid );
}
