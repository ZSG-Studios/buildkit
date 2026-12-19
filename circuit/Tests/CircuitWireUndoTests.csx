/// <summary>
/// The wire-undo tokens: trimming a player's oldest past MaxWireUndosPerPlayer leaves their wires;
/// a token destroyed some other way (trim, scene work) leaves its wires; the budgeted sweep clears
/// tokens whose wires are all dead; and a departed player's tokens go, wires staying.
/// </summary>
public static class CircuitWireUndoTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		try
		{
			var undo = CircuitSystem.State().UndoTokens;
			policy.MaxWireUndosPerPlayer = 1;
			var a = rig.Spawn( "gate.add", new Vector3( 0, 1000, 0 ) );
			var b = rig.Spawn( "gate.negate", new Vector3( 30, 1000, 0 ) );
			var c = rig.Spawn( "gate.negate", new Vector3( 60, 1000, 0 ) );

			// The local player's plain-group token (host wires share it).
			check.True( rig.Wire( a, "Out", b, "A" ) is null, "first wire" );
			var plain = undo.TokenFor( Connection.Local.Id, 0 );
			check.True( plain.IsValid(), "the plain group has its token" );
			rig.Run( 1, 0 );

			// Making another token trims the player's oldest past the cap: the plain token goes,
			// its wire stays.
			var kept = undo.Make( a.GameObject.Scene, Connection.Local.Id, 42 );
			check.True( undo.CountOf( Connection.Local.Id ) <= policy.MaxWireUndosPerPlayer, "the player holds at most MaxWireUndosPerPlayer tokens" );
			check.True( !plain.IsValid() || plain.GameObject.IsDestroyed, "the oldest token was trimmed" );
			check.True( b.WireInto( "A" ) is not null && b.WireInto( "A" ).IsLive, "a trimmed token's wire stays" );

			// Destroying a token outright leaves its wires too.
			kept.GameObject.DestroyImmediate();
			check.True( undo.TokenFor( Connection.Local.Id, 42 ) is null, "the group has no token now" );
			check.True( b.WireInto( "A" ) is not null, "a destroyed token leaves its wires" );

			// The sweep destroys tokens whose wires are all dead, a few a step.
			check.True( CircuitWiring.Unlink( Connection.Local, b, "A" ) is null, "unwired" );
			rig.Run( 2, 0 );
			check.Equal( 0, undo.CountOf( Connection.Local.Id ), "tokens whose wires are all dead are swept" );
			check.Equal( 0, undo.Count, "nothing left over" );

			// A player nobody knows (left, or never was) has their tokens pruned, wires staying.
			var stranger = undo.Make( a.GameObject.Scene, new Guid( "00000000-0000-0000-0000-00000000feed" ), 7 );
			stranger.Record( c, "A", a, "Out" );
			rig.Wire( a, "Out", c, "A" );
			var waited = 0;
			while ( stranger.IsValid() && !stranger.GameObject.IsDestroyed && waited < 40 )
			{
				CircuitSystem.Step( 0 );
				waited++;
			}

			check.True( !stranger.IsValid() || stranger.GameObject.IsDestroyed, "a departed player's token is pruned within a step or two" );
			check.True( c.WireInto( "A" ) is not null && c.WireInto( "A" ).IsLive, "and their wires stay" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
