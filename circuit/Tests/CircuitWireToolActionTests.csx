/// <summary>
/// The wire tool's host RPCs run the whole action chain for the local player. Link: a cancelled
/// action wires nothing; a wire's link pair gets its owner before it's spawned, is enabled,
/// tracked and undone by the player's undo; refusals (not a component, kinds that don't match,
/// the wire rate) wire and post nothing. Unlink: cancelled keeps the wire, otherwise it goes
/// (within the wire rate);
/// an unwired input posts nothing.
/// </summary>
public static class CircuitWireToolActionTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var policy = CircuitPolicy.Current();
		var linkRate = policy.LinksPerSecond;
		var holder = new GameObject( player.GameObject, true, "circuit_test_wire_tool" );
		var tool = holder.AddComponent<CircuitWireTool>( false );
		var listener = rig.Object( "circuit_test_listener" ).AddComponent<CircuitTestListener>();
		try
		{
			CircuitLimits.Reset();
			policy.LinksPerSecond = 0;
			var a = rig.Spawn( "gate.add", new Vector3( 0, 0, 600 ) );
			var b = rig.Spawn( "gate.negate", new Vector3( 0, 40, 600 ) );

			listener.Cancel = true;
			tool.Link( a, "Out", b, "A", 1 );
			check.True( b.WireInto( "A" ) is null, "a cancelled link wires nothing" );
			check.Equal( 0, listener.Posted, "and posts nothing" );
			listener.Cancel = false;

			tool.Link( a, "Out", b, "A", 2 );
			var wire = b.WireInto( "A" );
			check.True( wire is not null, "the link RPC wires" );
			check.Equal( 1, listener.Posted, "and posts one tool action" );
			var targetLink = wire?.Link;
			var sourceLink = targetLink?.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
			check.True( targetLink?.Enabled == true && sourceLink?.Enabled == true, "both ends of the link are on" );
			check.Equal( Connection.Local.Id, targetLink?.Components.Get<Ownable>( FindMode.EverythingInSelf )?.Owner?.Id, "the target end is owned" );
			check.Equal( Connection.Local.Id, sourceLink?.Components.Get<Ownable>( FindMode.EverythingInSelf )?.Owner?.Id, "the source end is owned" );
			check.True( listener.Created is not null && listener.Created.Contains( targetLink ) && listener.Created.Contains( sourceLink ), "both ends are tracked" );
			rig.Feed( a, "A", 2.0 );
			check.Equal( -2.0, CircuitTestRig.Number( b ), "values flow down the tool's wire" );

			Player.RunUndo( Connection.Local );
			check.True( listener.Undone?.Contains( targetLink ) == true, "the player's undo removes the wire's link" );

			// Refusals.
			var posted = listener.Posted;
			tool.Link( listener, "Out", b, "A", 3 );
			check.Equal( posted, listener.Posted, "a component that isn't Circuit's" );
			var text = rig.Spawn( "gate.string_upper" );
			var c = rig.Spawn( "gate.negate" );
			tool.Link( text, "Out", c, "A", 4 );
			check.True( c.WireInto( "A" ) is null && listener.Posted == posted, "kinds that don't match" );
			tool.Link( a, "Nope", c, "A", 5 );
			check.True( c.WireInto( "A" ) is null && listener.Posted == posted, "a port that doesn't exist" );

			CircuitLimits.Reset();
			policy.LinksPerSecond = 1;
			tool.Link( a, "Out", c, "A", 6 );
			check.True( c.WireInto( "A" ) is not null, "first wire this second" );
			var d = rig.Spawn( "gate.negate" );
			tool.Link( a, "Out", d, "A", 7 );
			check.True( d.WireInto( "A" ) is null, "the second is too fast" );
			policy.LinksPerSecond = 0;

			// Unlink.
			posted = listener.Posted;
			listener.Cancel = true;
			tool.Unlink( c, "A" );
			check.True( c.WireInto( "A" ) is not null, "a cancelled unlink keeps the wire" );
			listener.Cancel = false;
			tool.Unlink( c, "A" );
			check.True( c.WireInto( "A" ) is null, "the unlink RPC removes the wire" );
			check.Equal( posted + 1, listener.Posted, "and posts one tool action" );
			tool.Unlink( c, "A" );
			check.Equal( posted + 1, listener.Posted, "unwiring an unwired input posts nothing" );
			tool.Unlink( listener, "A" );
			check.Equal( posted + 1, listener.Posted, "nor does unwiring something that isn't Circuit's" );

			CircuitLimits.Reset();
			policy.LinksPerSecond = 1;
			check.True( rig.Wire( a, "Out", c, "A" ) is null && rig.Wire( a, "Out", d, "A" ) is null, "two wires to take off" );
			tool.Unlink( c, "A" );
			tool.Unlink( d, "A" );
			check.True( c.WireInto( "A" ) is null && d.WireInto( "A" ) is not null, "unwiring counts against the wire rate" );
			policy.LinksPerSecond = 0;
		}
		finally
		{
			policy.LinksPerSecond = linkRate;
			CircuitLimits.Reset();
			holder.DestroyImmediate();
			rig.Dispose();
		}

		return check.Result();
	}
}
