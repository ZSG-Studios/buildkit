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

	static readonly List<CircuitCatalogEntry> entries = new()
	{
		new( "gate.add", "#circuit.gate.add", Arithmetic, "add", ( GameObject go ) => go.AddComponent<CircuitAddGate>() ),
		new( "gate.subtract", "#circuit.gate.subtract", Arithmetic, "remove", ( GameObject go ) => go.AddComponent<CircuitSubtractGate>() ),
		new( "gate.multiply", "#circuit.gate.multiply", Arithmetic, "close", ( GameObject go ) => go.AddComponent<CircuitMultiplyGate>() ),
		new( "gate.divide", "#circuit.gate.divide", Arithmetic, "percent", ( GameObject go ) => go.AddComponent<CircuitDivideGate>() ),
		new( "gate.modulo", "#circuit.gate.modulo", Arithmetic, "percent", ( GameObject go ) => go.AddComponent<CircuitModuloGate>() ),
		new( "gate.power", "#circuit.gate.power", Arithmetic, "superscript", ( GameObject go ) => go.AddComponent<CircuitPowerGate>() ),
		new( "gate.min", "#circuit.gate.min", Arithmetic, "south", ( GameObject go ) => go.AddComponent<CircuitMinGate>() ),
		new( "gate.max", "#circuit.gate.max", Arithmetic, "north", ( GameObject go ) => go.AddComponent<CircuitMaxGate>() ),
		new( "gate.negate", "#circuit.gate.negate", Arithmetic, "exposure_neg_1", ( GameObject go ) => go.AddComponent<CircuitNegateGate>() ),
		new( "gate.abs", "#circuit.gate.abs", Arithmetic, "unfold_less", ( GameObject go ) => go.AddComponent<CircuitAbsGate>() ),
		new( "gate.floor", "#circuit.gate.floor", Arithmetic, "vertical_align_bottom", ( GameObject go ) => go.AddComponent<CircuitFloorGate>() ),
		new( "gate.ceil", "#circuit.gate.ceil", Arithmetic, "vertical_align_top", ( GameObject go ) => go.AddComponent<CircuitCeilGate>() ),
		new( "gate.round", "#circuit.gate.round", Arithmetic, "vertical_align_center", ( GameObject go ) => go.AddComponent<CircuitRoundGate>() ),
		new( "gate.sqrt", "#circuit.gate.sqrt", Arithmetic, "functions", ( GameObject go ) => go.AddComponent<CircuitSqrtGate>() ),
		new( "gate.clamp", "#circuit.gate.clamp", Arithmetic, "compress", ( GameObject go ) => go.AddComponent<CircuitClampGate>() ),
		new( "gate.equal", "#circuit.gate.equal", Comparison, "drag_handle", ( GameObject go ) => go.AddComponent<CircuitEqualGate>() ),
		new( "gate.not_equal", "#circuit.gate.not_equal", Comparison, "code_off", ( GameObject go ) => go.AddComponent<CircuitNotEqualGate>() ),
		new( "gate.less", "#circuit.gate.less", Comparison, "chevron_left", ( GameObject go ) => go.AddComponent<CircuitLessGate>() ),
		new( "gate.less_equal", "#circuit.gate.less_equal", Comparison, "chevron_left", ( GameObject go ) => go.AddComponent<CircuitLessEqualGate>() ),
		new( "gate.greater", "#circuit.gate.greater", Comparison, "chevron_right", ( GameObject go ) => go.AddComponent<CircuitGreaterGate>() ),
		new( "gate.greater_equal", "#circuit.gate.greater_equal", Comparison, "chevron_right", ( GameObject go ) => go.AddComponent<CircuitGreaterEqualGate>() ),
		new( "gate.and", "#circuit.gate.and", Logic, "join_inner", ( GameObject go ) => go.AddComponent<CircuitAndGate>() ),
		new( "gate.or", "#circuit.gate.or", Logic, "join_full", ( GameObject go ) => go.AddComponent<CircuitOrGate>() ),
		new( "gate.xor", "#circuit.gate.xor", Logic, "join_left", ( GameObject go ) => go.AddComponent<CircuitXorGate>() ),
		new( "gate.not", "#circuit.gate.not", Logic, "block", ( GameObject go ) => go.AddComponent<CircuitNotGate>() ),
		new( "gate.nand", "#circuit.gate.nand", Logic, "join_inner", ( GameObject go ) => go.AddComponent<CircuitNandGate>() ),
		new( "gate.nor", "#circuit.gate.nor", Logic, "join_full", ( GameObject go ) => go.AddComponent<CircuitNorGate>() ),
		new( "gate.xnor", "#circuit.gate.xnor", Logic, "join_left", ( GameObject go ) => go.AddComponent<CircuitXnorGate>() ),
		new( "gate.latch", "#circuit.gate.latch", Memory, "save", ( GameObject go ) => go.AddComponent<CircuitLatchGate>() ),
		new( "gate.toggle", "#circuit.gate.toggle", Memory, "toggle_on", ( GameObject go ) => go.AddComponent<CircuitToggleGate>() ),
		new( "gate.counter", "#circuit.gate.counter", Memory, "pin", ( GameObject go ) => go.AddComponent<CircuitCounterGate>() ),
		new( "gate.timer", "#circuit.gate.timer", Timing, "timer", ( GameObject go ) => go.AddComponent<CircuitTimerGate>() ),
		new( "gate.pulse", "#circuit.gate.pulse", Timing, "monitor_heart", ( GameObject go ) => go.AddComponent<CircuitPulseGate>() ),
		new( "gate.delay", "#circuit.gate.delay", Timing, "hourglass_bottom", ( GameObject go ) => go.AddComponent<CircuitDelayGate>() ),
		new( "gate.if", "#circuit.gate.if", Selection, "call_split", ( GameObject go ) => go.AddComponent<CircuitIfGate>() ),
		new( "gate.select", "#circuit.gate.select", Selection, "alt_route", ( GameObject go ) => go.AddComponent<CircuitSelectGate>() ),
		new( "gate.sin", "#circuit.gate.sin", Trig, "show_chart", ( GameObject go ) => go.AddComponent<CircuitSinGate>() ),
		new( "gate.cos", "#circuit.gate.cos", Trig, "show_chart", ( GameObject go ) => go.AddComponent<CircuitCosGate>() ),
		new( "gate.tan", "#circuit.gate.tan", Trig, "show_chart", ( GameObject go ) => go.AddComponent<CircuitTanGate>() ),
		new( "gate.asin", "#circuit.gate.asin", Trig, "show_chart", ( GameObject go ) => go.AddComponent<CircuitAsinGate>() ),
		new( "gate.acos", "#circuit.gate.acos", Trig, "show_chart", ( GameObject go ) => go.AddComponent<CircuitAcosGate>() ),
		new( "gate.atan", "#circuit.gate.atan", Trig, "show_chart", ( GameObject go ) => go.AddComponent<CircuitAtanGate>() ),
		new( "gate.atan2", "#circuit.gate.atan2", Trig, "explore", ( GameObject go ) => go.AddComponent<CircuitAtan2Gate>() ),
		new( "gate.vector_compose", "#circuit.gate.vector_compose", Vectors, "open_with", ( GameObject go ) => go.AddComponent<CircuitVectorComposeGate>() ),
		new( "gate.vector_split", "#circuit.gate.vector_split", Vectors, "call_split", ( GameObject go ) => go.AddComponent<CircuitVectorSplitGate>() ),
		new( "gate.vector_add", "#circuit.gate.vector_add", Vectors, "add_circle", ( GameObject go ) => go.AddComponent<CircuitVectorAddGate>() ),
		new( "gate.vector_subtract", "#circuit.gate.vector_subtract", Vectors, "remove_circle", ( GameObject go ) => go.AddComponent<CircuitVectorSubtractGate>() ),
		new( "gate.vector_scale", "#circuit.gate.vector_scale", Vectors, "zoom_out_map", ( GameObject go ) => go.AddComponent<CircuitVectorScaleGate>() ),
		new( "gate.vector_length", "#circuit.gate.vector_length", Vectors, "straighten", ( GameObject go ) => go.AddComponent<CircuitVectorLengthGate>() ),
		new( "gate.vector_normalize", "#circuit.gate.vector_normalize", Vectors, "north_east", ( GameObject go ) => go.AddComponent<CircuitVectorNormalizeGate>() ),
		new( "gate.vector_dot", "#circuit.gate.vector_dot", Vectors, "fiber_manual_record", ( GameObject go ) => go.AddComponent<CircuitVectorDotGate>() ),
		new( "gate.vector_cross", "#circuit.gate.vector_cross", Vectors, "close", ( GameObject go ) => go.AddComponent<CircuitVectorCrossGate>() ),
		new( "gate.vector_distance", "#circuit.gate.vector_distance", Vectors, "straighten", ( GameObject go ) => go.AddComponent<CircuitVectorDistanceGate>() ),
		new( "gate.angle_compose", "#circuit.gate.angle_compose", Vectors, "3d_rotation", ( GameObject go ) => go.AddComponent<CircuitAngleComposeGate>() ),
		new( "gate.angle_split", "#circuit.gate.angle_split", Vectors, "3d_rotation", ( GameObject go ) => go.AddComponent<CircuitAngleSplitGate>() ),
		new( "gate.string_concat", "#circuit.gate.string_concat", Strings, "join_right", ( GameObject go ) => go.AddComponent<CircuitStringConcatGate>() ),
		new( "gate.string_length", "#circuit.gate.string_length", Strings, "format_size", ( GameObject go ) => go.AddComponent<CircuitStringLengthGate>() ),
		new( "gate.string_upper", "#circuit.gate.string_upper", Strings, "text_increase", ( GameObject go ) => go.AddComponent<CircuitStringUpperGate>() ),
		new( "gate.string_lower", "#circuit.gate.string_lower", Strings, "text_decrease", ( GameObject go ) => go.AddComponent<CircuitStringLowerGate>() ),
		new( "gate.string_substring", "#circuit.gate.string_substring", Strings, "content_cut", ( GameObject go ) => go.AddComponent<CircuitStringSubstringGate>() ),
		new( "gate.string_find", "#circuit.gate.string_find", Strings, "search", ( GameObject go ) => go.AddComponent<CircuitStringFindGate>() ),
		new( "gate.string_replace", "#circuit.gate.string_replace", Strings, "find_replace", ( GameObject go ) => go.AddComponent<CircuitStringReplaceGate>() ),
		new( "gate.string_equal", "#circuit.gate.string_equal", Strings, "drag_handle", ( GameObject go ) => go.AddComponent<CircuitStringEqualGate>() ),
		new( "gate.number_to_string", "#circuit.gate.number_to_string", Strings, "text_fields", ( GameObject go ) => go.AddComponent<CircuitNumberToStringGate>() ),
		new( "gate.string_to_number", "#circuit.gate.string_to_number", Strings, "pin", ( GameObject go ) => go.AddComponent<CircuitStringToNumberGate>() ),
		new( "input.button", "#circuit.component.button", Inputs, "smart_button", ( GameObject go ) => go.AddComponent<CircuitButton>() ),
		new( "input.constant", "#circuit.component.constant", Inputs, "pin", ( GameObject go ) => go.AddComponent<CircuitConstant>() ),
		new( "input.numpad", "#circuit.component.numpad", Inputs, "dialpad", ( GameObject go ) => go.AddComponent<CircuitNumpadInput>() ),
		new( "input.numpad_output", "#circuit.component.numpad_output", Inputs, "keyboard", ( GameObject go ) => go.AddComponent<CircuitNumpadOutput>() ),
		new( "input.pod", "#circuit.component.pod", Inputs, "sports_esports", ( GameObject go ) => go.AddComponent<CircuitPodController>() ),
		new( "input.camera", "#circuit.component.camera", Inputs, "videocam", ( GameObject go ) => go.AddComponent<CircuitCameraController>() ),
		new( "display.lamp", "#circuit.component.lamp", Displays, "lightbulb", ( GameObject go ) => CircuitLamp.Build( go ) ),
		new( "display.indicator", "#circuit.component.indicator", Displays, "emoji_objects", ( GameObject go ) => go.AddComponent<CircuitIndicator>() ),
		new( "display.text_screen", "#circuit.component.text_screen", Displays, "text_fields", ( GameObject go ) => go.AddComponent<CircuitTextScreen>() ),
		new( "display.digital_screen", "#circuit.component.digital_screen", Displays, "grid_on", ( GameObject go ) => go.AddComponent<CircuitDigitalScreen>() ),
		new( "display.console_screen", "#circuit.component.console_screen", Displays, "terminal", ( GameObject go ) => go.AddComponent<CircuitConsoleScreen>() ),
		new( "display.sound_emitter", "#circuit.component.sound_emitter", Displays, "volume_up", ( GameObject go ) => go.AddComponent<CircuitSoundEmitter>() ),
		new( "sensor.gps", "#circuit.component.gps", Sensors, "my_location", ( GameObject go ) => go.AddComponent<CircuitGps>() ),
		new( "sensor.gyroscope", "#circuit.component.gyroscope", Sensors, "explore", ( GameObject go ) => go.AddComponent<CircuitGyroscope>() ),
		new( "sensor.speedometer", "#circuit.component.speedometer", Sensors, "speed", ( GameObject go ) => go.AddComponent<CircuitSpeedometer>() ),
		new( "sensor.ranger", "#circuit.component.ranger", Sensors, "straighten", ( GameObject go ) => go.AddComponent<CircuitRanger>() ),
		new( "sensor.target_finder", "#circuit.component.target_finder", Sensors, "gps_fixed", ( GameObject go ) => go.AddComponent<CircuitTargetFinder>() ),
		new( "physics.forcer", "#circuit.component.forcer", Physics, "keyboard_double_arrow_right", ( GameObject go ) => go.AddComponent<CircuitForcer>() ),
		new( "physics.vector_thruster", "#circuit.component.vector_thruster", Physics, "rocket_launch", ( GameObject go ) => go.AddComponent<CircuitVectorThruster>() ),
		new( "physics.hoverball", "#circuit.component.hoverball", Physics, "flight", ( GameObject go ) => go.AddComponent<CircuitHoverball>() ),
		new( "physics.hydraulic", "#circuit.component.hydraulic", Physics, "unfold_more", ( GameObject go ) => go.AddComponent<CircuitHydraulicController>() ),
		new( "physics.weight", "#circuit.component.weight", Physics, "fitness_center", ( GameObject go ) => go.AddComponent<CircuitWeight>() ),
		new( "physics.latch", "#circuit.component.latch", Physics, "link", ( GameObject go ) => go.AddComponent<CircuitWeldLatch>() ),
		new( "comms.radio", "#circuit.component.radio", Comms, "settings_input_antenna", ( GameObject go ) => go.AddComponent<CircuitWirelessRadio>() ),
		new( "comms.plug", "#circuit.component.plug", Comms, "power", ( GameObject go ) => go.AddComponent<CircuitDataPlug>() ),
		new( "comms.socket", "#circuit.component.socket", Comms, "electrical_services", ( GameObject go ) => go.AddComponent<CircuitDataSocket>() ),
		new( "chip", "#circuit.chip.title", Chips, "developer_board", ( GameObject go ) => CircuitChipComponent.Create( go ) ),
	};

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
		[Inputs] = "input inputs controls",
		[Displays] = "display displays output",
		[Sensors] = "sensors sensor",
		[Physics] = "physics",
		[Comms] = "comms communication wireless",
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
		["input.numpad"] = "numpad input keyboard key",
		["input.numpad_output"] = "numpad output keyboard key",
		["input.pod"] = "pod controller seat driver vehicle keys",
		["input.camera"] = "camera controller view",
		["display.lamp"] = "lamp light",
		["display.indicator"] = "indicator light colour color",
		["display.text_screen"] = "text screen display",
		["display.digital_screen"] = "digital screen pixels display",
		["display.console_screen"] = "console screen lines display",
		["display.sound_emitter"] = "sound emitter speaker audio",
		["sensor.gps"] = "gps position location",
		["sensor.gyroscope"] = "gyroscope angle rotation",
		["sensor.speedometer"] = "speedometer speed velocity",
		["sensor.ranger"] = "ranger distance trace beam",
		["sensor.target_finder"] = "target finder nearest player prop",
		["physics.forcer"] = "forcer push force",
		["physics.vector_thruster"] = "vector thruster thrust rocket",
		["physics.hoverball"] = "hoverball controller hover height",
		["physics.hydraulic"] = "hydraulic controller winch muscle length",
		["physics.weight"] = "weight mass",
		["physics.latch"] = "weld latch nocollide",
		["comms.radio"] = "wireless radio channel",
		["comms.plug"] = "data plug",
		["comms.socket"] = "data socket",
		["chip"] = "expression chip program code e2",
	};

	/// <summary>
	/// The search words (English name and synonyms) of an entry id or category phrase, or "".
	/// </summary>
	public static string Words( string key ) => key is not null && words.TryGetValue( key, out var found ) ? found : "";
	/// <summary>
	/// Every entry, in menu order.
	/// </summary>
	public static IReadOnlyList<CircuitCatalogEntry> All() => entries;

	/// <summary>
	/// The gates only, in menu order.
	/// </summary>
	public static IEnumerable<CircuitCatalogEntry> Gates() => entries.Where( x => x.IsGate );

	/// <summary>
	/// The entry with this id, or null.
	/// </summary>
	public static CircuitCatalogEntry Find( string id )
	{
		if ( string.IsNullOrEmpty( id ) ) return null;

		foreach ( var entry in entries )
		{
			if ( string.Equals( entry.Id, id, StringComparison.Ordinal ) ) return entry;
		}

		return null;
	}
}
