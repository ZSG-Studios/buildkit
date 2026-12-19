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
			check.Equal( 0, undo.DepartedCount, "the prune emptied the departed list" );

			// The sweep's rotation is capped at SweepVisits tokens a call: past it, tokens wait for
			// later steps, so one call's walk (each token an AllDead pass over its records, each
			// record a linear WireInto) is bounded whatever the token count. Two players at 200
			// tokens each (400 listed, none holding a wire, so all dead) are not drained in one call.
			check.True( CircuitWiring.Unlink( Connection.Local, c, "A" ) is null, "unwired the stranger block's wire" );
			rig.Run( 2, 0 );
			check.Equal( 0, undo.Count, "the wire's own token is swept too, leaving none" );
			policy.MaxWireUndosPerPlayer = 200;
			var playerA = new Guid( "00000000-0000-0000-0000-00000000a001" );
			var playerB = new Guid( "00000000-0000-0000-0000-00000000b002" );
			for ( var i = 0; i < 200; i++ )
			{
				undo.Make( a.GameObject.Scene, playerA, i );
				undo.Make( a.GameObject.Scene, playerB, 1000 + i );
			}

			check.Equal( 400, undo.Count, "400 tokens listed" );
			check.Equal( CircuitWireUndo.SweepVisits, undo.Sweep( int.MaxValue ), "one sweep destroys at most SweepVisits dead tokens" );
			check.Equal( 400 - CircuitWireUndo.SweepVisits, undo.Count, "the rest keep their place and wait for a later step" );
			check.Equal( 400 - CircuitWireUndo.SweepVisits, undo.Sweep( int.MaxValue ), "the next sweep takes the rest" );
			check.Equal( 0, undo.Count, "nothing left over" );
			check.Equal( 0, undo.TrackedObjects, "the by-object map is empty too" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
