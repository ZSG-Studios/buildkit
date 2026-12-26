using System.Text.Json;
using System.Text.Json.Nodes;

// A named method on a stateless instance survives a script rebuild; a lambda's closure does not.
var wireSettings = new CircuitWireSettingsCallbacks();
CircuitWireTool.SettingsHost().Host = wireSettings;

public sealed class CircuitWireSettingsCallbacks : CircuitWireSettingsApi
{
	public override string Apply( CircuitEditRequest request ) => CircuitWireSettings.Apply( request );
}

/// <summary>Only same-device settings from the live Wire sheet. Never confirm a structural edit.</summary>
public static class CircuitWireSettings
{
	const string Stale = "circuit.wire.stale";

	public static string Apply( CircuitEditRequest request )
	{
		var part = request?.Target;
		// A door's fitting has no catalogue entry; its tag colour is the one thing the sheet changes.
		if ( Networking.IsHost && part is CircuitDoorDevice && part.IsValid() && part.Active && request.Caller is not null &&
			Connection.Find( request.Caller.Id ) == request.Caller && part.Owner == request.Caller && request.Entry == part.CatalogId )
			return TagDoor( part, request.Settings ) ? "circuit.wire.updated" : Stale;
		if ( !Networking.IsHost || !part.IsValid() || !part.Active || part.GameObject.IsDestroyed ||
			request.Caller is null || Connection.Find( request.Caller.Id ) != request.Caller || part.Owner != request.Caller ||
			request.Hooks?.Apply is null || request.Confirmed || request.Entry != part.CatalogId ||
			CircuitCatalog.Find( request.Entry ) is null ||
			!Accepts( part, request.Settings ) ) return Stale;
		request.Scale = CircuitTvSize.Read( part );
		return CircuitEdit.Apply( request );
	}

	public static bool TagDoor( CircuitComponent door, string settings )
	{
		if ( door is not CircuitDoorDevice || string.IsNullOrEmpty( settings ) || settings.Length > 8192 ) return false;
		try
		{
			if ( JsonNode.Parse( settings ) is not JsonObject patch || patch.Count != 1 ||
				patch["TagColor"] is not { } node || !Tint( node ) ) return false;
			door.TagColor = Json.FromNode<Color>( node );
			return true;
		}
		catch { return false; }
	}

	// Schema only. Keep authority and edit charges in Apply.
	public static bool Accepts( CircuitComponent part, string settings )
	{
		if ( !part.IsValid() || string.IsNullOrEmpty( settings ) || settings.Length > 8192 ) return false;
		// Stock ApplyConfiguration applies properties one by one. Check the entire patch first.
		try
		{
			if ( JsonNode.Parse( settings ) is not JsonObject patch || patch.Count == 0 || patch.Count > 16 ) return false;
			var extension = CircuitExtensions.Find( part.CatalogId ) is not null;
			foreach ( var field in patch )
				if ( field.Value is null || !(field.Key == "TagColor" ? Tint( field.Value ) : extension ? CircuitExtensions.AcceptsLive( part, field.Value ) : Valid( part, field.Key, field.Value )) ) return false;
			return true;
		}
		catch { return false; }
	}

	static bool Number( JsonNode node ) => node.GetValueKind() == JsonValueKind.Number && float.IsFinite( Json.FromNode<float>( node ) );
	static bool Integer( JsonNode node ) => node is JsonValue value && value.TryGetValue<int>( out var number );
	static bool Boolean( JsonNode node ) => node.GetValueKind() == JsonValueKind.True || node.GetValueKind() == JsonValueKind.False;

	static bool Tint( JsonNode node ) => node.GetValueKind() == JsonValueKind.String &&
		Color.TryParse( Json.FromNode<string>( node ), out var colour ) && float.IsFinite( colour.r ) &&
		float.IsFinite( colour.g ) && float.IsFinite( colour.b ) && float.IsFinite( colour.a );

	// Reject composite enum strings even when their combined numeric value looks valid.
	static bool Choice( JsonNode node, string name, int index )
	{
		if ( node.GetValueKind() == JsonValueKind.String )
			return string.Equals( Json.FromNode<string>( node ), name, StringComparison.OrdinalIgnoreCase );
		return node is JsonValue value && value.TryGetValue<int>( out var number ) && number == index;
	}

	static bool Face( JsonNode node )
	{
		var face = Json.FromNode<CircuitMotionFace>( node );
		if ( face == CircuitMotionFace.Position ) return Choice( node, "Position", 0 );
		if ( face == CircuitMotionFace.Rotation ) return Choice( node, "Rotation", 1 );
		return face == CircuitMotionFace.Speed && Choice( node, "Speed", 2 );
	}

	static bool Binding( JsonNode node )
	{
		if ( node is not JsonObject fields || fields.Count == 0 ) return false;
		foreach ( var pair in fields )
		{
			if ( pair.Key == "Source" && pair.Value is not null )
			{
				if ( !Choice( pair.Value, "Creator", (int)InputSource.Creator ) &&
					!Choice( pair.Value, "Driver", (int)InputSource.Driver ) ) return false;
				continue;
			}
			if ( pair.Key != "Key" && pair.Key != "Action" ) return false;
			if ( pair.Value is not null && pair.Value.GetValueKind() != JsonValueKind.String ) return false;
		}
		var key = Json.FromNode<ClientInput>( node );
		return key.Source == InputSource.Creator || key.Source == InputSource.Driver;
	}

	// Match both the key and the concrete recipient. Magnet.Multiple changes wiring.
	static bool Valid( CircuitComponent part, string key, JsonNode node )
	{
		var kind = node.GetValueKind();
		switch ( key )
		{
			case "Players":
				if ( part is CircuitTargetFinder ) return Boolean( node );
				return part is CircuitPlayerFilterGate && kind == JsonValueKind.String &&
					CircuitPlayerFilterGate.ParsePlayers( Json.FromNode<string>( node ), new HashSet<long>(), new HashSet<long>() );
			case "Toggle": return (part is CircuitButton || part is CircuitNumpadInput) && Boolean( node );
			case "OnValue": return (part is CircuitButton || part is CircuitIndicator || part is CircuitLamp || part is CircuitNumpadInput) && Number( node );
			case "OffValue": return (part is CircuitButton || part is CircuitIndicator || part is CircuitLamp) && Number( node );
			case "Lines": return part is CircuitConsoleScreen && Integer( node );
			case "Value": return part is CircuitConstant && Number( node );
			case "AValue": case "BValue": case "MinValue": case "MaxValue": case "ScaleValue": case "XValue": case "YValue": case "ZValue":
			case "PitchValue": case "YawValue": case "RollValue": case "SearchValue": case "FindValue": case "WithValue": case "StartValue": case "LengthValue":
			case "ValueValue": case "VectorValue": case "TextValue":
				if ( (part is CircuitSelectGate && (key == "AValue" || key == "BValue")) || CircuitTypedInput.Owns( part, key ) ) return kind == JsonValueKind.String;
				break;
			case "Secret": return part is CircuitConstant && Boolean( node );
			case "Message": return (part is CircuitConstant || part is CircuitNotifier) && kind == JsonValueKind.String;
			case "Others": return part is CircuitNotifier && Boolean( node );
			case "Rule": return part is CircuitPlayerFilterGate && (Choice( node, "Lists", 0 ) || Choice( node, "Me", 1 ) ||
				Choice( node, "ListedPlayers", 2 ) || Choice( node, "EveryoneExceptListed", 3 ));
			case "Npcs": return part is CircuitTargetFinder && Boolean( node );
			case "Pick": return part is CircuitTargetFinder && (Choice( node, "Nearest", 0 ) || Choice( node, "Farthest", 1 ) || Choice( node, "LowestHealth", 2 ));
			case "Range": return (part is CircuitZone || part is CircuitDataSocket || part is CircuitMagnet || part is CircuitRanger || part is CircuitTargetFinder || part is CircuitWeldLatch) && Number( node );
			case "Weld": return part is CircuitDataSocket && Boolean( node );
			case "Resolution": return part is CircuitDigitalScreen && Integer( node );
			case "Width": return part is CircuitDigitalScreen && Number( node );
			case "Relative": return (part is CircuitFeedCamera || part is CircuitGps || part is CircuitSpeedometer || part is CircuitVectorThruster) && Boolean( node );
			case "Fov": return part is CircuitFeedCamera && Number( node );
			case "Length": return part is CircuitForcer && Number( node );
			case "ReadoutMode": return part is CircuitGps && Face( node );
			case "Strength": return (part is CircuitForcer || part is CircuitHoverball || part is CircuitMagnet) && Number( node );
			case "OffColor": return (part is CircuitIndicator || part is CircuitLamp) && Tint( node );
			case "OnColor": return (part is CircuitIndicator || part is CircuitLamp) && Tint( node );
			case "CastLight": return part is CircuitLamp && Boolean( node );
			case "Colour": return (part is CircuitLamp || part is CircuitScreen || part is CircuitPropControl) && Tint( node );
			case "Radius": return part is CircuitLamp && Number( node );
			case "Brightness": return part is CircuitLamp && Number( node );
			case "Limit": return part is CircuitMagnet && Integer( node );
			case "Minimum": case "Maximum": return (part is CircuitMeterScreen || part is CircuitCounterGate) && Number( node );
			case "Units": return part is CircuitMeterScreen && kind == JsonValueKind.String;
			case "Key": return part is CircuitNumpadInput && Binding( node );
			case "Pad": return (part is CircuitNumpadInput || part is CircuitNumpadOutput) && Integer( node );
			case "TextSize": return part is CircuitScreen && Number( node );
			case "Speed": return (part is CircuitServo || part is CircuitHoverball || part is CircuitHydraulicController || part is CircuitSmoothGate) && Number( node );
			case "ThrowSpeed": return part is CircuitMagnet && Number( node );
			case "Visible": case "Solid": return part is CircuitPropControl && Boolean( node );
			case "ThenValue": case "ElseValue": return part is CircuitIfGate && kind == JsonValueKind.String;
			case "CValue": case "DValue": return part is CircuitSelectGate && kind == JsonValueKind.String;
			case "ToggleOn": return (part is CircuitVectorThruster || part is CircuitForcer || part is CircuitHoverball ||
				part is CircuitHydraulicController || part is CircuitServo || part is CircuitMagnet || part is CircuitWeight ||
				part is CircuitWeldLatch || part is CircuitWheel || part is CircuitPropControl || part is CircuitLamp ||
				part is CircuitSoundEmitter) && Boolean( node );
			case "Torque": return (part is CircuitServo || part is CircuitWheel) && Number( node );
			case "TopSpeed": case "BrakeTorque": case "MaxSteer": case "Grip": case "Suspension": case "Stiffness": return part is CircuitWheel && Number( node );
			case "Reversed": return part is CircuitWheel && Boolean( node );
			case "Loop": return (part is CircuitSoundEmitter || part is CircuitSequencerGate) && Boolean( node );
			case "Sound": return part is CircuitSoundEmitter && kind == JsonValueKind.String && CircuitSoundEmitter.Allowed( Json.FromNode<string>( node ) );
			case "Volume": return part is CircuitSoundEmitter && Number( node );
			case "Pitch": return part is CircuitSoundEmitter && Number( node );
			case "ThroughWalls": return part is CircuitTargetFinder && Boolean( node );
			case "TraceOnly": return part is CircuitTargetFinder && Boolean( node );
			case "Props": return part is CircuitTargetFinder && Boolean( node );
			case "BaseMass": return part is CircuitWeight && Number( node );
			case "Channel": return part is CircuitWirelessRadio && Integer( node );
			case "Shared": return part is CircuitWirelessRadio && Boolean( node );
			case "Thrust": return part is CircuitVectorThruster && Number( node );
			case "AtMount": return part is CircuitVectorThruster && Boolean( node );
			case "Step": return part is CircuitCounterGate && Number( node );
			case "Seconds": return (part is CircuitDelayGate || part is CircuitSequencerGate || part is CircuitOnChangeGate) && Number( node );
			case "Decimals": return part is CircuitNumberToStringGate && Integer( node );
			case "Interval": return part is CircuitPulseGate && Number( node );
			case "Target": return part is CircuitTimerGate && Number( node );
			case "Index": return part is CircuitListGate && Integer( node );
			case "Min": case "Max": return part is CircuitRandomGate && Number( node );
			case "Whole": return part is CircuitRandomGate && Boolean( node );
			case "InMin": case "InMax": case "OutMin": case "OutMax": return part is CircuitRemapGate && Number( node );
			case "Clamp": return part is CircuitRemapGate && Boolean( node );
			case "Flat": return part is CircuitLookAtGate && Boolean( node );
			case "Steps": return part is CircuitSequencerGate && Integer( node );
		}
		return false;
	}
}
