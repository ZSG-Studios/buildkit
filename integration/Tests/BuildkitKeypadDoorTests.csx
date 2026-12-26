/// <summary>A host keypad drives the fading property attached to an existing same-owner prop.</summary>
public static class BuildkitKeypadDoorTests
{
	const int WireGroup = -99001;
	const int FixtureCode = 10007;
	const int WrongCode = 10008;
	const string SlabTag = "bk_prop99_slab";

	public static string Run()
	{
		var check = new BuildkitCheck();
		var caller = Connection.Local;
		var pawn = CircuitChipSystem.PlayerObject( caller );
		var submit = CircuitKeypadHost.Hooks().Submit;
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty || !pawn.IsValid() )
			return "keypad-door test requires the local host player's pawn";
		if ( submit is null || CircuitHost.Hooks().Host is null )
			return "keypad-door host adapters are missing";

		var model = Model.Load( "models/sbox/home/tv/tv.vmdl" );
		if ( model is null || model.IsError ) return "keypad-door fixture stock prop model unavailable";

		var tokens = CircuitSystem.State().UndoTokens;
		if ( tokens.TokenFor( caller.Id, WireGroup ) is not null )
			return "keypad-door fixture wire group is already occupied";

		GameObject padRoot = null;
		GameObject doorRoot = null;
		GameObject wireToken = null;
		GameObject attachToken = null;
		CircuitFadingDoor door = null;
		try
		{
			padRoot = FixtureRoot( "bk_prop99_pad", pawn.WorldPosition + Vector3.Left * 24f + Vector3.Up * 32f );
			Ownable.Set( padRoot, caller );
			var pad = padRoot.AddComponent<CircuitKeypad>();
			pad.CatalogId = "input.keypad";
			padRoot.Enabled = true;

			// Start with an ordinary Prop and exercise its native collision, with no test-added collider.
			doorRoot = FixtureRoot( "bk_prop99_owned_prop", pawn.WorldPosition + Vector3.Forward * 120f + Vector3.Up * 96f );
			Ownable.Set( doorRoot, caller );
			doorRoot.Tags.Add( "removable" );
			doorRoot.Tags.Add( SlabTag );
			var prop = doorRoot.AddComponent<Prop>();
			var tint = new Color( 0.31f, 0.54f, 0.75f, 0.63f );
			prop.Model = model;
			prop.Tint = tint;
			prop.StartAsleep = true;
			doorRoot.WorldScale = new Vector3( 4f, 56f, 96f ) / model.Bounds.Size;
			doorRoot.Enabled = true;

			var body = doorRoot.Components.Get<Rigidbody>( FindMode.EverythingInSelf );
			if ( body.IsValid() ) body.MotionEnabled = false;
			var renderer = doorRoot.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
			var pose = doorRoot.WorldTransform;
			var owner = doorRoot.GetComponent<Ownable>();
			var rootId = doorRoot.Id;
			var modelBefore = prop.Model;
			var tintBefore = renderer?.Tint ?? tint;
			var motionBefore = body.IsValid() && body.MotionEnabled;
			check.True( owner.IsValid() && owner.Owner == caller && renderer.IsValid() && Blocks( doorRoot ), "the owned stock prop starts with native render and solid collision" );
			check.Equal( tint, tintBefore, "the native prop starts with an authored translucent tint" );
			check.True( CircuitDoorTarget.Find( doorRoot, caller ) == doorRoot, "the normal owned prop is eligible for attachment" );

			var before = doorRoot.Scene.GetAllObjects( false ).Select( go => go.Id ).ToHashSet();
			var attached = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = caller, Entry = "control.fading_door", WeldTo = doorRoot, Surface = pose
			} );
			var returned = attached.Object;
			if ( returned.IsValid() && !before.Contains( returned.Id ) ) attachToken = returned;
			door = doorRoot.Components.Get<CircuitFadingDoor>( FindMode.EverythingInSelf );
			check.True( attached.Ok && attachToken.IsValid() && attachToken != doorRoot, "host returns a new undo token distinct from the original prop: " + attached.Reason );
			check.True( door.IsValid() && door.GameObject == doorRoot && door.CatalogId == "control.fading_door", "the fading component lives on the original prop" );
			foreach ( var go in doorRoot.Scene.GetAllObjects( false ) )
			{
				if ( !go.IsValid() || go.IsDestroyed || before.Contains( go.Id ) ) continue;
				check.True( !go.Components.Get<CircuitFadingDoor>( FindMode.EverythingInSelf ).IsValid() &&
					!go.Components.Get<ModelRenderer>( FindMode.EverythingInSelf ).IsValid() &&
					!go.Components.Get<Prop>( FindMode.EverythingInSelf ).IsValid(), "attachment creates no separate renderable door" );
			}
			var token = attachToken?.Components.Get<CircuitDoorUndoToken>( FindMode.EverythingInSelf );
			var exactToken = token.IsValid() && door.IsValid() && token.Door == door && token.OwnerId == caller.Id;
			check.True( exactToken, "the undo token identifies only this attachment and its owner" );
			if ( exactToken )
			{
				door.Seconds = 1f;
				var result = CircuitWiring.Link( new CircuitLinkRequest
				{
					Caller = caller, Source = pad, Output = "Grant", Target = door, Input = "Open", Group = WireGroup
				} );
				if ( result.New ) wireToken = result.Object;
				check.True( result.Ok && wireToken.IsValid(), "host creates the fixture's Grant to Open wire: " + result.Reason );
				var wire = door.WireInto( "Open" );
				check.True( wire is not null && wire.IsLive && wire.Source == pad && wire.Output == "Grant", "door Open reads the fixture keypad Grant" );
				if ( wireToken.IsValid() && wire is not null && wire.IsLive && wire.Source == pad && wire.Output == "Grant" )
				{
					CircuitSystem.Step( 0f );
					check.True( !door.IsOpen && Blocks( doorRoot ), "closed panel blocks a trace before entry" );
					submit( new CircuitKeypadRequest { Pad = pad, Caller = caller, Action = CircuitKeypad.Configure, Entry = FixtureCode } );
					submit( new CircuitKeypadRequest { Pad = pad, Caller = caller, Action = CircuitKeypad.Enter, Entry = WrongCode } );
					CircuitSystem.Step( 0f );
					check.True( pad.Output( "Deny" ).IsOn && !pad.Output( "Grant" ).IsOn, "wrong code produces Deny only" );
					check.True( !door.Input( "Open" ).IsOn && !door.IsOpen && Blocks( doorRoot ), "denial leaves the wired door solid" );
					// A fresh owner configuration starts the next scenario without changing any cooldown or clock.
					submit( new CircuitKeypadRequest { Pad = pad, Caller = caller, Action = CircuitKeypad.Configure, Entry = FixtureCode } );
					CircuitSystem.Step( 0f );
					check.True( !pad.Output( "Deny" ).IsOn && !pad.Output( "Grant" ).IsOn && !door.IsOpen, "reconfiguration leaves both outputs idle" );
					submit( new CircuitKeypadRequest { Pad = pad, Caller = caller, Action = CircuitKeypad.Enter, Entry = FixtureCode } );
					CircuitSystem.Step( 0f );
					check.True( pad.Output( "Grant" ).IsOn && !pad.Output( "Deny" ).IsOn && door.Input( "Open" ).IsOn, "authorized code delivers Grant to Open" );
					check.True( door.IsOpen && door.Output( "IsOpen" ).IsOn && Passes( doorRoot ), "grant opens the door and clears its collision" );
					for ( var i = 0; i < 4; i++ ) CircuitSystem.Step( 0.125f );
					check.True( !pad.Output( "Grant" ).IsOn && !door.Input( "Open" ).IsOn && door.IsOpen && Passes( doorRoot ), "grant expires before the door interval ends" );
					for ( var i = 0; i < 4; i++ ) CircuitSystem.Step( 0.125f );
					check.True( !door.IsOpen && !door.Output( "IsOpen" ).IsOn && Blocks( doorRoot ), "timeout restores the original prop's collision" );
					door.AdvanceFade( 1f );
					check.Equal( tintBefore, renderer?.Tint ?? Color.White, "closing restores the renderer tint, including alpha" );
					// Undo while the fixture is open. Dispatch only this token to the production listener.
					submit( new CircuitKeypadRequest { Pad = pad, Caller = caller, Action = CircuitKeypad.Configure, Entry = FixtureCode } );
					submit( new CircuitKeypadRequest { Pad = pad, Caller = caller, Action = CircuitKeypad.Enter, Entry = FixtureCode } );
					CircuitSystem.Step( 0f );
					check.True( door.IsOpen && Passes( doorRoot ), "the prop is passable when its fading property is undone" );
					door.AdvanceFade( 1f );
					var runner = CircuitSystem.State().Runner;
					check.True( runner.IsValid(), "the host has the normal undo listener" );
					if ( runner.IsValid() )
					{
						runner.OnUndone( new UndoEvent { Objects = new List<GameObject> { attachToken } } );
						CircuitSystem.Step( 0f );
						check.True( (!door.IsValid() || !door.Active) && !CircuitSystem.State().Live.Contains( door ), "undo retires the attached circuit component immediately" );
						check.True( doorRoot.IsValid() && !doorRoot.IsDestroyed && doorRoot.Id == rootId && prop.IsValid(), "undo keeps the exact original prop" );
						check.True( Blocks( doorRoot ), "undo restores the native prop collision" );
						check.True( doorRoot.GetComponent<Ownable>() == owner && owner.Owner == caller, "undo preserves the ownership component and owner" );
						check.Equal( modelBefore, prop.Model, "undo preserves the prop model" );
						check.Equal( tint, prop.Tint, "undo preserves the prop's saved tint and alpha" );
						check.Equal( tintBefore, renderer?.Tint ?? Color.White, "undo restores the procedural renderer tint" );
						check.Equal( pose, doorRoot.WorldTransform, "undo preserves the prop transform" );
						check.True( doorRoot.Components.Get<Rigidbody>( FindMode.EverythingInSelf ) == body &&
							(!body.IsValid() || body.MotionEnabled == motionBefore), "undo preserves the prop's physics body and motion setting" );
					}
				}
			}
		}
		finally
		{
			try
			{
				if ( door.IsValid() && door.WireInto( "Open" ) is not null )
				{
					check.Equal( null, CircuitWiring.Unlink( caller, door, "Open" ), "fixture wire unlinks" );
					check.True( door.WireInto( "Open" ) is null, "no wire remains on the fixture door" );
				}
			}
			finally
			{
				if ( wireToken.IsValid() ) wireToken.DestroyImmediate();
				if ( attachToken.IsValid() ) attachToken.DestroyImmediate();
				if ( doorRoot.IsValid() ) doorRoot.DestroyImmediate();
				if ( padRoot.IsValid() ) padRoot.DestroyImmediate();
			}
			CircuitSystem.Step( 0f );
			check.True( !padRoot.IsValid() && !doorRoot.IsValid() && !wireToken.IsValid() && !attachToken.IsValid(), "fixture roots and both tokens are gone" );
			check.True( tokens.TokenFor( caller.Id, WireGroup ) is null, "fixture undo group has no token" );
		}

		return check.Result();
	}

	static GameObject FixtureRoot( string name, Vector3 position )
	{
		var root = new GameObject( false, name );
		root.Flags |= GameObjectFlags.NotNetworked;
		root.NetworkMode = NetworkMode.Never;
		root.WorldPosition = position;
		return root;
	}

	static bool Blocks( GameObject panel ) => CircuitDoorWalk.Stopped( panel, Middle( panel ), panel.WorldRotation.Forward );

	static bool Passes( GameObject panel ) => CircuitDoorWalk.Through( panel, Middle( panel ), panel.WorldRotation.Forward );

	static Vector3 Middle( GameObject panel ) =>
		panel.WorldTransform.PointToWorld( panel.Components.Get<Prop>( FindMode.EverythingInSelf ).Model.Bounds.Center );
}
