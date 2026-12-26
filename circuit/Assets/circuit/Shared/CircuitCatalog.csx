/// <summary>
/// Everything the Circuit tools can spawn, in menu order. Scripts can't find types by
/// reflection, so each spawnable component is listed here once. Ids never change once released.
/// </summary>
public static class CircuitCatalog
{
	const string Arithmetic = "#circuit.category.arithmetic";
	const string Comparison = "#circuit.category.comparison";
	const string Logic = "#circuit.category.logic";
	const string Memory = "#circuit.category.memory";
	const string Timing = "#circuit.category.time";
	const string Selection = "#circuit.category.selection";
	const string Trig = "#circuit.category.trig";
	const string Vectors = "#circuit.category.vector";
	const string Strings = "#circuit.category.string";
	const string Inputs = "#circuit.category.input";
	const string Displays = "#circuit.category.display";
	const string Sensors = "#circuit.category.sensor";
	const string Physics = "#circuit.category.physics";
	const string Comms = "#circuit.category.comms";
	const string Chips = "#circuit.category.chip";

	static readonly CircuitCatalogFactory factory = new();

	public static CircuitComponent Make( string id, GameObject go ) => factory.Make( id, go );
	static readonly List<CircuitCatalogEntry> entries = new()
	{
		new( "gate.add", "#circuit.gate.add", Arithmetic, "add", null ),
		new( "gate.subtract", "#circuit.gate.subtract", Arithmetic, "remove", null ),
		new( "gate.multiply", "#circuit.gate.multiply", Arithmetic, "close", null ),
		new( "gate.divide", "#circuit.gate.divide", Arithmetic, "percent", null ),
		new( "gate.modulo", "#circuit.gate.modulo", Arithmetic, "percent", null ),
		new( "gate.power", "#circuit.gate.power", Arithmetic, "superscript", null ),
		new( "gate.min", "#circuit.gate.min", Arithmetic, "south", null ),
		new( "gate.max", "#circuit.gate.max", Arithmetic, "north", null ),
		new( "gate.negate", "#circuit.gate.negate", Arithmetic, "exposure_neg_1", null ),
		new( "gate.abs", "#circuit.gate.abs", Arithmetic, "unfold_less", null ),
		new( "gate.floor", "#circuit.gate.floor", Arithmetic, "vertical_align_bottom", null ),
		new( "gate.ceil", "#circuit.gate.ceil", Arithmetic, "vertical_align_top", null ),
		new( "gate.round", "#circuit.gate.round", Arithmetic, "vertical_align_center", null ),
		new( "gate.sqrt", "#circuit.gate.sqrt", Arithmetic, "functions", null ),
		new( "gate.clamp", "#circuit.gate.clamp", Arithmetic, "compress", null ),
		new( "gate.remap", "#circuit.gate.remap", Arithmetic, "linear_scale", null ),
		new( "gate.random", "#circuit.gate.random", Arithmetic, "casino", null ),
		new( "gate.equal", "#circuit.gate.equal", Comparison, "drag_handle", null ),
		new( "gate.not_equal", "#circuit.gate.not_equal", Comparison, "code_off", null ),
		new( "gate.less", "#circuit.gate.less", Comparison, "chevron_left", null ),
		new( "gate.less_equal", "#circuit.gate.less_equal", Comparison, "chevron_left", null ),
		new( "gate.greater", "#circuit.gate.greater", Comparison, "chevron_right", null ),
		new( "gate.greater_equal", "#circuit.gate.greater_equal", Comparison, "chevron_right", null ),
		new( "gate.and", "#circuit.gate.and", Logic, "join_inner", null ),
		new( "gate.or", "#circuit.gate.or", Logic, "join_full", null ),
		new( "gate.xor", "#circuit.gate.xor", Logic, "join_left", null ),
		new( "gate.not", "#circuit.gate.not", Logic, "block", null ),
		new( "gate.nand", "#circuit.gate.nand", Logic, "join_inner", null ),
		new( "gate.nor", "#circuit.gate.nor", Logic, "join_full", null ),
		new( "gate.xnor", "#circuit.gate.xnor", Logic, "join_left", null ),
		new( "gate.player_filter", "#circuit.gate.player_filter", Logic, "person_search", null ),
		new( "gate.latch", "#circuit.gate.latch", Memory, "save", null ),
		new( "gate.toggle", "#circuit.gate.toggle", Memory, "toggle_on", null ),
		new( "gate.counter", "#circuit.gate.counter", Memory, "pin", null ),
		new( "gate.timer", "#circuit.gate.timer", Timing, "timer", null ),
		new( "gate.pulse", "#circuit.gate.pulse", Timing, "monitor_heart", null ),
		new( "gate.delay", "#circuit.gate.delay", Timing, "hourglass_bottom", null ),
		new( "gate.on_change", "#circuit.gate.on_change", Timing, "notification_important", null ),
		new( "gate.smooth", "#circuit.gate.smooth", Timing, "moving", null ),
		new( "gate.sequencer", "#circuit.gate.sequencer", Timing, "view_week", null ),
		new( "gate.if", "#circuit.gate.if", Selection, "call_split", null ),
		new( "gate.select", "#circuit.gate.select", Selection, "alt_route", null ),
		new( "gate.list", "#circuit.gate.list", Selection, "format_list_numbered", null ),
		new( "gate.sin", "#circuit.gate.sin", Trig, "show_chart", null ),
		new( "gate.cos", "#circuit.gate.cos", Trig, "show_chart", null ),
		new( "gate.tan", "#circuit.gate.tan", Trig, "show_chart", null ),
		new( "gate.asin", "#circuit.gate.asin", Trig, "show_chart", null ),
		new( "gate.acos", "#circuit.gate.acos", Trig, "show_chart", null ),
		new( "gate.atan", "#circuit.gate.atan", Trig, "show_chart", null ),
		new( "gate.atan2", "#circuit.gate.atan2", Trig, "explore", null ),
		new( "gate.vector_compose", "#circuit.gate.vector_compose", Vectors, "open_with", null ),
		new( "gate.vector_split", "#circuit.gate.vector_split", Vectors, "call_split", null ),
		new( "gate.vector_add", "#circuit.gate.vector_add", Vectors, "add_circle", null ),
		new( "gate.vector_subtract", "#circuit.gate.vector_subtract", Vectors, "remove_circle", null ),
		new( "gate.vector_scale", "#circuit.gate.vector_scale", Vectors, "zoom_out_map", null ),
		new( "gate.vector_length", "#circuit.gate.vector_length", Vectors, "straighten", null ),
		new( "gate.vector_normalize", "#circuit.gate.vector_normalize", Vectors, "north_east", null ),
		new( "gate.vector_dot", "#circuit.gate.vector_dot", Vectors, "fiber_manual_record", null ),
		new( "gate.vector_cross", "#circuit.gate.vector_cross", Vectors, "close", null ),
		new( "gate.vector_distance", "#circuit.gate.vector_distance", Vectors, "straighten", null ),
		new( "gate.look_at", "#circuit.gate.look_at", Vectors, "my_location", null ),
		new( "gate.angle_compose", "#circuit.gate.angle_compose", Vectors, "3d_rotation", null ),
		new( "gate.angle_split", "#circuit.gate.angle_split", Vectors, "3d_rotation", null ),
		new( "gate.string_concat", "#circuit.gate.string_concat", Strings, "join_right", null ),
		new( "gate.string_length", "#circuit.gate.string_length", Strings, "format_size", null ),
		new( "gate.string_upper", "#circuit.gate.string_upper", Strings, "text_increase", null ),
		new( "gate.string_lower", "#circuit.gate.string_lower", Strings, "text_decrease", null ),
		new( "gate.string_substring", "#circuit.gate.string_substring", Strings, "content_cut", null ),
		new( "gate.string_find", "#circuit.gate.string_find", Strings, "search", null ),
		new( "gate.string_replace", "#circuit.gate.string_replace", Strings, "find_replace", null ),
		new( "gate.string_equal", "#circuit.gate.string_equal", Strings, "drag_handle", null ),
		new( "gate.number_to_string", "#circuit.gate.number_to_string", Strings, "text_fields", null ),
		new( "gate.string_to_number", "#circuit.gate.string_to_number", Strings, "pin", null ),
		new( "input.button", "#circuit.component.button", Inputs, "smart_button", null ),
		new( "input.constant", "#circuit.component.constant", Inputs, "pin", null ),
		new( "input.numpad", "#circuit.component.numpad", Inputs, "dialpad", null ),
		new( "input.numpad_output", "#circuit.component.numpad_output", Inputs, "keyboard", null ),
		new( "input.pod", "#circuit.component.pod", Inputs, "sports_esports", null ),
		new( "control.fading_door", "#circuit.component.fading_door", Inputs, "door_front", null ),
		new( "input.keypad", "#circuit.component.keypad", Inputs, "dialpad", null ),
		new( "display.camera", "#circuit.component.feed_camera", Displays, "videocam", null ),
		new( "display.monitor", "#circuit.component.monitor", Displays, "monitor", null ),
		new( "display.lamp", "#circuit.component.lamp", Displays, "lightbulb", null ),
		new( "display.indicator", "#circuit.component.indicator", Displays, "emoji_objects", null ),
		new( "display.text_screen", "#circuit.component.text_screen", Displays, "text_fields", null ),
		new( "display.gauge", "#circuit.component.gauge", Displays, "text_fields", null ),
		new( "display.progress", "#circuit.component.progress", Displays, "text_fields", null ),
		new( "display.graph", "#circuit.component.graph", Displays, "text_fields", null ),
		new( "display.digital_screen", "#circuit.component.digital_screen", Displays, "grid_on", null ),
		new( "display.console_screen", "#circuit.component.console_screen", Displays, "terminal", null ),
		new( "display.sound_emitter", "#circuit.component.sound_emitter", Displays, "volume_up", null ),
		new( "sensor.gps", "#circuit.component.gps", Sensors, "my_location", null ),
		new( "sensor.gyroscope", "#circuit.component.gyroscope", Sensors, "explore", null ),
		new( "sensor.speedometer", "#circuit.component.speedometer", Sensors, "speed", null ),
		new( "sensor.ranger", "#circuit.component.ranger", Sensors, "straighten", null ),
		new( "sensor.target_finder", "#circuit.component.target_finder", Sensors, "gps_fixed", null ),
		new( "sensor.zone", "#circuit.component.zone", Sensors, "radar", null ),
		new( "sensor.player_info", "#circuit.component.player_info", Sensors, "badge", null ),
		new( "sensor.object_info", "#circuit.component.object_info", Sensors, "info", null ),
		new( "physics.forcer", "#circuit.component.forcer", Physics, "keyboard_double_arrow_right", null ),
		new( "physics.vector_thruster", "#circuit.component.vector_thruster", Physics, "rocket_launch", null ),
		new( "physics.hoverball", "#circuit.component.hoverball", Physics, "flight", null ),
		new( "physics.hydraulic", "#circuit.component.hydraulic", Physics, "unfold_more", null ),
		new( "physics.servo", "#circuit.component.servo", Physics, "rotate_right", null ),
		new( "physics.magnet", "#circuit.component.magnet", Physics, "attractions", null ),
		new( "physics.weight", "#circuit.component.weight", Physics, "fitness_center", null ),
		new( "physics.latch", "#circuit.component.latch", Physics, "link", null ),
		new( "physics.wheel", "#circuit.component.wheel", Physics, "tire_repair", null ),
		new( "physics.prop_control", "#circuit.component.prop_control", Physics, "format_paint", null ),
		new( "comms.radio", "#circuit.component.radio", Comms, "settings_input_antenna", null ),
		new( "comms.plug", "#circuit.component.plug", Comms, "power", null ),
		new( "comms.socket", "#circuit.component.socket", Comms, "electrical_services", null ),
		new( "comms.notifier", "#circuit.component.notifier", Comms, "notifications", null ),
		new( "chip", "#circuit.chip.title", Chips, "developer_board", null ),
	};

	static readonly IReadOnlyList<CircuitCatalogEntry> builtins = entries.AsReadOnly();

	// Search words for each entry and category: the English name the sheet shows, plus common
	// synonyms. Search data only, never shown (scripts can't read translated titles).
	static readonly Dictionary<string, string> words = new()
	{
		[Arithmetic] = "arithmetic maths math",
		[Comparison] = "comparison compare",
		[Logic] = "logic boolean",
		[Memory] = "memory store",
		[Timing] = "time timing",
		[Selection] = "selection choose",
		[Trig] = "trigonometry trig angle",
		[Vectors] = "vector vectors",
		[Strings] = "string strings text",
		[Inputs] = "controls input inputs controls",
		[Displays] = "media display displays output",
		[Sensors] = "sensors sensor",
		[Physics] = "physics",
		[Comms] = "connections comms communication wireless",
		[Chips] = "chips chip expression e2",
		["gate.add"] = "add plus sum",
		["comms.notifier"] = "notifier notify remote notification alert message pager",
		["gate.subtract"] = "subtract minus difference",
		["gate.multiply"] = "multiply times product",
		["gate.divide"] = "divide division quotient",
		["gate.modulo"] = "modulo remainder mod",
		["gate.power"] = "power exponent pow",
		["gate.min"] = "min minimum smallest",
		["gate.max"] = "max maximum largest",
		["gate.negate"] = "negate negative invert sign",
		["gate.abs"] = "absolute abs",
		["gate.floor"] = "floor round down",
		["gate.ceil"] = "ceiling ceil round up",
		["gate.round"] = "round",
		["gate.sqrt"] = "square root sqrt",
		["gate.clamp"] = "clamp limit range",
		["gate.equal"] = "equal equals same",
		["gate.not_equal"] = "not equal different",
		["gate.less"] = "less than smaller",
		["gate.less_equal"] = "less or equal",
		["gate.greater"] = "greater than bigger",
		["gate.greater_equal"] = "greater or equal",
		["gate.and"] = "and all",
		["gate.or"] = "or any",
		["gate.xor"] = "xor exclusive or",
		["gate.player_filter"] = "player filter allowlist whitelist blocklist blacklist steamid steamid64 allowed blocked player list",
		["gate.not"] = "not invert inverse",
		["gate.nand"] = "nand not and",
		["gate.nor"] = "nor not or",
		["gate.xnor"] = "xnor exclusive nor",
		["gate.latch"] = "latch hold store flip flop",
		["gate.toggle"] = "toggle switch flip",
		["gate.counter"] = "counter count increment",
		["gate.timer"] = "timer clock stopwatch",
		["gate.pulse"] = "pulse clock oscillator blink",
		["gate.delay"] = "delay wait",
		["gate.on_change"] = "on change changed pulse previous detect",
		["gate.smooth"] = "smooth ease follow slowly move towards",
		["gate.sequencer"] = "sequencer steps sequence order chase",
		["gate.list"] = "list array count entry nearest random contains pick",
		["gate.remap"] = "remap scale range map convert",
		["gate.random"] = "random chance dice number",
		["gate.look_at"] = "look at face towards aim direction angle",
		["gate.if"] = "if condition then else",
		["gate.select"] = "select multiplexer mux choose",
		["gate.sin"] = "sine sin",
		["gate.cos"] = "cosine cos",
		["gate.tan"] = "tangent tan",
		["gate.asin"] = "arcsine asin inverse sine",
		["gate.acos"] = "arccosine acos inverse cosine",
		["gate.atan"] = "arctangent atan inverse tangent",
		["gate.atan2"] = "arctangent 2 atan2",
		["gate.vector_compose"] = "make vector compose build xyz",
		["gate.vector_split"] = "split vector xyz components",
		["gate.vector_add"] = "vector add plus sum",
		["gate.vector_subtract"] = "vector subtract minus",
		["gate.vector_scale"] = "vector scale multiply",
		["gate.vector_length"] = "vector length magnitude size",
		["gate.vector_normalize"] = "vector normalize normalise direction unit",
		["gate.vector_dot"] = "dot product",
		["gate.vector_cross"] = "cross product",
		["gate.vector_distance"] = "distance between",
		["gate.angle_compose"] = "make angle compose pitch yaw roll",
		["gate.angle_split"] = "split angle pitch yaw roll",
		["gate.string_concat"] = "join text concat concatenate append",
		["gate.string_length"] = "text length characters",
		["gate.string_upper"] = "uppercase upper capitals",
		["gate.string_lower"] = "lowercase lower",
		["gate.string_substring"] = "part of text substring slice",
		["gate.string_find"] = "find text search index",
		["gate.string_replace"] = "replace text substitute",
		["gate.string_equal"] = "text equal compare same",
		["gate.number_to_string"] = "number to text convert format",
		["gate.string_to_number"] = "text to number convert parse",
		["input.button"] = "button press switch lock disable user who filter",
		["input.constant"] = "constant value fixed",
		["input.numpad"] = "numpad input numpad output listen send keyboard key lock disable",
		["input.numpad_output"] = "numpad output keyboard key",
		["input.pod"] = "pod controller seat controller driver vehicle keys eject lock",
		["control.fading_door"] = "fading door fade existing owned prop apply attach access control security lock open close filter user picked hacked",
		["input.keypad"] = "pin keypad code passcode access control security lock lock disable user who filter",
		["display.camera"] = "cctv camera video screen feed surveillance security live",
		["display.monitor"] = "cctv monitor cctv flatscreen flat screen flat panel tv television video feed surveillance security live display",
		["display.lamp"] = "lamp light indicator level gradient colour color",
		["display.indicator"] = "indicator light colour color",
		["display.text_screen"] = "screen text screen display gauge progress bar graph console screen lines pixels digital screen video monitor tv cctv monitor cctv flatscreen flat screen flat panel television",
		["display.digital_screen"] = "digital screen pixels display",
		["display.console_screen"] = "console screen lines display",
		["display.sound_emitter"] = "sound emitter speaker audio",
		["sensor.gps"] = "motion sensor gps position location gyroscope rotation pitch roll yaw speedometer speed velocity",
		["sensor.gyroscope"] = "gyroscope angle rotation",
		["sensor.speedometer"] = "speedometer speed velocity",
		["sensor.ranger"] = "range sensor ranger distance trace beam",
		["sensor.target_finder"] = "target finder nearest player prop",
		["sensor.zone"] = "zone area trigger player detector entered left who is here alarm",
		["sensor.player_info"] = "player info name steamid health position aim who",
		["sensor.object_info"] = "object info entity position speed health owner",
		["physics.prop_control"] = "prop control colour color visible hide solid nocollide",
		["physics.forcer"] = "force beam forcer push pull force on filter",
		["physics.vector_thruster"] = "vector thruster thrust rocket on power reverse fly",
		["physics.hoverball"] = "hoverball controller hover height up down",
		["physics.hydraulic"] = "hydraulic controller winch muscle length on open close speed",
		["physics.servo"] = "servo hinge steering angle rotation on open close speed",
		["physics.magnet"] = "magnet electromagnet pickup lifting crane release throw filter",
		["physics.weight"] = "adjustable weight mass on off",
		["physics.latch"] = "weld latch nocollide",
		["physics.wheel"] = "wheel drive car vehicle tyre tire throttle brake steer on reverse",
		["comms.radio"] = "wireless radio channel",
		["comms.plug"] = "data connector plug socket data plug data socket",
		["comms.socket"] = "data socket",
		["chip"] = "expression chip program code e2",
	};

	/// <summary>
	/// The search words (English name and synonyms) of an entry id or category phrase, or "".
	/// </summary>
	public static string Words( string key )
	{
		if ( key is null ) return "";
		if ( words.TryGetValue( key, out var found ) ) return found;
		var entry = CircuitExtensions.Find( key );
		return entry is null ? "" : entry.Title + " " + entry.Category + " " + entry.Keywords;
	}

	/// <summary>Exclude exact item IDs at shared startup. Later calls only add exclusions.</summary>
	public static bool Exclude( string[] ids ) => CircuitGameItems.Exclude( ids );

	public static bool ExcludePhysicsParts( string[] ids )
	{
		if ( ids is null ) return false;
		foreach ( var id in ids )
			if ( !entries.Any( entry => entry.Category == Physics && entry.Id == id ) ) return false;
		return Exclude( ids );
	}

	internal static bool IsExcluded( string id ) => !CircuitGameItems.Allows( id );

	// Saves and pasted roots bypass the placement tools. Older physics parts
	// can lack a catalog ID, so also check the actual component before activation.
	internal static bool Allowed( CircuitComponent part )
	{
		if ( CircuitGameItems.Revision() == 0 ) return true;
		if ( IsExcluded( part.CatalogId ) ) return false;
		if ( part is CircuitForcer ) return !IsExcluded( "physics.forcer" );
		if ( part is CircuitWeldLatch ) return !IsExcluded( "physics.latch" );
		if ( part is CircuitVectorThruster ) return !IsExcluded( "physics.vector_thruster" );
		if ( part is CircuitHoverball ) return !IsExcluded( "physics.hoverball" );
		if ( part is CircuitHydraulicController ) return !IsExcluded( "physics.hydraulic" );
		if ( part is CircuitServo ) return !IsExcluded( "physics.servo" );
		if ( part is CircuitMagnet ) return !IsExcluded( "physics.magnet" );
		if ( part is CircuitWeight ) return !IsExcluded( "physics.weight" );
		if ( part is CircuitWheel ) return !IsExcluded( "physics.wheel" );
		if ( part is CircuitPropControl ) return !IsExcluded( "physics.prop_control" );
		if ( part is CircuitChipComponent ) return !IsExcluded( "chip" );
		if ( part is CircuitFadingDoor ) return !IsExcluded( "control.fading_door" );
		return true;
	}

	/// <summary>Original entries only, in their original order.</summary>
	public static IReadOnlyList<CircuitCatalogEntry> Builtins() => builtins;

	/// <summary>
	/// Every entry, in menu order.
	/// </summary>
	public static IReadOnlyList<CircuitCatalogEntry> All() => CircuitExtensions.Snapshot();

	/// <summary>
	/// The gates only, in menu order.
	/// </summary>
	public static IEnumerable<CircuitCatalogEntry> Gates() => entries.Where( x => x.IsGate && !IsExcluded( x.Id ) );

	/// <summary>
	/// The entry with this id, or null.
	/// </summary>
	public static CircuitCatalogEntry Find( string id )
	{
		if ( string.IsNullOrEmpty( id ) || IsExcluded( id ) ) return null;

		foreach ( var entry in entries )
		{
			if ( string.Equals( entry.Id, id, StringComparison.Ordinal ) ) return entry;
		}

		return CircuitExtensions.Find( id );
	}
}
