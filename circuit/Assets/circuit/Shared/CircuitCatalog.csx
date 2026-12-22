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
	static readonly List<CircuitCatalogEntry> entries = new()
	{
		new( "gate.add", "#circuit.gate.add", Arithmetic, "add", factory.CreateAddGate ),
		new( "gate.subtract", "#circuit.gate.subtract", Arithmetic, "remove", factory.CreateSubtractGate ),
		new( "gate.multiply", "#circuit.gate.multiply", Arithmetic, "close", factory.CreateMultiplyGate ),
		new( "gate.divide", "#circuit.gate.divide", Arithmetic, "percent", factory.CreateDivideGate ),
		new( "gate.modulo", "#circuit.gate.modulo", Arithmetic, "percent", factory.CreateModuloGate ),
		new( "gate.power", "#circuit.gate.power", Arithmetic, "superscript", factory.CreatePowerGate ),
		new( "gate.min", "#circuit.gate.min", Arithmetic, "south", factory.CreateMinGate ),
		new( "gate.max", "#circuit.gate.max", Arithmetic, "north", factory.CreateMaxGate ),
		new( "gate.negate", "#circuit.gate.negate", Arithmetic, "exposure_neg_1", factory.CreateNegateGate ),
		new( "gate.abs", "#circuit.gate.abs", Arithmetic, "unfold_less", factory.CreateAbsGate ),
		new( "gate.floor", "#circuit.gate.floor", Arithmetic, "vertical_align_bottom", factory.CreateFloorGate ),
		new( "gate.ceil", "#circuit.gate.ceil", Arithmetic, "vertical_align_top", factory.CreateCeilGate ),
		new( "gate.round", "#circuit.gate.round", Arithmetic, "vertical_align_center", factory.CreateRoundGate ),
		new( "gate.sqrt", "#circuit.gate.sqrt", Arithmetic, "functions", factory.CreateSqrtGate ),
		new( "gate.clamp", "#circuit.gate.clamp", Arithmetic, "compress", factory.CreateClampGate ),
		new( "gate.equal", "#circuit.gate.equal", Comparison, "drag_handle", factory.CreateEqualGate ),
		new( "gate.not_equal", "#circuit.gate.not_equal", Comparison, "code_off", factory.CreateNotEqualGate ),
		new( "gate.less", "#circuit.gate.less", Comparison, "chevron_left", factory.CreateLessGate ),
		new( "gate.less_equal", "#circuit.gate.less_equal", Comparison, "chevron_left", factory.CreateLessEqualGate ),
		new( "gate.greater", "#circuit.gate.greater", Comparison, "chevron_right", factory.CreateGreaterGate ),
		new( "gate.greater_equal", "#circuit.gate.greater_equal", Comparison, "chevron_right", factory.CreateGreaterEqualGate ),
		new( "gate.and", "#circuit.gate.and", Logic, "join_inner", factory.CreateAndGate ),
		new( "gate.or", "#circuit.gate.or", Logic, "join_full", factory.CreateOrGate ),
		new( "gate.xor", "#circuit.gate.xor", Logic, "join_left", factory.CreateXorGate ),
		new( "gate.not", "#circuit.gate.not", Logic, "block", factory.CreateNotGate ),
		new( "gate.nand", "#circuit.gate.nand", Logic, "join_inner", factory.CreateNandGate ),
		new( "gate.nor", "#circuit.gate.nor", Logic, "join_full", factory.CreateNorGate ),
		new( "gate.xnor", "#circuit.gate.xnor", Logic, "join_left", factory.CreateXnorGate ),
		new( "gate.player_filter", "#circuit.gate.player_filter", Logic, "person_search", factory.CreatePlayerFilterGate ),
		new( "gate.voice_command", "#circuit.gate.voice_command", Logic, "record_voice_over", factory.CreateVoiceCommandGate ),
		new( "gate.latch", "#circuit.gate.latch", Memory, "save", factory.CreateLatchGate ),
		new( "gate.toggle", "#circuit.gate.toggle", Memory, "toggle_on", factory.CreateToggleGate ),
		new( "gate.counter", "#circuit.gate.counter", Memory, "pin", factory.CreateCounterGate ),
		new( "gate.timer", "#circuit.gate.timer", Timing, "timer", factory.CreateTimerGate ),
		new( "gate.pulse", "#circuit.gate.pulse", Timing, "monitor_heart", factory.CreatePulseGate ),
		new( "gate.delay", "#circuit.gate.delay", Timing, "hourglass_bottom", factory.CreateDelayGate ),
		new( "gate.if", "#circuit.gate.if", Selection, "call_split", factory.CreateIfGate ),
		new( "gate.select", "#circuit.gate.select", Selection, "alt_route", factory.CreateSelectGate ),
		new( "gate.sin", "#circuit.gate.sin", Trig, "show_chart", factory.CreateSinGate ),
		new( "gate.cos", "#circuit.gate.cos", Trig, "show_chart", factory.CreateCosGate ),
		new( "gate.tan", "#circuit.gate.tan", Trig, "show_chart", factory.CreateTanGate ),
		new( "gate.asin", "#circuit.gate.asin", Trig, "show_chart", factory.CreateAsinGate ),
		new( "gate.acos", "#circuit.gate.acos", Trig, "show_chart", factory.CreateAcosGate ),
		new( "gate.atan", "#circuit.gate.atan", Trig, "show_chart", factory.CreateAtanGate ),
		new( "gate.atan2", "#circuit.gate.atan2", Trig, "explore", factory.CreateAtan2Gate ),
		new( "gate.vector_compose", "#circuit.gate.vector_compose", Vectors, "open_with", factory.CreateVectorComposeGate ),
		new( "gate.vector_split", "#circuit.gate.vector_split", Vectors, "call_split", factory.CreateVectorSplitGate ),
		new( "gate.vector_add", "#circuit.gate.vector_add", Vectors, "add_circle", factory.CreateVectorAddGate ),
		new( "gate.vector_subtract", "#circuit.gate.vector_subtract", Vectors, "remove_circle", factory.CreateVectorSubtractGate ),
		new( "gate.vector_scale", "#circuit.gate.vector_scale", Vectors, "zoom_out_map", factory.CreateVectorScaleGate ),
		new( "gate.vector_length", "#circuit.gate.vector_length", Vectors, "straighten", factory.CreateVectorLengthGate ),
		new( "gate.vector_normalize", "#circuit.gate.vector_normalize", Vectors, "north_east", factory.CreateVectorNormalizeGate ),
		new( "gate.vector_dot", "#circuit.gate.vector_dot", Vectors, "fiber_manual_record", factory.CreateVectorDotGate ),
		new( "gate.vector_cross", "#circuit.gate.vector_cross", Vectors, "close", factory.CreateVectorCrossGate ),
		new( "gate.vector_distance", "#circuit.gate.vector_distance", Vectors, "straighten", factory.CreateVectorDistanceGate ),
		new( "gate.angle_compose", "#circuit.gate.angle_compose", Vectors, "3d_rotation", factory.CreateAngleComposeGate ),
		new( "gate.angle_split", "#circuit.gate.angle_split", Vectors, "3d_rotation", factory.CreateAngleSplitGate ),
		new( "gate.string_concat", "#circuit.gate.string_concat", Strings, "join_right", factory.CreateStringConcatGate ),
		new( "gate.string_length", "#circuit.gate.string_length", Strings, "format_size", factory.CreateStringLengthGate ),
		new( "gate.string_upper", "#circuit.gate.string_upper", Strings, "text_increase", factory.CreateStringUpperGate ),
		new( "gate.string_lower", "#circuit.gate.string_lower", Strings, "text_decrease", factory.CreateStringLowerGate ),
		new( "gate.string_substring", "#circuit.gate.string_substring", Strings, "content_cut", factory.CreateStringSubstringGate ),
		new( "gate.string_find", "#circuit.gate.string_find", Strings, "search", factory.CreateStringFindGate ),
		new( "gate.string_replace", "#circuit.gate.string_replace", Strings, "find_replace", factory.CreateStringReplaceGate ),
		new( "gate.string_equal", "#circuit.gate.string_equal", Strings, "drag_handle", factory.CreateStringEqualGate ),
		new( "gate.number_to_string", "#circuit.gate.number_to_string", Strings, "text_fields", factory.CreateNumberToStringGate ),
		new( "gate.string_to_number", "#circuit.gate.string_to_number", Strings, "pin", factory.CreateStringToNumberGate ),
		new( "input.button", "#circuit.component.button", Inputs, "smart_button", factory.CreateButton ),
		new( "input.constant", "#circuit.component.constant", Inputs, "pin", factory.CreateConstant ),
		new( "input.numpad", "#circuit.component.numpad", Inputs, "dialpad", factory.CreateNumpadInput ),
		new( "input.numpad_output", "#circuit.component.numpad_output", Inputs, "keyboard", factory.CreateNumpadOutput ),
		new( "input.pod", "#circuit.component.pod", Inputs, "sports_esports", factory.CreatePodController ),
		new( "control.fading_door", "#circuit.component.fading_door", Inputs, "door_front", factory.CreateFadingDoor ),
		new( "input.keypad", "#circuit.component.keypad", Inputs, "dialpad", factory.CreateKeypad ),
		new( "input.microphone", "#circuit.component.microphone", Inputs, "mic", factory.CreateMicrophone ),
		new( "display.camera", "#circuit.component.feed_camera", Displays, "videocam", factory.CreateFeedCamera ),
		new( "display.monitor", "#circuit.component.monitor", Displays, "monitor", factory.CreateMonitor ),
		new( "display.lamp", "#circuit.component.lamp", Displays, "lightbulb", factory.CreateLamp ),
		new( "display.indicator", "#circuit.component.indicator", Displays, "emoji_objects", factory.CreateIndicator ),
		new( "display.text_screen", "#circuit.component.text_screen", Displays, "text_fields", factory.CreateTextScreen ),
		new( "display.gauge", "#circuit.component.gauge", Displays, "text_fields", factory.CreateMeterScreen ),
		new( "display.progress", "#circuit.component.progress", Displays, "text_fields", factory.CreateMeterScreen ),
		new( "display.graph", "#circuit.component.graph", Displays, "text_fields", factory.CreateMeterScreen ),
		new( "display.digital_screen", "#circuit.component.digital_screen", Displays, "grid_on", factory.CreateDigitalScreen ),
		new( "display.console_screen", "#circuit.component.console_screen", Displays, "terminal", factory.CreateConsoleScreen ),
		new( "display.sound_emitter", "#circuit.component.sound_emitter", Displays, "volume_up", factory.CreateSoundEmitter ),
		new( "output.voice_speaker", "#circuit.component.voice_speaker", Displays, "speaker", factory.CreateVoiceSpeaker ),
		new( "sensor.gps", "#circuit.component.gps", Sensors, "my_location", factory.CreateGps ),
		new( "sensor.gyroscope", "#circuit.component.gyroscope", Sensors, "explore", factory.CreateGyroscope ),
		new( "sensor.speedometer", "#circuit.component.speedometer", Sensors, "speed", factory.CreateSpeedometer ),
		new( "sensor.ranger", "#circuit.component.ranger", Sensors, "straighten", factory.CreateRanger ),
		new( "sensor.target_finder", "#circuit.component.target_finder", Sensors, "gps_fixed", factory.CreateTargetFinder ),
		new( "physics.forcer", "#circuit.component.forcer", Physics, "keyboard_double_arrow_right", factory.CreateForcer ),
		new( "physics.vector_thruster", "#circuit.component.vector_thruster", Physics, "rocket_launch", factory.CreateVectorThruster ),
		new( "physics.hoverball", "#circuit.component.hoverball", Physics, "flight", factory.CreateHoverball ),
		new( "physics.hydraulic", "#circuit.component.hydraulic", Physics, "unfold_more", factory.CreateHydraulicController ),
		new( "physics.servo", "#circuit.component.servo", Physics, "rotate_right", factory.CreateServo ),
		new( "physics.magnet", "#circuit.component.magnet", Physics, "attractions", factory.CreateMagnet ),
		new( "physics.weight", "#circuit.component.weight", Physics, "fitness_center", factory.CreateWeight ),
		new( "physics.latch", "#circuit.component.latch", Physics, "link", factory.CreateWeldLatch ),
		new( "comms.radio", "#circuit.component.radio", Comms, "settings_input_antenna", factory.CreateWirelessRadio ),
		new( "comms.plug", "#circuit.component.plug", Comms, "power", factory.CreateDataPlug ),
		new( "comms.socket", "#circuit.component.socket", Comms, "electrical_services", factory.CreateDataSocket ),
		new( "chip", "#circuit.chip.title", Chips, "developer_board", factory.CreateChipComponent ),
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
		["gate.voice_command"] = "voice command microphone phrase match speech trigger",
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
		["input.button"] = "button press switch",
		["input.constant"] = "constant value fixed",
		["input.numpad"] = "numpad input numpad output listen send keyboard key",
		["input.numpad_output"] = "numpad output keyboard key",
		["input.pod"] = "pod controller seat controller driver vehicle keys",
		["control.fading_door"] = "fading door fade existing owned prop apply attach access control security lock open close",
		["input.keypad"] = "pin keypad code passcode access control security lock",
		["input.microphone"] = "microphone mic record listen voice audio commands",
		["display.camera"] = "cctv camera video screen feed surveillance security live",
		["display.monitor"] = "cctv monitor cctv flatscreen flat screen flat panel tv television video feed surveillance security live display",
		["display.lamp"] = "lamp light indicator level gradient colour color",
		["display.indicator"] = "indicator light colour color",
		["display.text_screen"] = "screen text screen display gauge progress bar graph console screen lines pixels digital screen video monitor tv cctv monitor cctv flatscreen flat screen flat panel television",
		["display.digital_screen"] = "digital screen pixels display",
		["display.console_screen"] = "console screen lines display",
		["display.sound_emitter"] = "sound emitter speaker audio",
		["output.voice_speaker"] = "voice speaker playback play recording sound audio",
		["sensor.gps"] = "motion sensor gps position location gyroscope rotation pitch roll yaw speedometer speed velocity",
		["sensor.gyroscope"] = "gyroscope angle rotation",
		["sensor.speedometer"] = "speedometer speed velocity",
		["sensor.ranger"] = "range sensor ranger distance trace beam",
		["sensor.target_finder"] = "target finder nearest player prop",
		["physics.forcer"] = "force beam forcer push pull force",
		["physics.vector_thruster"] = "vector thruster thrust rocket",
		["physics.hoverball"] = "hoverball controller hover height",
		["physics.hydraulic"] = "hydraulic controller winch muscle length",
		["physics.servo"] = "servo hinge steering angle rotation",
		["physics.magnet"] = "magnet electromagnet pickup lifting crane",
		["physics.weight"] = "adjustable weight mass",
		["physics.latch"] = "weld latch nocollide",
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
		if ( part is CircuitMicrophone ) return !IsExcluded( "input.microphone" );
		if ( part is CircuitVoiceSpeaker ) return !IsExcluded( "output.voice_speaker" );
		if ( part is CircuitVoiceCommandGate ) return !IsExcluded( "gate.voice_command" );
		if ( part is CircuitForcer ) return !IsExcluded( "physics.forcer" );
		if ( part is CircuitWeldLatch ) return !IsExcluded( "physics.latch" );
		if ( part is CircuitVectorThruster ) return !IsExcluded( "physics.vector_thruster" );
		if ( part is CircuitHoverball ) return !IsExcluded( "physics.hoverball" );
		if ( part is CircuitHydraulicController ) return !IsExcluded( "physics.hydraulic" );
		if ( part is CircuitServo ) return !IsExcluded( "physics.servo" );
		if ( part is CircuitMagnet ) return !IsExcluded( "physics.magnet" );
		if ( part is CircuitWeight ) return !IsExcluded( "physics.weight" );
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
