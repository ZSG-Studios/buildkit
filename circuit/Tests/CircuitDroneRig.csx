/// <summary>
/// Test helper for circuit/Tests/CircuitDroneProof.ps1: builds a flying, hovering or driving drone through the
/// host's own spawn, upload and link calls, seats the local player on it, holds real input
/// actions and reports how the state.frame moves. Nothing here pushes the drone or calls a part.
/// </summary>
public static class CircuitDroneRig
{
	static readonly List<GameObject> made = new();
	static readonly CircuitDroneState state = new();

	/// <summary>
	/// Builds <paramref name="kind"/> ("flight", "hover" or "rover") at <paramref name="at"/>.
	/// A non-empty <paramref name="fault"/> breaks one thing, so the proof can be shown to fail.
	/// Returns "" or what was refused.
	/// </summary>
	public static string Build( string kind, string fault )
	{
		Cleanup();
		state.refusal = "";
		var player = Player.FindForConnection( Connection.Local );
		if ( !player.IsValid() ) return "no local player";
		state.playerHome = player.WorldPosition;
		var spot = state.playerHome + new Vector3( 250, 0, 40 );
		var floor = Game.ActiveScene.Trace.Ray( spot, spot + Vector3.Down * 2000 ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		if ( !floor.Hit ) return "no floor ahead of the player";
		var at = floor.HitPosition + Vector3.Up * (kind == "rover" ? 45 : 40);

		var rover = kind == "rover";
		state.frame = Box( at, rover ? new Vector3( 130, 70, 12 ) : new Vector3( 100, 100, 12 ) );
		var top = at + Vector3.Up * 6;

		var chair = GameObject.Clone( "entities/sents/chairs/plastic-chair.prefab", new CloneConfig
		{
			Transform = new Transform( top ),
			StartEnabled = true
		} );
		Ownable.Set( chair, Connection.Local );
		chair.NetworkSpawn( true, null );
		made.Add( chair );
		state.seat = chair.Components.Get<BaseChair>( FindMode.EverythingInSelfAndDescendants );
		if ( !state.seat.IsValid() ) return "the chair prefab has no seat";
		foreach ( var body in chair.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ) )
			body.MassOverride = 10;
		// Announced as spawned, so the server records who owns them, as for any prop a player spawns.
		var spawned = new List<GameObject> { state.frame, chair };
		Game.ActiveScene.RunEvent<Global.ISpawnEvents>( x => x.OnPostSpawn( new Global.ISpawnEvents.PostSpawnData
		{
			Transform = state.frame.WorldTransform,
			Player = Connection.Local,
			Objects = spawned
		} ) );
		CircuitPhysics.Join( chair, state.frame, true );

		state.pod = Part( "input.pod", top + new Vector3( -25, 0, 0 ), Vector3.Up );
		var source = rover ? CircuitDroneSamples.Rover : kind == "hover" ? CircuitDroneSamples.Hover : CircuitDroneSamples.Flight;
		var working = source;
		if ( fault == "level" ) source = source.Replace( "Tx = -U:y()", "Tx = U:y()" ).Replace( "Ty = U:x()", "Ty = -U:x()" );
		if ( fault == "deaf" ) source = source.Replace( "Forward - Backward", "0" );
		// A fault that edits nothing would leave a working drone and prove nothing.
		if ( fault is "level" or "deaf" && source == working ) return "the " + fault + " fault changed nothing";
		state.chip = Chip( source, top + new Vector3( 25, 0, 0 ), Vector3.Up );
		if ( state.refusal.Length > 0 ) return state.refusal;

		foreach ( var key in new[] { "Forward", "Backward", "Left", "Right", "Jump", "Duck" } )
			if ( !rover || key != "Duck" ) Wire( state.pod, key, state.chip, key );

		if ( rover )
		{
			var wheels = new List<CircuitComponent>();
			foreach ( var x in new[] { 45f, -45f } )
				foreach ( var y in new[] { 1f, -1f } )
				{
					var wheel = Part( "physics.wheel", at + new Vector3( x, y * 47, -5 ), Vector3.Left * y );
					if ( state.refusal.Length > 0 ) return state.refusal;
					// The default torque lifts the nose of a light build with a rider, and flips it.
					((CircuitWheel)wheel).Torque = 40000;
					((CircuitWheel)wheel).TopSpeed = 300;
					Wire( state.chip, "Throttle", wheel, "Throttle" );
					Wire( state.chip, "Brake", wheel, "Brake" );
					if ( x > 0 ) Wire( state.chip, "Steer", wheel, "Steer" );
				}
		}
		else
		{
			// Front left, front right, rear left, rear right.
			var index = 1;
			foreach ( var x in new[] { 40f, -40f } )
				foreach ( var y in new[] { 40f, -40f } )
				{
					var thruster = Part( "physics.vector_thruster", top + new Vector3( x, y, 0 ), Vector3.Up ) as CircuitVectorThruster;
					if ( state.refusal.Length > 0 ) return state.refusal;
					thruster.Relative = false;
					thruster.AtMount = fault != "centre";
					Wire( state.chip, "F" + index++, thruster, "Force" );
				}

			if ( kind == "hover" )
			{
				var ball = Part( "physics.hoverball", at + Vector3.Down * 6, Vector3.Down );
				if ( state.refusal.Length > 0 ) return state.refusal;
				Wire( state.chip, "On", ball, "On" );
				Wire( state.chip, "Climb", ball, "ZVelocity" );
			}
		}

		if ( state.refusal.Length > 0 ) return state.refusal;
		// Before the seat reads its driver (order 10), after the step re-reads the keyboard.
		state.hook = Game.ActiveScene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, 5, () => Press(), "CircuitDrone", "Hold drone keys" );
		state.seat.Sit( player.Controller );
		return "";
	}

	/// <summary>Holds exactly these input actions (names separated by spaces) from the next step.</summary>
	public static void Hold( string actions ) => state.held = actions ?? "";

	/// <summary>Sets the held keys for this physics step, as a player's keyboard would.</summary>
	public static void Press()
	{
		if ( state.held is null ) return;
		var held = state.held.Split( ' ' );
		foreach ( var action in CircuitPodController.Actions )
			Input.SetAction( action, held.Contains( action ) );
	}

	/// <summary>x y z pitch yaw roll tilt speed seated | pilot keys on | the chip's error.</summary>
	public static string Read()
	{
		if ( !state.frame.IsValid() ) return "gone";
		var body = state.frame.Components.Get<Rigidbody>();
		var p = state.frame.WorldPosition;
		var a = state.frame.WorldRotation.Angles();
		var tilt = Vector3.GetAngle( state.frame.WorldRotation.Up, Vector3.Up );
		var seated = state.seat.IsValid() && state.seat.IsOccupied ? 1 : 0;
		var error = state.chip is CircuitChipComponent c ? c.Error : "";
		var pressed = state.pod.IsValid() ? string.Join( ",", CircuitPodController.Keys.Where( key => state.pod.Output( key ).IsOn ) ) : "";
		return $"{p.x:0.#} {p.y:0.#} {p.z:0.#} {a.pitch:0.#} {a.yaw:0.#} {a.roll:0.#} {tilt:0.#} {body.Velocity.Length:0.#} {seated}|{pressed}|{error}";
	}

	/// <summary>A camera beside the drone for a screenshot, as its object id.</summary>
	public static string Look()
	{
		if ( !state.frame.IsValid() ) return "";
		if ( !state.camera.IsValid() )
		{
			state.camera = new GameObject( true, "circuit_drone_camera" );
			var view = state.camera.AddComponent<CameraComponent>();
			view.IsMainCamera = false;
			view.Priority = -10;
			view.FieldOfView = 70;
			made.Add( state.camera );
		}

		var heading = Rotation.FromYaw( state.frame.WorldRotation.Angles().yaw );
		state.camera.WorldPosition = state.frame.WorldPosition + heading.Forward * -190 + heading.Left * 150 + Vector3.Up * 110;
		state.camera.WorldRotation = Rotation.LookAt( state.frame.WorldPosition - state.camera.WorldPosition );
		return state.camera.Id.ToString();
	}

	/// <summary>Chip ports and timing, for looking into a failure.</summary>
	public static string Describe() => state.chip.IsValid() ? state.chip.Describe() : "";

	public static void Cleanup()
	{
		state.held = "";
		Press();
		state.held = null;
		state.hook?.Dispose();
		state.hook = null;
		var player = Player.FindForConnection( Connection.Local );
		if ( state.seat.IsValid() && player.IsValid() && state.seat.IsOccupied ) state.seat.Eject( player.Controller );
		foreach ( var go in made )
			if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
		if ( made.Count > 0 && player.IsValid() ) player.WorldPosition = state.playerHome;
		made.Clear();
		state.frame = null;
		state.seat = null;
		state.chip = null;
		state.pod = null;
		state.camera = null;
		CircuitLimits.Reset();
	}

	static GameObject Box( Vector3 at, Vector3 size )
	{
		var go = new GameObject( false, "circuit_drone_frame" );
		go.WorldTransform = new Transform( at, Rotation.Identity, size / 50f );
		go.Tags.Add( "removable" );
		// The dev box model carries no physics of its own, so the collider and body are added here.
		go.AddComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
		go.AddComponent<BoxCollider>().Scale = Vector3.One * 50;
		go.AddComponent<Rigidbody>().MassOverride = 100;
		Ownable.Set( go, Connection.Local );
		go.NetworkSpawn( true, null );
		made.Add( go );
		return go;
	}

	static CircuitComponent Part( string id, Vector3 position, Vector3 normal )
	{
		if ( state.refusal.Length > 0 ) return null;
		CircuitLimits.Reset();
		var result = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id,
			Surface = new Transform( position, Rotation.LookAt( normal, MathF.Abs( normal.z ) > 0.5f ? Vector3.Forward : Vector3.Up ) ),
			WeldTo = state.frame } );
		return Publish( id, result.Ok ? null : result.Reason, result.Object );
	}

	static CircuitComponent Chip( string source, Vector3 position, Vector3 normal )
	{
		if ( state.refusal.Length > 0 ) return null;
		CircuitLimits.Reset();
		var result = CircuitChipHost.Hooks().Upload( new CircuitChipRequest { Caller = Connection.Local,
			Bundle = new CircuitChipBundle { Source = source }.Pack(),
			Surface = new Transform( position, Rotation.LookAt( normal, Vector3.Forward ) ), WeldTo = state.frame } );
		return Publish( "chip", result.Ok ? null : result.Reason, result.Object );
	}

	static CircuitComponent Publish( string what, string reason, GameObject go )
	{
		if ( reason is not null ) { state.refusal = what + ": " + reason; return null; }
		Ownable.Set( go, Connection.Local );
		go.NetworkSpawn( true, null );
		made.Add( go );
		return go.GetComponent<CircuitComponent>();
	}

	static void Wire( CircuitComponent source, string output, CircuitComponent target, string input )
	{
		if ( state.refusal.Length > 0 || source is null || target is null ) return;
		CircuitLimits.Reset();
		var result = CircuitHost.Hooks().Link( new CircuitLinkRequest { Caller = Connection.Local,
			Source = source, Output = output, Target = target, Input = input } );
		if ( !result.Ok ) state.refusal = $"{output} -> {input}: {result.Reason}";
	}
}

/// <summary>What <see cref="CircuitDroneRig"/> keeps between calls.</summary>
public sealed class CircuitDroneState
{
	public GameObject frame;
	public BaseChair seat;
	public CircuitComponent chip;
	public CircuitComponent pod;
	public GameObject camera;
	public Vector3 playerHome;
	public string refusal;
	public string held;
	public System.IDisposable hook;
}


