/// <summary>Departed undo tokens share removal capacity without detaching live wires.</summary>
public static class CircuitDepartedBudgetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var state = CircuitSystem.State();
		var undo = state.UndoTokens;
		var queue = CircuitRemoval.Queue();
		if ( undo.Count != 0 || undo.TrackedObjects != 0 || queue.PendingCount != 0 )
			return "Departed-token test requires an empty undo registry and removal queue.";

		var caller = Connection.Local;
		if ( caller is null || !caller.IsHost ) return "Departed-token test requires a local host.";

		var first = Guid.NewGuid();
		var returning = Guid.NewGuid();
		var owners = CircuitOwners.State().Simulated;
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		var oldCap = policy.RemoveObjectsPerTick;
		var tokens = new List<GameObject>();
		try
		{
			policy.RemoveObjectsPerTick = 1;
			owners.Add( first );
			owners.Add( returning );
			var source = rig.Spawn( "gate.add" );
			var left = rig.Spawn( "gate.negate", new Vector3( 40, 0, 0 ) );
			var right = rig.Spawn( "gate.negate", new Vector3( 80, 0, 0 ) );
			var leftReason = rig.Wire( source, "Out", left, "A" );
			var rightReason = rig.Wire( source, "Out", right, "A" );
			check.Equal( null, leftReason, "wire to first owner's sink" );
			check.Equal( null, rightReason, "wire to returning owner's sink" );
			var leftWire = left.WireInto( "A" );
			var rightWire = right.WireInto( "A" );
			var localToken = undo.TokenFor( caller.Id, 0 );
			if ( leftWire is null || rightWire is null || !localToken.IsValid() )
			{
				check.True( false, "both live wires and the connected owner's original token exist" );
				return check.Result();
			}

			var localObject = localToken.GameObject;
			var scene = source.GameObject.Scene;
			for ( var i = 0; i < 2; i++ )
			{
				var departedToken = undo.Make( scene, first, i );
				var returningToken = undo.Make( scene, returning, i );
				tokens.Add( departedToken.GameObject );
				tokens.Add( returningToken.GameObject );
				departedToken.Record( left, "A", source, "Out" );
				returningToken.Record( right, "A", source, "Out" );
			}
			check.Equal( 5, undo.TrackedObjects, "four synthetic tokens and one connected token" );
			while ( state.Tick % 32 != 31 ) CircuitSystem.Step( 0 );
			check.True( tokens.All( ( GameObject root ) => Alive( root ) && undo.Knows( root ) ),
				"live undo tokens survive while both owners are connected" );

			var queuedRoot = rig.Object( "circuit_test_departed_budget" );
			check.Equal( 1, CircuitRemoval.Take( new[] { queuedRoot }, caller.Id, null, 0 ),
				"unrelated queued root competes for the same removal allowance" );
			var deadToken = undo.Make( scene, caller.Id, 101 ).GameObject;
			var roots = new List<GameObject>( tokens );
			roots.Add( queuedRoot );
			roots.Add( deadToken );
			owners.Remove( first );
			owners.Remove( returning );
			check.True( !CircuitOwners.Connected( first ) && !CircuitOwners.Connected( returning ),
				"both owners depart before the same prune step" );
			CircuitSystem.Step( 0, true );
			check.True( state.Removal.Skipped && Gone( roots ) == 0 && CircuitRemoval.IsPending( queuedRoot ),
				"scheduled departure cleanup and queued removal destroy nothing during catch-up" );

			var before = Gone( roots );
			CircuitSystem.Step( 0 );
			check.Equal( 1, Gone( roots ) - before,
				"first ordinary step shares its single removal slot across departed owners, the dead-token sweep, and the queue" );

			owners.Add( returning );
			var protectedRoots = new List<GameObject>();
			if ( Alive( tokens[1] ) ) protectedRoots.Add( tokens[1] );
			if ( Alive( tokens[3] ) ) protectedRoots.Add( tokens[3] );
			check.True( protectedRoots.Count > 0, "returning owner has a surviving undo token to protect" );

			var withinCap = true;
			for ( var i = 0; i < 96 && (Alive( tokens[0] ) || Alive( tokens[2] ) || Alive( queuedRoot )); i++ )
				withinCap &= StepWithinCap( roots );
			check.True( !Alive( tokens[0] ) && !Alive( tokens[2] ) && !Alive( queuedRoot ),
				"still-departed owner's tokens and queued root eventually retire" );
			check.True( protectedRoots.All( ( GameObject root ) => Alive( root ) && undo.Knows( root ) ),
				"reconnecting preserves every surviving token from that owner" );

			owners.Remove( returning );
			for ( var i = 0; i < 96 && Gone( roots ) != roots.Count; i++ )
				withinCap &= StepWithinCap( roots );
			check.True( withinCap, "no ordinary step retires more than the shared one-object cap" );
			check.Equal( roots.Count, Gone( roots ), "the final departure and dead-token sweep retire the remaining tokens" );
			check.Equal( 0, undo.CountOf( first ), "first owner leaves no token entries" );
			check.Equal( 0, undo.CountOf( returning ), "returning owner leaves no token entries after leaving again" );
			check.Equal( 0, queue.PendingCount, "shared removal queue drains" );
			check.True( Alive( localObject ) && undo.Knows( localObject ) && undo.TrackedObjects == 1,
				"the connected owner's original token remains the only tracked object" );
			check.True( left.WireInto( "A" ) == leftWire && leftWire.IsLive &&
				right.WireInto( "A" ) == rightWire && rightWire.IsLive,
				"both original live wire instances survive all token retirement" );
		}
		finally
		{
			owners.Remove( first );
			owners.Remove( returning );
			policy.RemoveObjectsPerTick = oldCap;
			CircuitRemoval.Flush();
			rig.Dispose();
		}

		return check.Result();
	}

	static bool Alive( GameObject root ) => root.IsValid() && !root.IsDestroyed;

	static int Gone( List<GameObject> roots ) =>
		roots.Count( ( GameObject root ) => !Alive( root ) );

	static bool StepWithinCap( List<GameObject> roots )
	{
		var before = Gone( roots );
		CircuitSystem.Step( 0 );
		return Gone( roots ) - before <= 1;
	}
}
