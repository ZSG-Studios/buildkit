/// <summary>Selectors pass entity references. Permission remains with the receiving monitor.</summary>
public static class CircuitSelectorVideoTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			CheckGate( check, rig, "gate.if", "Then", "Else" );
			CheckGate( check, rig, "gate.select", "A", "B" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static void Pick( CircuitTestRig rig, CircuitSelector gate, bool first )
	{
		if ( gate is CircuitIfGate ) rig.Feed( gate, "Condition", first );
		else rig.Feed( gate, "Index", first ? 1.0 : 2.0 );
	}

	static void CheckGate( CircuitCheck check, CircuitTestRig rig, string id, string left, string right )
	{
		var gate = (CircuitSelector)rig.Spawn( id );
		var monitor = (CircuitMonitor)rig.Spawn( "display.monitor" );
		var first = (CircuitFeedCamera)rig.Spawn( "display.camera" );
		var second = (CircuitFeedCamera)rig.Spawn( "display.camera" );
		Ownable.Set( gate.GameObject, Connection.Local );
		Ownable.Set( monitor.GameObject, Connection.Local );
		Ownable.Set( first.GameObject, Connection.Local );
		first.RunEvaluate();
		second.RunEvaluate();
		check.Equal( null, rig.Wire( gate, "Out", monitor, "Camera" ), id + " output first" );
		check.Equal( null, rig.Wire( first, "Camera", gate, left ), id + " first camera" );
		check.Equal( null, rig.Wire( second, "Camera", gate, right ), id + " second camera" );

		Pick( rig, gate, true );
		check.True( monitor.ViewFor( Connection.Local ) == first && monitor.ViewFor( null ) is null,
			id + " owner can view, anonymous viewer cannot" );
		Pick( rig, gate, false );
		check.True( gate.Output( "Out" ).Entity == second.GameObject && second.Broadcasting &&
			monitor.FeedId == Guid.Empty && monitor.ViewFor( Connection.Local ) is null,
			id + " selected unowned camera clears the previous feed" );
		// Simulate stale replicated state on this test monitor to exercise the viewer's independent check.
		monitor.FeedId = second.GameObject.Id;
		check.True( monitor.ViewFor( Connection.Local ) is null, id + " viewer rejects stale unauthorized feed" );
		monitor.FeedId = Guid.Empty;
		Pick( rig, gate, true );
		check.True( monitor.ViewFor( Connection.Local ) == first, id + " recover first feed" );
		Ownable.Set( second.GameObject, Connection.Local );
		Pick( rig, gate, false );
		check.True( monitor.FeedId == second.GameObject.Id && monitor.ViewFor( Connection.Local ) == second,
			id + " same branch succeeds after ownership grant" );

		check.Equal( null, CircuitWiring.Unlink( Connection.Local, gate, left ), id + " remove first input" );
		check.Equal( null, CircuitWiring.Unlink( Connection.Local, gate, right ), id + " remove second input" );
		check.True( !gate.Ports.FindOutput( "Out" ).Auto && gate.Output( "Out" ).Type == CircuitType.Entity,
			id + " remaining monitor holds entity binding" );
		monitor.GameObject.DestroyImmediate();
		CircuitSystem.Step( 0 );
		check.True( gate.Binding == 0 && gate.Ports.FindOutput( "Out" ).Auto &&
			gate.Ports.FindInput( left ).Auto && gate.Ports.FindInput( right ).Auto,
			id + " target deletion alone returns data ports to automatic" );
	}
}
