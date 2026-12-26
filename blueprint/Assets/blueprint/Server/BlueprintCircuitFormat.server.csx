using System.Text.Json.Nodes;

/// <summary>Serialized schema only. Blueprint does not link to Circuit or create components to inspect them.</summary>
public static class BlueprintCircuitFormat
{
	public const int Version = 2;
	public const string Refusal = "blueprint.refuse.circuit_format";

	/// <summary>Exclude these catalog IDs from copy and paste for this script session.</summary>
	public static void ExcludeParts( string[] ids )
	{
		if ( ids is null ) return;
		foreach ( var id in ids )
			if ( !string.IsNullOrEmpty( id ) ) BlueprintGameItems.Exclude( new[] { id } );
	}

	// Each id must name its actual serialized class, including modes that share one class.
	// Keep this wire-format contract in step with CircuitCatalog and CircuitCatalogFactory.
	static readonly Dictionary<string, string> types = new()
	{
		["gate.add"] = "CircuitAddGate",
		["gate.subtract"] = "CircuitSubtractGate",
		["gate.multiply"] = "CircuitMultiplyGate",
		["gate.divide"] = "CircuitDivideGate",
		["gate.modulo"] = "CircuitModuloGate",
		["gate.power"] = "CircuitPowerGate",
		["gate.min"] = "CircuitMinGate",
		["gate.max"] = "CircuitMaxGate",
		["gate.negate"] = "CircuitNegateGate",
		["gate.abs"] = "CircuitAbsGate",
		["gate.floor"] = "CircuitFloorGate",
		["gate.ceil"] = "CircuitCeilGate",
		["gate.round"] = "CircuitRoundGate",
		["gate.sqrt"] = "CircuitSqrtGate",
		["gate.clamp"] = "CircuitClampGate",
		["gate.equal"] = "CircuitEqualGate",
		["gate.not_equal"] = "CircuitNotEqualGate",
		["gate.less"] = "CircuitLessGate",
		["gate.less_equal"] = "CircuitLessEqualGate",
		["gate.greater"] = "CircuitGreaterGate",
		["gate.greater_equal"] = "CircuitGreaterEqualGate",
		["gate.and"] = "CircuitAndGate",
		["gate.or"] = "CircuitOrGate",
		["gate.xor"] = "CircuitXorGate",
		["gate.not"] = "CircuitNotGate",
		["gate.nand"] = "CircuitNandGate",
		["gate.nor"] = "CircuitNorGate",
		["gate.xnor"] = "CircuitXnorGate",
		["gate.latch"] = "CircuitLatchGate",
		["gate.toggle"] = "CircuitToggleGate",
		["gate.counter"] = "CircuitCounterGate",
		["gate.timer"] = "CircuitTimerGate",
		["gate.pulse"] = "CircuitPulseGate",
		["gate.delay"] = "CircuitDelayGate",
		["gate.if"] = "CircuitIfGate",
		["gate.select"] = "CircuitSelectGate",
		["gate.sin"] = "CircuitSinGate",
		["gate.cos"] = "CircuitCosGate",
		["gate.tan"] = "CircuitTanGate",
		["gate.asin"] = "CircuitAsinGate",
		["gate.acos"] = "CircuitAcosGate",
		["gate.atan"] = "CircuitAtanGate",
		["gate.atan2"] = "CircuitAtan2Gate",
		["gate.vector_compose"] = "CircuitVectorComposeGate",
		["gate.vector_split"] = "CircuitVectorSplitGate",
		["gate.vector_add"] = "CircuitVectorAddGate",
		["gate.vector_subtract"] = "CircuitVectorSubtractGate",
		["gate.vector_scale"] = "CircuitVectorScaleGate",
		["gate.vector_length"] = "CircuitVectorLengthGate",
		["gate.vector_normalize"] = "CircuitVectorNormalizeGate",
		["gate.vector_dot"] = "CircuitVectorDotGate",
		["gate.vector_cross"] = "CircuitVectorCrossGate",
		["gate.vector_distance"] = "CircuitVectorDistanceGate",
		["gate.angle_compose"] = "CircuitAngleComposeGate",
		["gate.angle_split"] = "CircuitAngleSplitGate",
		["gate.string_concat"] = "CircuitStringConcatGate",
		["gate.string_length"] = "CircuitStringLengthGate",
		["gate.string_upper"] = "CircuitStringUpperGate",
		["gate.string_lower"] = "CircuitStringLowerGate",
		["gate.string_substring"] = "CircuitStringSubstringGate",
		["gate.string_find"] = "CircuitStringFindGate",
		["gate.string_replace"] = "CircuitStringReplaceGate",
		["gate.string_equal"] = "CircuitStringEqualGate",
		["gate.number_to_string"] = "CircuitNumberToStringGate",
		["gate.string_to_number"] = "CircuitStringToNumberGate",
		["gate.player_filter"] = "CircuitPlayerFilterGate",
		["gate.voice_command"] = "CircuitVoiceCommandGate",
		["input.button"] = "CircuitButton",
		["input.constant"] = "CircuitConstant",
		["input.numpad"] = "CircuitNumpadInput",
		["input.numpad_output"] = "CircuitNumpadOutput",
		["input.pod"] = "CircuitPodController",
		["control.fading_door"] = "CircuitFadingDoor",
		["input.keypad"] = "CircuitKeypad",
		["input.microphone"] = "CircuitMicrophone",
		["display.camera"] = "CircuitFeedCamera",
		["display.monitor"] = "CircuitMonitor",
		["display.lamp"] = "CircuitLamp",
		["display.indicator"] = "CircuitIndicator",
		["display.text_screen"] = "CircuitTextScreen",
		["display.gauge"] = "CircuitMeterScreen",
		["display.progress"] = "CircuitMeterScreen",
		["display.graph"] = "CircuitMeterScreen",
		["display.digital_screen"] = "CircuitDigitalScreen",
		["display.console_screen"] = "CircuitConsoleScreen",
		["display.sound_emitter"] = "CircuitSoundEmitter",
		["output.voice_speaker"] = "CircuitVoiceSpeaker",
		["sensor.gps"] = "CircuitGps",
		["sensor.gyroscope"] = "CircuitGyroscope",
		["sensor.speedometer"] = "CircuitSpeedometer",
		["sensor.ranger"] = "CircuitRanger",
		["sensor.target_finder"] = "CircuitTargetFinder",
		["physics.forcer"] = "CircuitForcer",
		["physics.vector_thruster"] = "CircuitVectorThruster",
		["physics.hoverball"] = "CircuitHoverball",
		["physics.hydraulic"] = "CircuitHydraulicController",
		["physics.servo"] = "CircuitServo",
		["physics.magnet"] = "CircuitMagnet",
		["physics.weight"] = "CircuitWeight",
		["physics.latch"] = "CircuitWeldLatch",
		["physics.wheel"] = "CircuitWheel",
		["comms.radio"] = "CircuitWirelessRadio",
		["comms.plug"] = "CircuitDataPlug",
		["comms.socket"] = "CircuitDataSocket",
		["comms.notifier"] = "CircuitNotifier",
		["chip"] = "CircuitChipComponent",
		["gate.remap"] = "CircuitRemapGate",
		["gate.random"] = "CircuitRandomGate",
		["gate.on_change"] = "CircuitOnChangeGate",
		["gate.smooth"] = "CircuitSmoothGate",
		["gate.sequencer"] = "CircuitSequencerGate",
		["gate.list"] = "CircuitListGate",
		["gate.look_at"] = "CircuitLookAtGate",
		["sensor.zone"] = "CircuitZone",
		["sensor.player_info"] = "CircuitPlayerInfo",
		["sensor.object_info"] = "CircuitObjectInfo",
		["physics.prop_control"] = "CircuitPropControl",
		["kestrel.turret"] = "KestrelCircuit",
		["sign.screen"] = "SignCircuit",
	};

	// Parts other addons register with Circuit keep their own class names.
	// CircuitCombine.Last, by number: Blueprint runs without Circuit.
	const int MaxCombine = 9;

	static readonly HashSet<string> classes = new( types.Values );

	/// <summary>Whether a serialized type is a Circuit part, Circuit's own or a registered one.</summary>
	public static bool IsPart( string type ) =>
		type is not null && (type.StartsWith( "Circuit", StringComparison.Ordinal ) || classes.Contains( type ));

	// Cache only whether rules exist. Never cache an authorization by mutable JSON identity.
	sealed class Restrictions
	{
		public int Revision;
		public bool Active;
	}

	static readonly Restrictions rules = new();

	public static bool Allowed( JsonArray roots )
	{
		if ( !BlueprintGameItems.Allows( "blueprint" ) ) return false;
		var revision = BlueprintGameItems.Revision();
		if ( rules.Revision != revision )
		{
			rules.Active = false;
			foreach ( var id in types.Keys )
			{
				if ( BlueprintGameItems.Allows( id ) ) continue;
				rules.Active = true;
				break;
			}
			rules.Revision = revision;
		}
		if ( !rules.Active || roots is null ) return true;
		foreach ( var node in roots )
			if ( node is JsonObject root && Check( root ) < 0 ) return false;
		return true;
	}

	// An unwired component may omit the list. Every saved entry must be a data wire,
	// never a legacy link object, even when the containing component has a new marker.
	static bool DataWires( JsonNode node )
	{
		if ( node is null ) return true;
		if ( node is not JsonArray wires || wires.Count > 64 ) return false;
		if ( wires.Count == 0 ) return true;

		// Each list belongs to one receiving component. Port IDs resolve case-insensitively.
		// Paths may contain only the styled subset, so a combined input may have one row.
		var modes = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
		var ends = new Dictionary<string, HashSet<string>>( StringComparer.OrdinalIgnoreCase );
		foreach ( var item in wires )
		{
			if ( item is not JsonObject wire || wire["Link"] is not null ||
				wire["Format"] is not JsonValue value || !value.TryGetValue<int>( out var format ) || format != 1 )
				return false;

			// Existing single wires omit Combine. An explicit null or non-integer is malformed.
			var mode = 0;
			if ( wire.ContainsKey( "Combine" ) && (wire["Combine"] is not JsonValue saved ||
				!saved.TryGetValue<int>( out mode ) || mode < 0 || mode > MaxCombine) ) return false;
			if ( wire["Input"] is not JsonValue pin || !pin.TryGetValue<string>( out var input ) || string.IsNullOrWhiteSpace( input ) ||
				wire["Output"] is not JsonValue port || !port.TryGetValue<string>( out var output ) || string.IsNullOrWhiteSpace( output ) ||
				wire["Source"] is not JsonObject source || source["_type"]?.ToString() != "component" ||
				BlueprintSanitizer.ReadGuid( source["component_id"] ) is not { } id ||
				BlueprintSanitizer.ReadGuid( source["go"] ) is null ) return false;

			if ( modes.TryGetValue( input, out var previous ) && (mode == 0 || previous != mode) ) return false;
			modes[input] = mode;
			if ( mode == 0 ) continue;
			if ( !ends.TryGetValue( input, out var sources ) )
			{
				sources = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
				ends[input] = sources;
			}
			if ( !sources.Add( id + ":" + output ) ) return false;
		}
		return true;
	}

	// -1 unsupported, 0 ordinary, 1 current Circuit. Examine component slots only,
	// never user text, chip source, or arbitrary nested settings that resemble a type.
	public static int Check( JsonObject root, HashSet<string> required = null )
	{
		var result = 0;
		var view = false;
		if ( root["Components"] is JsonArray components )
		{
			foreach ( var item in components )
			{
				if ( item is not JsonObject component ) continue;
				var type = component["__type"]?.ToString();
				if ( type == "CircuitCableView" )
				{
					if ( !DataWires( component["Paths"] ) || !DataWires( component["Wires"] ) ) return -1;
					required?.Add( type );
					view = true;
					continue;
				}
				if ( !IsPart( type ) )
				{
					if ( component["CircuitFormat"] is not null ) return -1;
					if ( type is not null && type.StartsWith( "Sandbox.Circuit", StringComparison.Ordinal ) ) return -1;
					if ( string.IsNullOrEmpty( type ) && component["CatalogId"] is JsonValue key && key.TryGetValue<string>( out var name ) &&
						name is not null && types.ContainsKey( name ) ) return -1;
					continue;
				}
				if ( component["CircuitFormat"] is not JsonValue marker ||
					!marker.TryGetValue<int>( out var version ) || version != Version ) return -1;
				var id = component["CatalogId"]?.ToString();
				if ( id is null || !BlueprintGameItems.Allows( id ) || !types.TryGetValue( id, out var expected ) || expected != type ) return -1;
				if ( !DataWires( component["Wires"] ) || !DataWires( component["Paths"] ) ) return -1;
				required?.Add( expected );
				result = 1;
			}
		}

		// A cable view is a companion on the receiving part, never a standalone device.
		if ( view && result == 0 ) return -1;
		if ( root["Children"] is JsonArray children )
		{
			foreach ( var item in children )
			{
				if ( item is not JsonObject child ) continue;
				var status = Check( child, required );
				if ( status < 0 ) return -1;
				if ( status > 0 ) result = 1;
			}
		}
		return result;
	}

	// Only edit the per-paste clone. The ordinary id rewrite handles included anchors.
	// Omitted anchors are bypassed even if their former scene no longer exists.
	public static void PreparePaths( JsonObject root, Dictionary<string, Guid> ids, Transform? origin, Transform placement )
	{
		if ( root["Components"] is JsonArray components )
		{
			foreach ( var item in components )
			{
				if ( item is not JsonObject component ) continue;
				if ( component["__type"]?.ToString() == "CircuitCableView" )
					PrepareWires( component["Paths"], ids, origin, placement );
				else if ( component["CircuitFormat"] is not null )
					PrepareWires( component["Wires"], ids, origin, placement );
			}
		}
		if ( root["Children"] is not JsonArray children ) return;
		foreach ( var child in children )
			if ( child is JsonObject obj ) PreparePaths( obj, ids, origin, placement );
	}

	static void PrepareWires( JsonNode node, Dictionary<string, Guid> ids, Transform? origin, Transform placement )
	{
		if ( node is not JsonArray wires ) return;
		foreach ( var item in wires )
		{
			if ( item is not JsonObject wire || wire["Route"] is not JsonObject route ||
				route["Points"] is not JsonArray points ) continue;
			for ( var i = points.Count - 1; i >= 0; i-- )
			{
				if ( points[i] is not JsonObject point ) continue;
				if ( point["Fixed"] is JsonValue flag && flag.TryGetValue<bool>( out var fixedPoint ) && fixedPoint )
				{
					if ( origin is { } from && point["Offset"] is { } offset )
					{
						var position = BlueprintShape.ReadVector( offset, Vector3.Zero );
						var moved = placement.PointToWorld( from.PointToLocal( position ) );
						if ( BlueprintPlacement.IsFinite( moved ) ) point["Offset"] = Json.ToNode( moved );
					}
					continue;
				}
				var id = point["Anchor"] is JsonObject anchor ? BlueprintSanitizer.ReadGuid( anchor["go"] ) : null;
				if ( id is null || !ids.ContainsKey( id ) ) points.RemoveAt( i );
			}
		}
	}
}
