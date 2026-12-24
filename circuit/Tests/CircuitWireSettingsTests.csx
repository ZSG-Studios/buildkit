using System.Text.Json.Nodes;

/// <summary>Exercise the host's sparse settings boundary with real registered parts and live wires.</summary>
public static class CircuitWireSettingsTests
{
	public static string Run()
	{
		var caller = Connection.Local;
		if ( !Networking.IsHost || caller is null || Connection.All.Count() != 1 )
			return "Wire settings require a disposable solo host.";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var constant = (CircuitConstant)rig.Spawn( "input.constant" );
			var number = rig.Spawn( "gate.add", Vector3.Right * 48 );
			var text = rig.Spawn( "gate.string_upper", Vector3.Right * 96 );
			foreach ( var part in new CircuitComponent[] { constant, number, text } )
				Ownable.Set( part.GameObject, caller );
			constant.Value = 12;
			constant.Message = "preserve";
			check.Equal( null, rig.Wire( constant, "Out", number, "A" ), "numeric connection established" );
			check.Equal( null, rig.Wire( constant, "Text", text, "A" ), "text connection established" );
			var numericWire = number.WireInto( "A" );
			var textWire = text.WireInto( "A" );
			check.True( numericWire is not null && textWire is not null, "both registered wire records exist" );
			if ( numericWire is null || textWire is null ) return check.Result();
			var root = constant.GameObject;
			var id = constant.Id;
			var pose = root.WorldTransform;
			var calls = 0;
			var hooks = new CircuitPlaceHooks { Apply = ( part, settings ) =>
			{
				calls++;
				var fields = JsonNode.Parse( settings ).AsObject();
				var target = (CircuitConstant)part;
				if ( fields["Value"] is not null ) target.Value = Json.FromNode<float>( fields["Value"] );
				if ( fields["Message"] is not null ) target.Message = Json.FromNode<string>( fields["Message"] );
			} };
			const string before = "{\"Value\":12,\"Message\":\"preserve\"}";
			var patch = CircuitWireToolSheet.Changes( before, "{\"Message\":\"preserve\",\"Value\":37}" );
			check.Equal( "{\"Value\":37}", patch, "Wire sheet sends only the changed field" );
			check.Equal( null, CircuitWireToolSheet.Changes( before, "{\"Message\":\"preserve\",\"Value\":12}" ),
				"property order alone produces no patch" );
			check.Equal( null, CircuitWireToolSheet.Changes( before, "[" ), "invalid draft produces no patch" );
			var request = new CircuitEditRequest { Caller = caller, Target = constant, Entry = constant.CatalogId,
				Settings = patch, Hooks = hooks };
			check.Equal( null, CircuitWireSettings.Apply( request ), "sparse numeric edit succeeds" );
			rig.Run( 2, 0.02f );
			check.True( calls == 1 && constant.Value == 37 && constant.Message == "preserve" &&
				number.Input( "A" )?.Number == 37 && text.Input( "A" )?.Text == "preserve",
				"updated value propagates and omitted text is retained" );

			request.Settings = "{\"Value\":52}";
			request.Entry = "gate.add";
			check.True( CircuitWireSettings.Apply( request ) is not null, "stale catalog identity is refused" );
			request.Entry = constant.CatalogId;
			request.Caller = null;
			check.True( CircuitWireSettings.Apply( request ) is not null, "missing caller is refused" );
			request.Caller = caller;
			request.Confirmed = true;
			check.True( CircuitWireSettings.Apply( request ) is not null, "structural confirmation flag is refused" );
			request.Confirmed = false;
			foreach ( var rejectedPatch in new[] { "{", "[]", "{\"Value\":52,\"Message\":{}}", "{\"Value\":52,\"CatalogId\":\"gate.add\"}" } )
			{
				request.Settings = rejectedPatch;
				check.True( CircuitWireSettings.Apply( request ) is not null, "invalid patch is refused " + rejectedPatch );
			}
			check.True( calls == 1 && constant.Value == 37 && constant.Message == "preserve",
				"rejected requests never call the setter, even when a valid field precedes an invalid one" );
			check.True( root.GetComponent<CircuitConstant>() == constant && constant.Id == id && root.WorldTransform.Equals( pose ) &&
				number.WireInto( "A" ) == numericWire && text.WireInto( "A" ) == textWire,
				"settings preserve the exact component, transform and both wire records" );
			CheckMagnet( check, rig, caller );
			CheckLegacyScreen( check, rig, caller );
			CheckSchema( check, rig );
			// The bound host hook itself: after a script rebuild a lambda's closure throws here.
			check.Equal( "circuit.wire.stale", CircuitWireTool.SettingsHost().Apply( null ), "the live settings hook survives a rebuild" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void CheckSchema( CircuitCheck check, CircuitTestRig rig )
	{
		var gps = rig.Spawn( "sensor.gps" );
		var speed = rig.Spawn( "sensor.speedometer" );
		var listen = rig.Spawn( "input.numpad" );
		var filter = rig.Spawn( "gate.player_filter" );
		var finder = rig.Spawn( "sensor.target_finder" );
		var lamp = rig.Spawn( "display.lamp" );
		var face = "{\"ReadoutMode\":" + Json.ToNode( CircuitMotionFace.Speed ).ToJsonString() + ",\"Relative\":true}";
		check.True( CircuitWireSettings.Accepts( gps, face ) && !CircuitWireSettings.Accepts( speed, face ) &&
			CircuitWireSettings.Accepts( speed, "{\"Relative\":true}" ), "only GPS has a selectable motion face" );
		check.True( !CircuitWireSettings.Accepts( gps, "{\"Relative\":true,\"ReadoutMode\":\"Position, Rotation\"}" ) &&
			!CircuitWireSettings.Accepts( gps, "{\"ReadoutMode\":99}" ), "reject composite and unknown motion modes" );
		var binding = new ClientInput { Source = InputSource.Creator, Key = "k" };
		var keys = "{\"Pad\":3,\"Key\":" + Json.ToNode( binding ).ToJsonString() + "}";
		check.True( CircuitWireSettings.Accepts( listen, keys ), "accept the native serialized creator key" );
		check.True( CircuitWireSettings.Accepts( listen, "{\"Key\":{\"Action\":\"Jump\",\"Source\":\"Driver\"}}" ) &&
			!CircuitWireSettings.Accepts( listen, "{\"Key\":{\"Source\":\"Driver, Creator\"}}" ) &&
			!CircuitWireSettings.Accepts( listen, "{\"Key\":{\"Key\":\"k\",\"Owner\":1}}" ),
			"allow driver actions and reject ambiguous source or unknown fields" );
		const string roster = "{\"Players\":\"+76561198000000001,-76561198000000002\"}";
		const string flag = "{\"Players\":true}";
		check.True( CircuitWireSettings.Accepts( filter, roster ) && !CircuitWireSettings.Accepts( finder, roster ) &&
			CircuitWireSettings.Accepts( finder, flag ) && !CircuitWireSettings.Accepts( filter, flag ) &&
			!CircuitWireSettings.Accepts( filter, "{\"Players\":\"+76561198000000001,-76561198000000001\"}" ),
			"Player Filter lists and Target Finder flags cannot be interchanged" );
		var colour = "{\"Colour\":" + Json.ToNode( Color.White ).ToJsonString() + ",\"CastLight\":false}";
		check.True( CircuitWireSettings.Accepts( lamp, colour ) &&
			!CircuitWireSettings.Accepts( lamp, "{\"CastLight\":true,\"WireLabel\":\"changed\"}" ) &&
			!CircuitWireSettings.Accepts( lamp, "{\"WireUUID\":\"changed\"}" ) &&
			!CircuitWireSettings.Accepts( lamp, "{\"Radius\":1e100}" ), "allow lamp tint, reject identity and nonfinite values" );
	}

	static void CheckLegacyScreen( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		const string entry = "display.text_screen";
		var screen = (CircuitScreen)rig.Spawn( entry, Vector3.Right * 192 );
		var root = screen.GameObject;
		Ownable.Set( root, caller );
		var look = CircuitLooks.Find( entry );
		if ( look is null ) { check.True( false, "legacy Screen housing available" ); return; }
		var normal = CircuitLooks.Place( new Transform( Vector3.Zero, Rotation.Identity ), look );
		root.WorldScale = normal.Scale * 3f;
		var before = root.WorldTransform;
		check.Near( 3f, CircuitTvSize.Read( screen ), 0.001f, "fixture is a legacy 3× Screen" );
		var hooks = new CircuitPlaceHooks { Apply = ( part, patch ) =>
			((CircuitScreen)part).TextSize = Json.FromNode<float>( JsonNode.Parse( patch )["TextSize"] ) };
		var request = new CircuitEditRequest { Caller = caller, Target = screen, Entry = entry,
			Settings = "{\"TextSize\":21}", Scale = CircuitTvSize.Read( screen ), Hooks = hooks };
		check.Equal( null, CircuitWireSettings.Apply( request ), "settings edit accepts an existing 3× Screen" );
		check.True( screen.TextSize == 21 && root.GetComponent<CircuitScreen>() == screen && root.WorldTransform.Equals( before ),
			"settings edit preserves the legacy Screen instance and exact transform" );
	}

	static void CheckMagnet( CircuitCheck check, CircuitTestRig rig, Connection caller )
	{
		var magnet = (CircuitMagnet)rig.Spawn( "physics.magnet", Vector3.Right * 144 );
		Ownable.Set( magnet.GameObject, caller );
		var calls = 0;
		var request = new CircuitEditRequest { Caller = caller, Target = magnet, Entry = magnet.CatalogId,
			Hooks = new CircuitPlaceHooks { Apply = ( part, patch ) =>
			{
				calls++;
				var target = (CircuitMagnet)part;
				var fields = JsonNode.Parse( patch ).AsObject();
				if ( fields["Strength"] is not null ) target.Strength = Json.FromNode<float>( fields["Strength"] );
				if ( fields["Multiple"] is not null ) target.Multiple = Json.FromNode<bool>( fields["Multiple"] );
			} } };
		request.Settings = "{\"Strength\":2500,\"Multiple\":true}";
		check.True( CircuitWireSettings.Apply( request ) is not null && calls == 0 &&
			!magnet.Multiple && magnet.Strength == 2000, "structural Magnet mode refuses the entire patch" );
		request.Settings = "{\"Strength\":2500}";
		check.Equal( null, CircuitWireSettings.Apply( request ), "nonstructural Magnet setting is accepted" );
		check.True( calls == 1 && !magnet.Multiple && magnet.Strength == 2500 && magnet.Range == 96 && magnet.Limit == 4,
			"the advanced Magnet fields omitted from the patch remain unchanged" );
	}
}
