/// <summary>Undo waits for a safe close after its own marker has already retired.</summary>
public static class CircuitDoorOccupiedUndoTests
{
	const int WireGroup = -10201;
	const string PropTag = "circuit_safe102_prop";
	const string ObstacleTag = "circuit_safe102_obstacle";

	public static string Run()
	{
		var check = new CircuitCheck();
		var owner = Connection.Local;
		if ( !Networking.IsHost || owner is null || owner.Id == Guid.Empty )
			return "occupied door undo needs a local host";
		if ( CircuitHost.Hooks().Host is null )
			return "occupied door undo needs the host query budget";

		var tokens = CircuitSystem.State().UndoTokens;
		if ( tokens.TokenFor( owner.Id, WireGroup ) is not null )
			return "occupied door undo fixture wire group is already in use";

		var rig = new CircuitTestRig();
		var limits = CircuitPolicy.Current().Components;
		var previousLimit = limits.PhysicsQueriesPerOwnerPerTick;
		try
		{
			limits.PhysicsQueriesPerOwnerPerTick = 1;
			var root = rig.Keep( new GameObject( false, "circuit_safe102_door" ) );
			root.WorldTransform = new Transform( new Vector3( -3584, 2048, 4096 ), Rotation.FromYaw( 32 ), new Vector3( 0.16f, 1.12f, 1.92f ) );
			root.Tags.Add( PropTag );
			var prop = root.AddComponent<Prop>();
			prop.Model = Model.Cube;
			prop.IsStatic = true;
			prop.Tint = new Color( 0.31f, 0.54f, 0.72f, 0.6f );
			var collider = root.AddComponent<BoxCollider>();
			collider.Center = prop.Model.Bounds.Center;
			collider.Scale = prop.Model.Bounds.Size;
			Ownable.Set( root, owner );
			root.Enabled = true;
			var renderer = root.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
			var ownable = root.GetComponent<Ownable>();
			if ( !renderer.IsValid() || !ownable.IsValid() ) return "occupied door undo fixture has no renderer or owner";

			var pose = root.WorldTransform;
			var originalTint = renderer.Tint;
			var savedTint = prop.Tint;
			var model = prop.Model;
			var centre = pose.PointToWorld( collider.Center );
			var span = pose.Rotation.Forward * 48f;
			check.True( HitsProp( root, centre, span ), "the owned prop starts solid" );
			check.True( originalTint.a > 0f && originalTint.a < 1f, "initial renderer tint is translucent" );

			var attach = CircuitSpawner.Spawn( new CircuitSpawnRequest
			{
				Caller = owner, Entry = "control.fading_door", Surface = pose, WeldTo = root
			} );
			var marker = attach.Object;
			if ( marker.IsValid() && marker.Root != root ) rig.Keep( marker );
			var door = root.GetComponent<CircuitFadingDoor>( true );
			var token = marker?.Components.Get<CircuitDoorUndoToken>( FindMode.EverythingInSelf );
			check.True( attach.Ok && token.IsValid() && token.Door == door && token.OwnerId == owner.Id &&
				marker.Root != root && door.IsValid() && door.Active, "the exact attachment has its own undo marker" );
			if ( !attach.Ok || !token.IsValid() || token.Door != door || !door.IsValid() ) return check.Result();

			var source = (CircuitConstant)rig.Spawn( "input.constant" );
			Ownable.Set( source.GameObject, owner );
			source.Value = 0;
			var link = CircuitWiring.Link( new CircuitLinkRequest
			{
				Caller = owner, Source = source, Output = "Out", Target = door, Input = "Open", Group = WireGroup
			} );
			if ( link.New ) rig.Keep( link.Object );
			check.True( link.Ok && link.New, "the fixture drives Open through a real wire" );
			if ( !link.Ok || !link.New ) return check.Result();

			CircuitSystem.Step( 0f );
			source.Value = 1;
			CircuitSystem.Step( 0f );
			door.AdvanceFade( 0.2f );
			check.True( door.IsOpen && collider.Tags.Has( "noclip" ) && Passes( root, centre, span ) && renderer.Tint.a == originalTint.a * 0.55f,
				"the prop is faded and passable before undo" );
			if ( !door.IsOpen || !collider.Tags.Has( "noclip" ) ) return check.Result();

			var obstacle = rig.Keep( new GameObject( false, "circuit_safe102_obstacle" ) );
			obstacle.Tags.Add( "player" );
			obstacle.Tags.Add( ObstacleTag );
			obstacle.WorldPosition = centre;
			obstacle.AddComponent<BoxCollider>().Scale = new Vector3( 8f, 8f, 24f );
			obstacle.Enabled = true;
			var overlap = root.Scene.Trace.Box( collider.Scale * pose.Scale, centre, centre + pose.Rotation.Forward * 0.01f )
				.Rotated( pose.Rotation ).WithTag( ObstacleTag ).IgnoreGameObjectHierarchy( root ).Run();
			check.True( overlap.Hit || overlap.StartedSolid, "a player-tagged fixture collider occupies the actual closing volume" );
			if ( !overlap.Hit && !overlap.StartedSolid ) return check.Result();

			var runner = CircuitTickRunner.Ensure( root.Scene );
			check.True( runner.IsValid(), "the production undo listener exists" );
			if ( !runner.IsValid() ) return check.Result();
			marker.Destroy();
			runner.OnUndone( new UndoEvent { Objects = new List<GameObject> { marker } } );
			check.True( marker.IsDestroyed, "the undo marker is already retiring" );
			CheckPassable( check, root, door, collider, centre, span, "occupied undo" );
			if ( !door.IsValid() || !door.Active ) return check.Result();

			CircuitSystem.Step( 0.125f );
			CheckPassable( check, root, door, collider, centre, span, "next occupied tick" );
			if ( !door.IsValid() || !door.Active ) return check.Result();
			check.True( !CircuitSystem.CanQueryFor( owner.Id ), "the occupied check used the owner's only query for that tick" );
			obstacle.Enabled = false;
			door.RunThink( 0.125f );
			CheckPassable( check, root, door, collider, centre, span, "clear doorway with query budget exhausted" );

			// A fresh host tick permits a real clear check. Do not dispatch another undo.
			CircuitSystem.Step( 0.125f );
			check.True( !root.GetComponent<CircuitFadingDoor>( true ).IsValid() &&
				!CircuitSystem.State().Live.Contains( door ), "the pending undo automatically detaches after a permitted clear check" );
			check.True( root.IsValid() && !root.IsDestroyed && root.GetComponent<Prop>() == prop &&
				root.GetComponent<Ownable>() == ownable && ownable.Owner == owner, "the exact original prop and owner survive" );
			check.True( !collider.Tags.Has( "noclip" ) && HitsProp( root, centre, span ), "the original collision is restored" );
			check.True( renderer.Enabled && renderer.Tint == originalTint && prop.Tint == savedTint, "the original render and saved tint including alpha are restored" );
			check.True( prop.Model == model && prop.IsStatic, "model and static physics remain intact" );
			check.True( root.WorldPosition == pose.Position && root.WorldRotation == pose.Rotation && root.WorldScale == pose.Scale,
				"the original transform remains intact" );
		}
		finally
		{
			limits.PhysicsQueriesPerOwnerPerTick = previousLimit;
			rig.Dispose();
		}

		return check.Result();
	}

	// Above the middle, clear of the fixture that stands in the doorway.
	static bool HitsProp( GameObject root, Vector3 centre, Vector3 span ) =>
		CircuitDoorWalk.Stopped( root, centre + Vector3.Up * 30, span );

	static bool Passes( GameObject root, Vector3 centre, Vector3 span ) =>
		CircuitDoorWalk.Through( root, centre + Vector3.Up * 30, span );

	static void CheckPassable( CircuitCheck check, GameObject root, CircuitFadingDoor door, BoxCollider collider, Vector3 centre, Vector3 span, string phase )
	{
		check.True( door.IsValid() && door.Active && door.IsOpen && root.GetComponent<CircuitFadingDoor>( true ) == door &&
			collider.Tags.Has( "noclip" ) && Passes( root, centre, span ), phase + " preserves the attached, open and passable prop" );
	}
}