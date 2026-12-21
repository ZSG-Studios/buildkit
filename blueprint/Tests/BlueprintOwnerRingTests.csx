//
// Generated from shared/addon-tests/OwnerRingTests.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Test-only: lives in Blueprint's Tests folder, which is never published.
//

/// <summary>
/// BlueprintOwnerRing: with 64 owners and 3 turns per step every owner is served within
/// ceil(64 / 3) steps and the turns stay even; each step resumes after the last owner served;
/// removing owners (the next one included) keeps everyone else's order.
/// </summary>
public static class BlueprintOwnerRingTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var ring = new BlueprintOwnerRing();
		var ids = new List<Guid>();
		for ( var i = 0; i < 64; i++ ) ids.Add( Guid.NewGuid() );

		check.Equal( Guid.Empty, ring.At( 0 ), "an empty ring has no next owner" );
		foreach ( var id in ids ) check.True( ring.Add( id ), "an owner joins" );
		check.True( !ring.Add( ids[0] ), "an owner joins once" );
		check.Equal( 64, ring.Count, "64 owners" );

		// 3 turns per step.
		var served = new Dictionary<Guid, int>();
		var firstStep = new Dictionary<Guid, int>();
		var steps = 0;
		while ( firstStep.Count < 64 && steps < 100 )
		{
			steps++;
			Step( ring, 3, served, firstStep, steps );
		}
		check.Equal( 22, steps, "every owner served within ceil(64 / 3) = 22 steps" );
		foreach ( var id in ids )
		{
			if ( firstStep.TryGetValue( id, out var at ) ) check.True( at <= 22, "first service in time" );
		}

		// Count-exact: 64 steps of 3 turns gives every owner exactly 3 more.
		served.Clear();
		for ( var s = 0; s < 64; s++ ) Step( ring, 3, served, firstStep, 0 );
		var even = ids.All( id => served.TryGetValue( id, out var n ) && n == 3 );
		check.True( even, "64 steps of 3 turns serve each owner exactly 3 times" );

		// Order survives removals.
		ring.Clear();
		check.Equal( 0, ring.Count, "Clear empties the ring" );
		var a = ids[0];
		var b = ids[1];
		var c = ids[2];
		var d = ids[3];
		var e = ids[4];
		foreach ( var id in new[] { a, b, c, d, e } ) ring.Add( id );
		check.Equal( a, ring.At( 0 ), "a new ring starts with the first" );
		ring.Served( b );
		check.Equal( c, ring.At( 0 ), "the round resumes after the last owner served" );
		check.Equal( b, ring.At( 4 ), "and ends with it" );
		check.True( ring.Remove( c ), "the next owner leaves" );
		check.Equal( d, ring.At( 0 ), "the one after it is next" );
		check.True( ring.Remove( a ), "an owner before the start leaves" );
		check.Equal( d, ring.At( 0 ), "the next owner stays next" );
		check.Equal( "d,e,b", Names( ring, a, b, c, d, e ), "the rest keep their order" );
		check.True( !ring.Remove( a ), "an owner leaves once" );
		ring.Served( e );
		check.Equal( b, ring.At( 0 ), "wraps round" );
		check.True( ring.Remove( b ), "the last owner in the list leaves while next" );
		check.Equal( d, ring.At( 0 ), "the round wraps to the first" );
		check.True( ring.Contains( d ) && !ring.Contains( b ), "Contains follows the ring" );
		ring.Served( Guid.NewGuid() );
		check.Equal( d, ring.At( 0 ), "serving an owner not in the ring changes nothing" );
		ring.Clear();
		check.True( ring.Count == 0 && ring.At( 0 ) == Guid.Empty, "the ring ends empty" );
		ring.Add( a );
		ring.Add( b );
		ring.Served( a );
		ring.Add( c );
		check.Equal( "b,a,c", Names( ring, a, b, c, d, e ), "joining never cuts in front of a waiting owner" );
		ring.Served( b );
		ring.Remove( b );
		ring.Add( b );
		check.Equal( "a,c,b", Names( ring, a, b, c, d, e ), "rejoining cannot postpone the next turn" );
		return check.Result();
	}

	static void Step( BlueprintOwnerRing ring, int turns, Dictionary<Guid, int> served, Dictionary<Guid, int> firstStep, int step )
	{
		for ( var t = 0; t < turns && ring.Count > 0; t++ )
		{
			var owner = ring.At( 0 );
			served[owner] = served.TryGetValue( owner, out var n ) ? n + 1 : 1;
			if ( step > 0 && !firstStep.ContainsKey( owner ) ) firstStep[owner] = step;
			ring.Served( owner );
		}
	}

	static string Names( BlueprintOwnerRing ring, Guid a, Guid b, Guid c, Guid d, Guid e )
	{
		var names = new List<string>();
		for ( var i = 0; i < ring.Count; i++ )
		{
			var id = ring.At( i );
			names.Add( id == a ? "a" : id == b ? "b" : id == c ? "c" : id == d ? "d" : id == e ? "e" : "?" );
		}
		return string.Join( ",", names );
	}
}
