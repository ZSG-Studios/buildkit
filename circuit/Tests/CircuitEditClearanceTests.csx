/// <summary>Flush controls can change type without treating their mounting wall as an obstacle.</summary>
public static class CircuitEditClearanceTests
{
	const string Preview = "circuit.refuse.confirm_change";
	const string Clearance = "circuit.refuse.clearance";

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var caller = Connection.Local;
		var edit = CircuitHost.Hooks().Edit;
		if ( !Networking.IsHost || caller is null || CircuitHost.Hooks().Host is null ) return "The local host edit hook is required";

		// Six host calls in one rate window: three previews and three confirmations.
		var rate = CircuitPolicy.Current().SpawnsPerSecond;
		if ( rate > 0 && rate < 6 )
			return "Run the clearance fixture with room for six edits in the normal host rate window";

		var spawnWindow = CircuitLimits.Spawns();
		try
		{
			// The script suite runs consecutive fixtures in a shared simulated instant.
			spawnWindow.Clear();
			var face = Rotation.FromYaw( 27f );
			var at = new Vector3( -4570, 2900, 7520 );
			var surface = new Transform( at, face );
			var wall = Box( rig, "circuit_test_edit_wall", at - face.Forward * 3f, face, new Vector3( 6, 64, 64 ) );
			var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = caller, Entry = "input.button", Surface = surface
			} );
			if ( !result.Ok || !result.Object.IsValid() ) return "Button placement failed";
			var root = rig.Keep( result.Object );
			Ownable.Set( root, caller );
			root.Enabled = true;
			var button = root.GetComponent<CircuitButton>();
			if ( !button.IsValid() || !button.Active ) return "Button not active on fixture wall";
			var mounting = root.WorldTransform;
			var collider = root.GetComponent<BoxCollider>();
			var renderer = root.GetComponent<ModelRenderer>();
			if ( !collider.IsValid() || !renderer.IsValid() ) return "Placed Button lacks its body";
			var boxCenter = collider.Center;
			var boxSize = collider.Scale;
			var model = renderer.Model;
			CheckMount( check, root, "input.button", surface, caller );

			var sink = rig.Spawn( "gate.not", at + face.Right * 70f );
			var buttonToken = Link( rig, caller, button, "Out", sink, 12171 );
			var wire = sink.WireInto( "A" );
			if ( !buttonToken.IsValid() || wire is null ) return "Button wire did not install";
			var before = button.WireEnds;
			var sinkBefore = sink.WireEnds;
			var applications = 0;
			var hooks = new CircuitPlaceHooks { Apply = ( part, data ) => { applications++; } };
			var toKeypad = new CircuitEditRequest { Caller = caller, Target = button,
				Entry = "input.keypad", Scale = 1f, Hooks = hooks };
			check.Equal( Preview, edit( toKeypad ), "Button to Keypad preview" );
			check.Equal( 1, CircuitEditPreview.RowCount( toKeypad.LossRows ), "preview names the outgoing Button wire" );
			if ( check.Result() != "" ) return check.Result();

			// The unit cube spans heights 3.5 to 4.5, above the Button (3.03) and inside the keypad clearance trace (4.7).
			var blockerPoint = surface.PointToWorld( new Vector3( 1f, 0f, 4f ) );
			var blocker = Box( rig, "circuit_test_edit_blocker", blockerPoint, face, new Vector3( 1f ) );
			var hit = root.Scene.Trace.Ray( blockerPoint + face.Forward * 4f, blockerPoint )
				.IgnoreGameObjectHierarchy( root ).Run();
			check.True( hit.Hit && hit.GameObject == blocker, "the proposed casting contains a traceable blocker" );
			toKeypad.Confirmed = true;
			check.Equal( Clearance, edit( toKeypad ), "Keypad request refuses the blocker after preview" );
			check.True( applications == 0 && button.Active && root.GetComponent<CircuitButton>() == button &&
				root.WorldPosition == mounting.Position && root.WorldRotation == mounting.Rotation &&
				root.WorldScale == mounting.Scale && renderer.Model == model && collider.Center == boxCenter &&
				collider.Scale == boxSize && sink.WireInto( "A" ) == wire && button.WireEnds == before &&
				sink.WireEnds == sinkBefore && buttonToken.IsValid(), "refusal preserves body, wire, token and settings" );
			if ( check.Result() != "" ) return check.Result();

			blocker.DestroyImmediate();
			toKeypad.Confirmed = false;
			check.Equal( Preview, edit( toKeypad ), "fresh Keypad preview after blocker removal" );
			check.Equal( 1, CircuitEditPreview.RowCount( toKeypad.LossRows ), "fresh preview still names the original wire" );
			toKeypad.Confirmed = true;
			check.Equal( null, edit( toKeypad ), "Keypad fits flush with its support wall present" );
			if ( check.Result() != "" ) return check.Result();
			rig.Run( 2, 0.02f );
			var keypad = root.GetComponent<CircuitKeypad>();
			check.True( wall.IsValid() && keypad.IsValid() && keypad.Active && (!button.IsValid() || !button.Active) &&
				sink.WireInto( "A" ) is null && string.IsNullOrEmpty( sink.WireEnds ), "Keypad replaces Button and removes its wire" );
			if ( !keypad.IsValid() ) return check.Result();
			CheckMount( check, root, "input.keypad", surface, caller );

			var keypadToken = Link( rig, caller, keypad, "Grant", sink, 12172 );
			if ( !keypadToken.IsValid() || sink.WireInto( "A" )?.Source != keypad ) return "Keypad wire did not install";
			var toButton = new CircuitEditRequest { Caller = caller, Target = keypad,
				Entry = "input.button", Scale = 1f, Hooks = hooks };
			check.Equal( Preview, edit( toButton ), "Keypad to Button preview" );
			check.Equal( 1, CircuitEditPreview.RowCount( toButton.LossRows ), "preview names the outgoing Keypad wire" );
			if ( check.Result() != "" ) return check.Result();
			toButton.Confirmed = true;
			check.Equal( null, edit( toButton ), "Button fits flush with its support wall present" );
			if ( check.Result() != "" ) return check.Result();
			rig.Run( 2, 0.02f );
			var replacement = root.GetComponent<CircuitButton>();
			check.True( wall.IsValid() && replacement.IsValid() && replacement.Active &&
				(!keypad.IsValid() || !keypad.Active) && sink.WireInto( "A" ) is null && string.IsNullOrEmpty( sink.WireEnds ),
				"Button replaces Keypad and removes its wire" );
			CheckMount( check, root, "input.button", surface, caller );
		}
		finally
		{
			spawnWindow.Clear();
			CircuitNativeResetPreview.Cancel( caller );
			rig.Dispose();
		}
		return check.Result();
	}

	static GameObject Box( CircuitTestRig rig, string name, Vector3 position, Rotation rotation, Vector3 size )
	{
		var root = rig.Object( name, position );
		root.WorldRotation = rotation;
		root.AddComponent<BoxCollider>().Scale = size;
		return root;
	}

	static GameObject Link( CircuitTestRig rig, Connection caller, CircuitComponent source, string port,
		CircuitComponent sink, int group )
	{
		var link = CircuitHost.Hooks().Link( new CircuitLinkRequest
		{
			Caller = caller, Source = source, Output = port, Target = sink, Input = "A", Group = group
		} );
		return link.Ok ? rig.Keep( link.Object ) : null;
	}

	static void CheckMount( CircuitCheck check, GameObject root, string entry, Transform surface, Connection caller )
	{
		var look = CircuitLooks.Find( entry );
		var expected = CircuitLooks.Place( surface, look );
		var renderer = root.GetComponent<ModelRenderer>();
		var box = root.GetComponent<BoxCollider>();
		var mount = look.Field ? "field " : "stock ";
		check.True( renderer.IsValid() && renderer.Model == look.Model() && box.IsValid() &&
			CircuitChipSystem.OwnerOf( root ) == caller, mount + entry + " retains catalogue body and owner" );
		check.Near( expected.Position, root.WorldPosition, 0.015f, mount + entry + " retains mounting point" );
		check.Near( 0f, expected.Rotation.Distance( root.WorldRotation ), 0.02f, mount + entry + " retains orientation" );
		check.Near( expected.Scale, root.WorldScale, 0.001f, mount + entry + " retains catalogue scale" );
		if ( !look.Field || !box.IsValid() ) return;

		var rear = root.WorldTransform.PointToWorld( box.Center - Vector3.Forward * box.Scale.x * 0.5f );
		check.Near( 0f, Vector3.Dot( rear - surface.Position, surface.Rotation.Forward ), 0.015f,
			mount + entry + " casting is flush while the model conduit enters the wall" );
	}
}
