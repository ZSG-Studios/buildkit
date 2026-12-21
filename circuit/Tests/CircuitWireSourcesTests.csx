/// <summary>
/// The synced <see cref="CircuitComponent.WireSources"/>: it lists each distinct live source's
/// object id after a wire, stays one id for several wires from the same source, empties on unwire
/// and prune, and is what the client drawer resolves through <see cref="CircuitWireRegistry"/>.
/// </summary>
public static class CircuitWireSourcesTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var a = rig.Spawn( "gate.add", new Vector3( 0, 1600, 0 ) );
			var b = rig.Spawn( "gate.add", new Vector3( 30, 1600, 0 ) );

			check.Equal( "", b.WireSources ?? "", "an unwired component lists no sources" );

			check.True( rig.Wire( a, "Out", b, "A" ) is null, "wired" );
			check.Equal( a.GameObject.Id.ToString(), b.WireSources, "the source's object id is listed after wiring" );

			// Several wires from the same source: still one id (distinct).
			check.True( rig.Wire( a, "Out", b, "B" ) is null, "a second wire from the same source" );
			check.Equal( a.GameObject.Id.ToString(), b.WireSources, "still one id: distinct sources only" );

			// A second source joins the list.
			var c = rig.Spawn( "gate.add", new Vector3( 60, 1600, 0 ) );
			check.True( rig.Wire( c, "Out", b, "A" ) is null, "a wire from another source replaces the first input's wire" );
			var listed = (b.WireSources ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries );
			check.Equal( 2, listed.Length, "both sources are listed" );
			check.True( listed.Contains( a.GameObject.Id.ToString() ) && listed.Contains( c.GameObject.Id.ToString() ), "and they are the right ones" );

			// The registry resolves them from this machine (the drawer's lookup).
			check.True( CircuitWireRegistry.Find( new Guid( listed[0] ) ).IsValid(), "the registry resolves a listed id" );
			check.True( CircuitWireRegistry.Find( Guid.NewGuid() ) is null, "an unknown id is a miss, never cached" );

			// Unwiring empties the list when the last wire goes.
			check.True( CircuitWiring.Unlink( Connection.Local, b, "A" ) is null, "unwired" );
			check.True( CircuitWiring.Unlink( Connection.Local, b, "B" ) is null, "and again" );
			check.Equal( "", b.WireSources ?? "", "no sources after unwiring" );

			// A dead source stops being listed once the sweep prunes the wire.
			check.True( rig.Wire( a, "Out", b, "A" ) is null, "wired again" );
			check.Equal( a.GameObject.Id.ToString(), b.WireSources, "listed" );
			a.GameObject.Destroy();
			CircuitSystem.Step( 0 );
			CircuitSystem.Step( 0 );
			check.Equal( "", b.WireSources ?? "", "a destroyed source's id is pruned from the list" );

			check.Equal( "", b.WirePaints ?? "", "pruning clears painted sources" );

			// The registry is a host of this machine's components; emptying it is test-only.
			check.True( CircuitWireRegistry.State().Objects.Count >= 1, "components register on this machine" );
		}
		finally
		{
			CircuitWireRegistry.Clear();
			rig.Dispose();
		}

		return check.Result();
	}
}
