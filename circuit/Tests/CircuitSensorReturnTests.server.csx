/// <summary>A visitor who comes, goes and comes back starts the wired Speaker every time, whichever output feeds Play.</summary>
public static class CircuitSensorReturnTests
{
	const int Visits = 4;

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var perEmitter = limits.SoundsPerSecond;
		var perOwner = limits.SoundsPerPlayerPerSecond;
		try
		{
			// Every visit happens within one second here, so the sound rate must not decide the result.
			CircuitLimits.Reset();
			limits.SoundsPerSecond = 50;
			limits.SoundsPerPlayerPerSecond = 500;
			var found = new[] { "Found", "Target", "Targets", "Count", "Distance" };
			var at = new Vector3( 4300, 5100, 3500 );
			ComeAndGo( check, rig, "sphere", rig.Spawn( "sensor.target_finder", at ), found );
			var line = (CircuitTargetFinder)rig.Spawn( "sensor.target_finder", at + Vector3.Up * 1000 );
			line.TraceOnly = true;
			ComeAndGo( check, rig, "line", line, found );
			ComeAndGo( check, rig, "ranger", rig.Spawn( "sensor.ranger", at + Vector3.Up * 2000 ), new[] { "Hit", "Entity", "Distance" } );
			Contraption( check, rig, at + Vector3.Up * 3000 );
		}
		finally
		{
			limits.SoundsPerSecond = perEmitter;
			limits.SoundsPerPlayerPerSecond = perOwner;
			CircuitLimits.Reset();
			rig.Dispose();
		}
		return check.Result();
	}

	static void ComeAndGo( CircuitCheck check, CircuitTestRig rig, string title, CircuitComponent sensor, string[] outputs )
	{
		var at = sensor.WorldPosition;
		Solid( sensor );
		var speakers = new List<CircuitSoundEmitter>();
		for ( var i = 0; i < outputs.Length; i++ )
		{
			var speaker = Speaker( rig, at + new Vector3( -60, i * 20 - 40, 0 ) );
			check.Equal( null, rig.Wire( sensor, outputs[i], speaker, "Play" ), $"{title} {outputs[i]} wires into Play" );
			speakers.Add( speaker );
		}
		// One through a gate, and for a finder straight ahead, where its beam meets the Speaker once the visitor is gone.
		var gate = rig.Spawn( "gate.or", at + new Vector3( -100, 0, 0 ) );
		Solid( gate );
		var ahead = Speaker( rig, at + new Vector3( sensor is CircuitTargetFinder ? 200 : -140, 0, 0 ) );
		check.Equal( null, rig.Wire( sensor, outputs[0], gate, "A" ), title + " wires into a gate" );
		check.Equal( null, rig.Wire( gate, "Out", ahead, "Play" ), title + " gate wires into Play" );
		speakers.Add( ahead );

		var away = at + new Vector3( 0, 1500, 0 );
		var visitor = CircuitSensorComponentTests.Box( rig, away );
		visitor.Tags.Add( "player" );
		Look( sensor );
		for ( var i = 0; i < speakers.Count; i++ ) check.Equal( 0, speakers[i].Played, $"{title} Speaker {i} is quiet with nobody there" );

		for ( var visit = 1; visit <= Visits; visit++ )
		{
			visitor.WorldPosition = at + new Vector3( 100, 0, 0 );
			Look( sensor );
			for ( var i = 0; i < speakers.Count; i++ ) check.Equal( visit, speakers[i].Played, $"{title} Speaker {i} plays on visit {visit}" );
			visitor.WorldPosition = away;
			Look( sensor );
			for ( var i = 0; i < speakers.Count; i++ ) check.True( !speakers[i].Play, $"{title} Speaker {i} is off after visit {visit}" );
		}
	}

	// What the finder is built on is not a target, however far down the joints. A loose prop still is.
	static void Contraption( CircuitCheck check, CircuitTestRig rig, Vector3 at )
	{
		var finder = (CircuitTargetFinder)rig.Spawn( "sensor.target_finder", at );
		Solid( finder );
		finder.Range = 300;
		var plate = CircuitSensorComponentTests.Box( rig, at + new Vector3( -50, 0, 0 ) );
		var post = CircuitSensorComponentTests.Box( rig, at + new Vector3( 0, 60, 0 ) );
		var loose = CircuitSensorComponentTests.Box( rig, at + new Vector3( 0, 0, 200 ) );
		finder.GameObject.AddComponent<FixedJoint>().Body = plate;
		plate.AddComponent<FixedJoint>().Body = post;
		Look( finder );
		check.True( !finder.Wants( plate ) && !finder.Wants( post ), "its own contraption is not wanted" );
		check.True( finder.Output( "Target" ).Entity == loose, "a loose prop is the target" );
		check.Equal( 1.0, CircuitTestRig.Number( finder, "Count" ), "and the only one" );
	}

	// A new tick, so the loop guard holds nothing back, then one look.
	static void Look( CircuitComponent sensor )
	{
		CircuitSystem.Step( 0 );
		if ( sensor is CircuitRanger ranger ) ranger.Measure();
		else if ( sensor is CircuitTargetFinder finder ) finder.Search();
	}

	static CircuitSoundEmitter Speaker( CircuitTestRig rig, Vector3 position )
	{
		var speaker = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter", position );
		Solid( speaker );
		return speaker;
	}

	// A placed part is a frozen physics box.
	static void Solid( CircuitComponent part )
	{
		part.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 6 );
		part.GameObject.AddComponent<Rigidbody>().MotionEnabled = false;
	}
}
