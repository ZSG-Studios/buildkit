/// <summary>Content displayed on the authored body.</summary>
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
/// Label metadata is independent of asset availability. Resolved bodies also carry
/// the model path, tint and size (width, outward depth, height).
/// </summary>
public sealed class CircuitLookEntry
{
	/// <summary>
	/// The catalogue entry this look belongs to.
	/// </summary>
	public string Id { get; set; }

	/// <summary>
	/// The authored model path, absent from label-only metadata.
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

	public bool Field => !string.IsNullOrEmpty( ModelPath ) && ModelPath.StartsWith( CircuitField.Root );
	public Model Model() => CircuitLooks.Model( ModelPath );
}

/// <summary>
/// Catalogue labels remain readable even when a local body is unavailable.
/// </summary>
public static class CircuitLooks
{
	static readonly Dictionary<string, CircuitLookEntry> entries = new()
	{
		// Arithmetic
		["gate.on_change"] = new CircuitLookEntry { Id = "gate.on_change", Name = "On Change", NameSize = 14 },
		["gate.smooth"] = new CircuitLookEntry { Id = "gate.smooth", Name = "Smooth", NameSize = 14 },
		["gate.sequencer"] = new CircuitLookEntry { Id = "gate.sequencer", Name = "Sequencer", NameSize = 12 },
		["gate.list"] = new CircuitLookEntry { Id = "gate.list", Name = "List", NameSize = 14 },
		["gate.remap"] = new CircuitLookEntry { Id = "gate.remap", Name = "Remap", NameSize = 14 },
		["gate.random"] = new CircuitLookEntry { Id = "gate.random", Name = "Random", NameSize = 14 },
		["gate.look_at"] = new CircuitLookEntry { Id = "gate.look_at", Name = "Look At", NameSize = 14 },
		["gate.add"] = new CircuitLookEntry { Id = "gate.add", Name = "Add", NameSize = 14 },
		["gate.subtract"] = new CircuitLookEntry { Id = "gate.subtract", Name = "Subtract", NameSize = 14 },
		["gate.multiply"] = new CircuitLookEntry { Id = "gate.multiply", Name = "Multiply", NameSize = 14 },
		["gate.divide"] = new CircuitLookEntry { Id = "gate.divide", Name = "Divide", NameSize = 14 },
		["gate.modulo"] = new CircuitLookEntry { Id = "gate.modulo", Name = "Modulo", NameSize = 14 },
		["gate.power"] = new CircuitLookEntry { Id = "gate.power", Name = "Power", NameSize = 14 },
		["gate.min"] = new CircuitLookEntry { Id = "gate.min", Name = "Min", NameSize = 14 },
		["gate.max"] = new CircuitLookEntry { Id = "gate.max", Name = "Max", NameSize = 14 },
		["gate.negate"] = new CircuitLookEntry { Id = "gate.negate", Name = "Negate", NameSize = 14 },
		["gate.abs"] = new CircuitLookEntry { Id = "gate.abs", Name = "Abs", NameSize = 14 },
		["gate.floor"] = new CircuitLookEntry { Id = "gate.floor", Name = "Floor", NameSize = 14 },
		["gate.ceil"] = new CircuitLookEntry { Id = "gate.ceil", Name = "Ceil", NameSize = 14 },
		["gate.round"] = new CircuitLookEntry { Id = "gate.round", Name = "Round", NameSize = 14 },
		["gate.sqrt"] = new CircuitLookEntry { Id = "gate.sqrt", Name = "Sqrt", NameSize = 14 },
		["gate.clamp"] = new CircuitLookEntry { Id = "gate.clamp", Name = "Clamp", NameSize = 14 },
		// Comparison
		["gate.equal"] = new CircuitLookEntry { Id = "gate.equal", Name = "Equal", NameSize = 14 },
		["gate.not_equal"] = new CircuitLookEntry { Id = "gate.not_equal", Name = "Not Equal", NameSize = 14 },
		["gate.less"] = new CircuitLookEntry { Id = "gate.less", Name = "Less", NameSize = 14 },
		["gate.less_equal"] = new CircuitLookEntry { Id = "gate.less_equal", Name = "Less or Equal", NameSize = 14 },
		["gate.greater"] = new CircuitLookEntry { Id = "gate.greater", Name = "Greater", NameSize = 14 },
		["gate.greater_equal"] = new CircuitLookEntry { Id = "gate.greater_equal", Name = "Greater or Equal", NameSize = 14 },
		// Logic
		["gate.and"] = new CircuitLookEntry { Id = "gate.and", Name = "And", NameSize = 14 },
		["gate.or"] = new CircuitLookEntry { Id = "gate.or", Name = "Or", NameSize = 14 },
		["gate.xor"] = new CircuitLookEntry { Id = "gate.xor", Name = "Xor", NameSize = 14 },
		["gate.not"] = new CircuitLookEntry { Id = "gate.not", Name = "Not", NameSize = 14 },
		["gate.nand"] = new CircuitLookEntry { Id = "gate.nand", Name = "Nand", NameSize = 14 },
		["gate.nor"] = new CircuitLookEntry { Id = "gate.nor", Name = "Nor", NameSize = 14 },
		["gate.xnor"] = new CircuitLookEntry { Id = "gate.xnor", Name = "Xnor", NameSize = 14 },
		["gate.voice_command"] = new CircuitLookEntry { Id = "gate.voice_command", Name = "Removed", NameSize = 12 },
		// Memory
		["gate.latch"] = new CircuitLookEntry { Id = "gate.latch", Name = "Latch", NameSize = 14 },
		["gate.toggle"] = new CircuitLookEntry { Id = "gate.toggle", Name = "Toggle", NameSize = 14 },
		["gate.counter"] = new CircuitLookEntry { Id = "gate.counter", Name = "Counter", NameSize = 14 },
		// Time
		["gate.timer"] = new CircuitLookEntry { Id = "gate.timer", Name = "Timer", NameSize = 14 },
		["gate.pulse"] = new CircuitLookEntry { Id = "gate.pulse", Name = "Pulse", NameSize = 14 },
		["gate.delay"] = new CircuitLookEntry { Id = "gate.delay", Name = "Delay", NameSize = 14 },
		// Selection
		["gate.player_filter"] = new CircuitLookEntry { Id = "gate.player_filter", Name = "Player Filter", NameSize = 14 },
		["gate.if"] = new CircuitLookEntry { Id = "gate.if", Name = "If", NameSize = 14 },
		["gate.select"] = new CircuitLookEntry { Id = "gate.select", Name = "Select", NameSize = 14 },
		// Trigonometry
		["gate.sin"] = new CircuitLookEntry { Id = "gate.sin", Name = "Sin", NameSize = 14 },
		["gate.cos"] = new CircuitLookEntry { Id = "gate.cos", Name = "Cos", NameSize = 14 },
		["gate.tan"] = new CircuitLookEntry { Id = "gate.tan", Name = "Tan", NameSize = 14 },
		["gate.asin"] = new CircuitLookEntry { Id = "gate.asin", Name = "Asin", NameSize = 14 },
		["gate.acos"] = new CircuitLookEntry { Id = "gate.acos", Name = "Acos", NameSize = 14 },
		["gate.atan"] = new CircuitLookEntry { Id = "gate.atan", Name = "Atan", NameSize = 14 },
		["gate.atan2"] = new CircuitLookEntry { Id = "gate.atan2", Name = "Atan2", NameSize = 14 },
		// Vector
		["gate.vector_compose"] = new CircuitLookEntry { Id = "gate.vector_compose", Name = "Vector Compose", NameSize = 14 },
		["gate.vector_split"] = new CircuitLookEntry { Id = "gate.vector_split", Name = "Vector Split", NameSize = 14 },
		["gate.vector_add"] = new CircuitLookEntry { Id = "gate.vector_add", Name = "Vector Add", NameSize = 14 },
		["gate.vector_subtract"] = new CircuitLookEntry { Id = "gate.vector_subtract", Name = "Vector Subtract", NameSize = 14 },
		["gate.vector_scale"] = new CircuitLookEntry { Id = "gate.vector_scale", Name = "Vector Scale", NameSize = 14 },
		["gate.vector_length"] = new CircuitLookEntry { Id = "gate.vector_length", Name = "Vector Length", NameSize = 14 },
		["gate.vector_normalize"] = new CircuitLookEntry { Id = "gate.vector_normalize", Name = "Vector Normalize", NameSize = 14 },
		["gate.vector_dot"] = new CircuitLookEntry { Id = "gate.vector_dot", Name = "Vector Dot", NameSize = 14 },
		["gate.vector_cross"] = new CircuitLookEntry { Id = "gate.vector_cross", Name = "Vector Cross", NameSize = 14 },
		["gate.vector_distance"] = new CircuitLookEntry { Id = "gate.vector_distance", Name = "Vector Distance", NameSize = 14 },
		["gate.angle_compose"] = new CircuitLookEntry { Id = "gate.angle_compose", Name = "Angle Compose", NameSize = 14 },
		["gate.angle_split"] = new CircuitLookEntry { Id = "gate.angle_split", Name = "Angle Split", NameSize = 14 },
		// String
		["gate.string_concat"] = new CircuitLookEntry { Id = "gate.string_concat", Name = "Concat", NameSize = 14 },
		["gate.string_length"] = new CircuitLookEntry { Id = "gate.string_length", Name = "Text Length", NameSize = 14 },
		["gate.string_upper"] = new CircuitLookEntry { Id = "gate.string_upper", Name = "Upper", NameSize = 14 },
		["gate.string_lower"] = new CircuitLookEntry { Id = "gate.string_lower", Name = "Lower", NameSize = 14 },
		["gate.string_substring"] = new CircuitLookEntry { Id = "gate.string_substring", Name = "Substring", NameSize = 14 },
		["gate.string_find"] = new CircuitLookEntry { Id = "gate.string_find", Name = "Find", NameSize = 14 },
		["gate.string_replace"] = new CircuitLookEntry { Id = "gate.string_replace", Name = "Replace", NameSize = 14 },
		["gate.string_equal"] = new CircuitLookEntry { Id = "gate.string_equal", Name = "Text Equal", NameSize = 14 },
		["gate.number_to_string"] = new CircuitLookEntry { Id = "gate.number_to_string", Name = "Number to Text", NameSize = 14 },
		["gate.string_to_number"] = new CircuitLookEntry { Id = "gate.string_to_number", Name = "Text to Number", NameSize = 14 },
		["chip"] = new CircuitLookEntry { Id = "chip", Name = "Chip", NameSize = 14 },
		// Inputs
		["input.keypad"] = new CircuitLookEntry { Id = "input.keypad", Name = "Keypad", NameSize = 11 },
		["input.microphone"] = new CircuitLookEntry { Id = "input.microphone", Name = "Removed", NameSize = 11 },
		["display.camera"] = new CircuitLookEntry { Id = "display.camera", Name = "CCTV", NameSize = 13 },
		["display.monitor"] = new CircuitLookEntry { Id = "display.monitor", Name = "Flatscreen", NameSize = 10 },
		["input.button"] = new CircuitLookEntry { Id = "input.button", Name = "Button", NameSize = 16 },
		["input.constant"] = new CircuitLookEntry { Id = "input.constant", Name = "Constant", NameSize = 16 },
		["input.numpad"] = new CircuitLookEntry { Id = "input.numpad", Name = "Numpad", NameSize = 16 },
		["input.numpad_output"] = new CircuitLookEntry { Id = "input.numpad_output", Name = "Numpad Out", NameSize = 14 },
		["input.pod"] = new CircuitLookEntry { Id = "input.pod", Name = "Pod Controller", NameSize = 16 },
		// Displays
		["display.lamp"] = new CircuitLookEntry { Id = "display.lamp", Name = "Lamp", NameSize = 16 },
		["display.indicator"] = new CircuitLookEntry { Id = "display.indicator", Name = "Indicator", NameSize = 16 },
		["display.text_screen"] = new CircuitLookEntry { Id = "display.text_screen", Name = "Text Screen", NameSize = 10, Face = CircuitLookFace.Text, FaceColor = "#ffffff" },
		["display.gauge"] = new CircuitLookEntry { Id = "display.gauge", Name = "Gauge", NameSize = 10, Face = CircuitLookFace.Text, FaceColor = "#ffffff" },
		["display.progress"] = new CircuitLookEntry { Id = "display.progress", Name = "Progress", NameSize = 10, Face = CircuitLookFace.Text, FaceColor = "#ffffff" },
		["display.graph"] = new CircuitLookEntry { Id = "display.graph", Name = "Graph", NameSize = 10, Face = CircuitLookFace.Text, FaceColor = "#ffffff" },
		["display.digital_screen"] = new CircuitLookEntry { Id = "display.digital_screen", Name = "Digital Screen", NameSize = 10, Face = CircuitLookFace.Digital, FaceColor = "#ffb347" },
		["display.console_screen"] = new CircuitLookEntry { Id = "display.console_screen", Name = "Console", NameSize = 10, Face = CircuitLookFace.Console, FaceColor = "#54c46f" },
		["display.sound_emitter"] = new CircuitLookEntry { Id = "display.sound_emitter", Name = "Sound Emitter", NameSize = 16 },
		["output.voice_speaker"] = new CircuitLookEntry { Id = "output.voice_speaker", Name = "Removed", NameSize = 12 },
		// Sensors
		["sensor.gps"] = new CircuitLookEntry { Id = "sensor.gps", Name = "GPS", NameSize = 16 },
		["sensor.gyroscope"] = new CircuitLookEntry { Id = "sensor.gyroscope", Name = "Gyroscope", NameSize = 16 },
		["sensor.speedometer"] = new CircuitLookEntry { Id = "sensor.speedometer", Name = "Speedometer", NameSize = 14 },
		["sensor.ranger"] = new CircuitLookEntry { Id = "sensor.ranger", Name = "Ranger", NameSize = 16 },
		["sensor.target_finder"] = new CircuitLookEntry { Id = "sensor.target_finder", Name = "Target Finder", NameSize = 16 },
		["sensor.zone"] = new CircuitLookEntry { Id = "sensor.zone", Name = "Zone", NameSize = 16 },
		["sensor.player_info"] = new CircuitLookEntry { Id = "sensor.player_info", Name = "Player Info", NameSize = 14 },
		["sensor.object_info"] = new CircuitLookEntry { Id = "sensor.object_info", Name = "Object Info", NameSize = 14 },
		// Physics
		["physics.prop_control"] = new CircuitLookEntry { Id = "physics.prop_control", Name = "Prop Control", NameSize = 14 },
		["physics.forcer"] = new CircuitLookEntry { Id = "physics.forcer", Name = "Forcer", NameSize = 16 },
		["physics.vector_thruster"] = new CircuitLookEntry { Id = "physics.vector_thruster", Name = "Vector Thruster", NameSize = 11 },
		["physics.hoverball"] = new CircuitLookEntry { Id = "physics.hoverball", Name = "Hoverball", NameSize = 16 },
		["physics.hydraulic"] = new CircuitLookEntry { Id = "physics.hydraulic", Name = "Hydraulic", NameSize = 16 },
		["physics.weight"] = new CircuitLookEntry { Id = "physics.weight", Name = "Weight", NameSize = 16 },
		["physics.servo"] = new CircuitLookEntry { Id = "physics.servo", Name = "Servo", NameSize = 16 },
		["physics.magnet"] = new CircuitLookEntry { Id = "physics.magnet", Name = "Magnet", NameSize = 16 },
		["physics.latch"] = new CircuitLookEntry { Id = "physics.latch", Name = "Weld Latch", NameSize = 16 },
		["physics.wheel"] = new CircuitLookEntry { Id = "physics.wheel", Name = "Wheel", NameSize = 16 },
		// Comms
		["comms.radio"] = new CircuitLookEntry { Id = "comms.radio", Name = "Radio", NameSize = 14 },
		["comms.plug"] = new CircuitLookEntry { Id = "comms.plug", Name = "Plug", NameSize = 14 },
		["comms.socket"] = new CircuitLookEntry { Id = "comms.socket", Name = "Socket", NameSize = 14 },
		["comms.notifier"] = new CircuitLookEntry { Id = "comms.notifier", Name = "Notifier", NameSize = 14 },

	};

	static readonly Dictionary<string, Model> models = new();
	static readonly Dictionary<string, CircuitLookEntry> extensions = new();

	public static CircuitLookEntry Metadata( string id )
	{
		if ( string.IsNullOrEmpty( id ) ) return null;
		if ( entries.TryGetValue( id, out var entry ) ) return entry;
		var extension = CircuitExtensions.Find( id );
		if ( extension is null ) return null;
		return new CircuitLookEntry { Id = id, Name = extension.Title, NameSize = 14 };
	}

	public static CircuitLookEntry Find( string id, int district = 0 )
	{
		if ( string.IsNullOrEmpty( id ) ) return null;
		if ( entries.TryGetValue( id, out var metadata ) ) return CircuitField.Resolve( metadata, district );
		// V1 registers one exact authored path. Never derive a district variant or substitute a body.
		var entry = CircuitExtensions.Find( id );
		if ( entry is null || district != 0 ) return null;
		var model = Model( entry.ModelPath );
		if ( model is null ) return null;
		var size = model.Bounds.Size;
		if ( size.x <= 0 || size.y <= 0 || size.z <= 0 ) return null;
		if ( extensions.TryGetValue( id, out var cached ) && cached.ModelPath == entry.ModelPath &&
			cached.Name == entry.Title && cached.Size == new Vector3( size.y, size.x, size.z ) ) return cached;
		return extensions[id] = new CircuitLookEntry
		{
			Id = id, ModelPath = entry.ModelPath, Name = entry.Title, NameSize = 14,
			Size = new Vector3( size.y, size.x, size.z ), Tint = Color.White
		};
	}
	public static bool Available( string id ) => Find( id ) is not null;

	// A local asset may arrive late. Never cache a failed lookup or hand an error model to a renderer.
	public static Model Model( string path )
	{
		if ( string.IsNullOrEmpty( path ) ) return null;
		if ( models.TryGetValue( path, out var model ) && model is not null && !model.IsError ) return model;
		if ( !FileSystem.Mounted.FileExists( path + "_c" ) &&
			!FileSystem.Mounted.FileExists( path ) ) return null;
		model = Model.Load( path );
		if ( model is null || model.IsError || !CircuitPlacement.IsFinite( model.Bounds.Center ) ||
			!CircuitPlacement.IsFinite( model.Bounds.Size ) ) return null;
		var size = model.Bounds.Size;
		if ( size.x <= 0 || size.y <= 0 || size.z <= 0 )
		{
			// A flat legend can render without depth. Never cache a degenerate solid.
			if ( path != CircuitField.Root + "face.vmdl" || size.y <= 0 || size.z <= 0 ) return null;
		}
		models[path] = model;
		return model;
	}

	public static Transform Place( Transform surface, CircuitLookEntry look ) => CircuitField.Place( surface, look );

	/// <summary>
	/// The ghost tint for a look: the part's own colour, at the shared ghost strength
	/// (see <see cref="CircuitLook.Ghost"/>).
	/// </summary>
	public static Color GhostTint( CircuitLookEntry look, bool valid ) => look.Tint * CircuitLook.Ghost( valid );
}
