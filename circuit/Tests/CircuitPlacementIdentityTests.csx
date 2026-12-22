using System.Text.Json.Nodes;
using Sandbox.UI;

/// <summary>Placement owns a fresh label. Saved identity and ordinary settings are separate.</summary>
public static class CircuitPlacementIdentityTests
{
	public static string Run()
	{
		var owner = Connection.Local;
		if ( !Networking.IsHost || owner is null || Connection.All.Count() != 1 )
			return "Placement identity requires a disposable solo host.";

		const string raw = "  #North\n\t<Relay>\u202e  ";
		const string clean = "North Relay";
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var pawn = Player.FindLocalPlayer();
			if ( !pawn.IsValid() || pawn.Network.Owner != owner ) return "Placement identity requires the local owned pawn.";
			var holder = rig.Keep( new GameObject( pawn.GameObject, true, "circuit_test_placement_identity_tool" ) );
			var tool = holder.AddComponent<CircuitSpawnTool>( false );
			var listener = rig.Object( "circuit_test_placement_identity_listener" ).AddComponent<CircuitTestListener>();
			var draft = new CircuitPlacer( false );
			draft.Choose( "input.constant" );
			CheckPanel( check, draft );
			draft.PlacementLabel = raw;
			check.Equal( clean, draft.PlacementLabel, "placement draft sanitizes text" );
			var first = Place( check, rig, tool, listener, "input.constant", raw, Vector3.Zero );
			var repeat = Place( check, rig, tool, listener, "input.constant", draft.PlacementLabel, Vector3.Right * 64 );
			if ( !first.IsValid() || !repeat.IsValid() ) return check.Result();
			check.True( first.WireLabel == clean && repeat.WireLabel == clean && draft.PlacementLabel == clean,
				"host cleans a raw label, and repeating the draft retains the label" );
			check.True( first.WireUUID == first.GameObject.Id.ToString( "D" ) &&
				repeat.WireUUID == repeat.GameObject.Id.ToString( "D" ) && first.WireUUID != repeat.WireUUID,
				"repeated labels still use distinct authoritative root UUIDs" );

			draft.ResetSettings();
			check.True( string.IsNullOrEmpty( draft.PlacementLabel ), "reset drops the placement label" );
			draft.PlacementLabel = "Unused draft";
			draft.Choose( "input.button" );
			check.True( string.IsNullOrEmpty( draft.PlacementLabel ), "choosing a different component drops the placement label" );
			var blank = Place( check, rig, tool, listener, "input.button", draft.PlacementLabel, Vector3.Right * 128 );
			check.True( blank.IsValid() && blank.WireLabel == "", "blank placement starts without a label" );

			CheckCopiedSettings( check, first, owner );
			CheckDirectSpawn( check, rig, owner, raw, clean );
			CheckTools( check, rig, holder, listener, raw, clean );
			CheckHardware( check, rig, pawn, raw, clean );
			CheckFade( check, rig, owner, raw, clean );
			check.Equal( new string( 'x', 47 ), CircuitComponent.CleanLabel( new string( 'x', 47 ) + "\U0001F680" ),
				"label limit never splits a UTF-16 pair" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void CheckDirectSpawn( CircuitCheck check, CircuitTestRig rig, Connection owner, string raw, string clean )
	{
		var request = new CircuitSpawnRequest { Caller = owner, Entry = "gate.add", Label = new string( 'x', 257 ),
			Surface = new Transform( new Vector3( 1400, 1700, 3100 ), Rotation.Identity ) };
		var rejected = CircuitSpawner.Spawn( request );
		if ( rejected.Object.IsValid() ) rig.Keep( rejected.Object );
		check.True( !rejected.Ok && !rejected.Object.IsValid(), "direct host placement refuses oversized label ingress" );
		request.Label = raw;
		var result = CircuitSpawner.Spawn( request );
		if ( result.Object.IsValid() ) rig.Keep( result.Object );
		var gate = result.Object.IsValid() ? result.Object.GetComponent<CircuitComponent>( true ) : null;
		check.True( result.Ok && gate.IsValid() && gate.WireLabel == clean && gate.WireUUID == result.Object.Id.ToString( "D" ),
			"direct host gate placement sanitizes the requested label and generates its own UUID" );
	}

	static void CheckTools( CircuitCheck check, CircuitTestRig rig, GameObject holder, CircuitTestListener listener,
		string raw, string clean )
	{
		var surface = rig.Object( "circuit_identity_gate_surface", new Vector3( 0, 256, 750 ) );
		surface.Tags.Add( "world" );
		var point = new ToolMode.SelectionPoint { GameObject = surface,
			LocalTransform = new Transform( Vector3.Zero, Rotation.LookAt( Vector3.Up ) ) };
		var gate = holder.AddComponent<CircuitGateTool>( false );
		gate.Place.Choose( "gate.add" );
		gate.Place.PlacementLabel = raw;
		var before = listener.Posted;
		gate.Spawn( point, "gate.add", "{\"WireLabel\":\"Copied\"}", 0, gate.Place.PlacementLabel );
		var placed = listener.Posted == before + 1 ? rig.Keep( listener.Created?.FirstOrDefault() ) : null;
		var part = placed?.GetComponent<CircuitComponent>( true );
		check.True( part.IsValid() && part.CatalogId == "gate.add" && part.WireLabel == clean &&
			part.WireUUID == placed.Id.ToString( "D" ), "gate tool transports the draft independently of copied settings" );

		var tool = holder.AddComponent<CircuitChipTool>( false );
		point.GameObject = rig.Object( "circuit_identity_chip_surface", new Vector3( 0, 384, 750 ) );
		point.GameObject.Tags.Add( "world" );
		var bundle = new CircuitChipBundle { Source = "@outputs Out\nOut = 7" }.Pack();
		before = listener.Posted;
		tool.Part( 0, 1, bundle );
		tool.Upload( point, 0, 0, 0, raw );
		var root = listener.Posted == before + 1 ? rig.Keep( listener.Created?.FirstOrDefault() ) : null;
		var chip = root?.GetComponent<CircuitChipComponent>( true );
		check.True( chip.IsValid() && chip.WireLabel == clean && chip.WireUUID == root.Id.ToString( "D" ),
			"fresh Chip upload cleans the label and uses the new root UUID" );
		if ( !chip.IsValid() ) return;
		try
		{
			point.GameObject = root;
			var source = "@outputs Out\nOut = 9";
			tool.Part( 0, 1, new CircuitChipBundle { Source = source }.Pack() );
			tool.Upload( point, 0, 0, 0, "Ignored replacement" );
			check.True( listener.Posted == before + 2 && root.GetComponent<CircuitChipComponent>() == chip &&
				chip.Source == source && chip.WireLabel == clean && chip.WireUUID == root.Id.ToString( "D" ),
				"successful Chip reprogramming cannot replace placement identity" );
		}
		finally { if ( chip.IsValid() ) chip.Enabled = false; }
	}

	static void CheckHardware( CircuitCheck check, CircuitTestRig rig, Player pawn, string raw, string clean )
	{
		var root = rig.Keep( new GameObject( false, "circuit_identity_hardware" ) );
		root.WorldPosition = pawn.EyeTransform.Position + Vector3.Up * 480f;
		root.Tags.Add( "removable" );
		var prop = root.AddComponent<Prop>();
		prop.IsStatic = true;
		prop.Model = Model.Load( "models/sbox/doors/door_a/door_a.vmdl" );
		if ( prop.Model is null || prop.Model.IsError ) { check.True( false, "stock door model missing" ); return; }
		var box = root.AddComponent<BoxCollider>();
		box.Center = prop.Model.Bounds.Center;
		box.Scale = prop.Model.Bounds.Size;
		Ownable.Set( root, Connection.Local );
		root.Enabled = true;
		var id = root.Id.ToString( "D" );
		var request = new CircuitDoorRequest { Caller = Connection.Local, Target = root, Hardware = "smart",
			Label = new string( 'x', 257 ) };
		var install = CircuitDoorInstall.Hooks().Apply;
		var invalid = install( request );
		if ( invalid.Object.IsValid() && invalid.Object != root ) rig.Keep( invalid.Object );
		check.True( !invalid.Ok && !root.GetComponent<CircuitDoorDevice>( true ).IsValid(), "oversized label cannot install hardware" );
		request.Label = raw;
		var result = install( request );
		if ( result.Object.IsValid() && result.Object != root ) rig.Keep( result.Object );
		var door = root.GetComponent<CircuitDoorDevice>();
		check.True( result.Ok && door.IsValid() && door.WireLabel == clean && door.WireUUID == id &&
			root.GetComponent<Prop>() == prop, "hardware names the fitting and preserves the stock door identity " + result.Reason );
	}

	static void CheckPanel( CircuitCheck check, CircuitPlacer draft )
	{
		var parent = new Panel();
		try
		{
			var panel = CircuitPlacementIdentity.Add( parent, () => draft.PlacementLabel, value => draft.PlacementLabel = value );
			var input = panel.Descendants.OfType<TextEntry>().SingleOrDefault();
			var clear = panel.Descendants.FirstOrDefault( child => child.HasClass( "placement-clear" ) );
			check.True( input is not null && input.HasClass( "placement-label" ) && clear is not null &&
				panel.Descendants.OfType<Label>().Any( child => child.HasClass( "placement-uuid" ) ),
				"draft exposes one label field and a read-only UUID notice" );
			if ( input is null || clear is null ) return;
			// CircuitSelectorUiTests.Advance checks queued input and clear events on a mounted sheet.
		}
		finally { parent.Delete( true ); }
	}

	static CircuitComponent Place( CircuitCheck check, CircuitTestRig rig, CircuitSpawnTool tool, CircuitTestListener listener,
		string id, string label, Vector3 offset )
	{
		var surface = rig.Object( "circuit_test_placement_identity_surface", new Vector3( 0, 0, 750 ) + offset );
		surface.Tags.Add( "world" );
		var point = new ToolMode.SelectionPoint { GameObject = surface,
			LocalTransform = new Transform( Vector3.Zero, Rotation.LookAt( Vector3.Up ) ) };
		var before = listener.Posted;
		tool.Spawn( point, id, "{\"WireLabel\":\"Copied label\",\"WireUUID\":\"00000000-0000-0000-0000-000000000001\"}", 0, label );
		var root = listener.Posted == before + 1 ? listener.Created?.FirstOrDefault() : null;
		if ( root.IsValid() ) rig.Keep( root );
		var component = root.IsValid() ? root.GetComponent<CircuitComponent>( true ) : null;
		check.True( component.IsValid() && component.Active && component.CatalogId == id,
			id + " fresh tool placement succeeds and posts its own active component" );
		return component;
	}

	static void CheckCopiedSettings( CircuitCheck check, CircuitComponent part, Connection owner )
	{
		var before = part.WireLabel;
		var uuid = part.WireUUID;
		var copy = part.Serialize()?.AsObject();
		check.True( copy is not null, "placed device has copied settings" );
		if ( copy is null ) return;
		check.True( copy["WireLabel"]?.ToString() == before && copy["WireUUID"] is null,
			"settings store the label but never serialize the computed UUID as a property" );
		var request = new CircuitEditRequest { Caller = owner, Target = part, Entry = part.CatalogId,
			Settings = "{\"WireLabel\":\"Spoof label\",\"WireUUID\":\"00000000-0000-0000-0000-000000000001\"}",
			Hooks = new CircuitPlaceHooks { Apply = ( target, settings ) => target.Enabled = false } };
		check.True( CircuitWireSettings.Apply( request ) is not null && part.Active &&
			part.WireLabel == before && part.WireUUID == uuid,
			"an in-place settings request cannot overwrite either placement identity field" );
		request.Settings = "{\"Value\":29}";
		request.Hooks = new CircuitPlaceHooks { Apply = ( target, settings ) =>
			((CircuitConstant)target).Value = Json.FromNode<float>( JsonNode.Parse( settings )["Value"] ) };
		check.Equal( null, CircuitWireSettings.Apply( request ), "valid in-place settings still apply" );
		check.True( ((CircuitConstant)part).Value == 29 && part.WireLabel == before && part.WireUUID == uuid,
			"successful settings edit preserves the device label and UUID" );
	}

	static void CheckFade( CircuitCheck check, CircuitTestRig rig, Connection owner, string raw, string clean )
	{
		var root = rig.Keep( new GameObject( false, "circuit_identity_fade_target" ) );
		root.WorldPosition = Player.FindLocalPlayer().EyeTransform.Position + Vector3.Up * 640f;
		root.Tags.Add( "removable" );
		var prop = root.AddComponent<Prop>();
		prop.Model = Model.Cube;
		prop.IsStatic = true;
		var box = root.AddComponent<BoxCollider>();
		box.Center = Model.Cube.Bounds.Center;
		box.Scale = Model.Cube.Bounds.Size;
		Ownable.Set( root, owner );
		root.Enabled = true;
		var id = root.Id;
		var request = new CircuitSpawnRequest { Caller = owner, Entry = "control.fading_door", Label = raw, WeldTo = root };
		var result = CircuitDoorAttach.Attach( request );
		if ( result.Object.IsValid() && result.Object != root ) rig.Keep( result.Object );
		var door = root.GetComponent<CircuitFadingDoor>();
		check.True( result.Ok && result.Object.IsValid() && result.Object != root &&
			door.IsValid() && door.Active && door.WireLabel == clean && door.WireUUID == id.ToString( "D" ) &&
			root.GetComponent<Prop>() == prop, "Fading Door labels the fresh attachment without replacing its prop or UUID" );
		if ( !door.IsValid() ) return;
		var edit = CircuitDoorInstall.Hooks().EditFade( new CircuitFadeEdit
		{
			Caller = owner, Door = door, Previous = door.Activation, PreviousSeconds = door.Seconds,
			Settings = "{\"Seconds\":7,\"WireLabel\":\"Ignored\",\"WireUUID\":\"Ignored\"}"
		} );
		check.True( edit is null && door.Seconds == 7 && door.WireLabel == clean && door.WireUUID == id.ToString( "D" ),
			"Fading Door settings change without renaming the fitted component " + edit );
	}
}
