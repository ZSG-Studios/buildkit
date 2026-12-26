/// <summary>
/// The wire tool's host RPCs run the whole action chain for the local player. Link: a cancelled
/// action wires nothing; the wires are data and land on one hidden, unnetworked undo token per
/// click group, which the player's undo removes along with exactly its wires; refusals (not a
/// component, kinds that don't match, the wire rate) wire and post nothing. Unlink: cancelled
/// keeps the wire, otherwise it goes (within the wire rate); an unwired input posts nothing.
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
			check.True( wire is not null && wire.Format == 1 && wire.Link is null, "the link RPC wires data (format 1, no link)" );
			check.Equal( 1, listener.Posted, "and posts one tool action" );
			check.True( listener.Created is null, "the tool tracks no objects for a wire (none are made)" );

			// One undo entry per click, and its object is the hidden token.
			var token = CircuitSystem.State().UndoTokens.TokenFor( Connection.Local.Id, 2 );
			check.True( token.IsValid(), "the click group has its undo token" );
			check.True( (token.GameObject.Flags & GameObjectFlags.NotNetworked) != 0, "the token isn't networked" );
			check.True( (token.GameObject.Flags & GameObjectFlags.NotSaved) != 0, "the token isn't saved" );
			check.True( (token.GameObject.Flags & GameObjectFlags.Hidden) != 0, "the token is hidden" );
			check.True( token.GameObject.Parent.IsValid() && token.GameObject.Parent.Tags.Has( "circuit_undo" ), "the token hangs under the hidden undo root" );

			// A second click on the same group records onto the same token (no new entry), so the
			// group can't undo twice.
			var bTwo = rig.Spawn( "gate.negate", new Vector3( 0, 80, 600 ) );
			tool.Link( a, "Out", bTwo, "A", 2 );
			check.True( CircuitSystem.State().UndoTokens.TokenFor( Connection.Local.Id, 2 ) == token, "a second wire of the same group records onto the same token" );
			check.True( bTwo.WireInto( "A" ) is not null, "and its wire is made" );

			rig.Feed( a, "A", 2.0 );
			check.Equal( -2.0, CircuitTestRig.Number( b ), "values flow down the tool's wire" );

			// The undo takes the token and exactly the wires it holds.
			Player.RunUndo( Connection.Local );
			check.True( listener.Undone?.Contains( token.GameObject ) == true, "the player's undo removes the token" );
			check.True( b.WireInto( "A" ) is null && bTwo.WireInto( "A" ) is null, "and takes exactly its wires off" );
			check.Equal( 0.0, CircuitTestRig.Number( b ), "the inputs went back to their defaults" );

			// A group whose token was undone makes a new one next time.
			tool.Link( a, "Out", b, "A", 2 );
			var secondToken = CircuitSystem.State().UndoTokens.TokenFor( Connection.Local.Id, 2 );
			check.True( secondToken.IsValid() && secondToken != token, "an undone group's next click makes a new token" );

			// Refusals.
			var posted = listener.Posted;
			tool.Link( listener, "Out", b, "A", 3 );
			check.Equal( posted, listener.Posted, "a component that isn't Circuit's" );
			var info = rig.Spawn( "sensor.object_info" );
			var c = rig.Spawn( "gate.negate" );
			tool.Link( a, "Out", info, "Object", 4 );
			check.True( info.WireInto( "Object" ) is null && listener.Posted == posted, "kinds that don't match: a number is no object" );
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
