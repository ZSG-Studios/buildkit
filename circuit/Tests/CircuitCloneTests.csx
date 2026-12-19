/// <summary>
/// Wires are saved properties: cloning a contraption (as duplicators and saves do) keeps its
/// wires, pointing at the copies, and the copy runs on its own.
/// </summary>
public static class CircuitCloneTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var root = rig.Object( "circuit_test_contraption" );
			var source = rig.Spawn( "gate.add" );
			var target = rig.Spawn( "gate.negate" );
			source.GameObject.SetParent( root );
			target.GameObject.SetParent( root );
			rig.Wire( source, "Out", target, "A" );
			rig.Feed( source, "A", 6.0 );

			var copy = rig.Keep( root.Clone() );
			CircuitSystem.Step( 0 );
			var copies = copy.Components.GetAll<CircuitComponent>( FindMode.EverythingInDescendants ).ToList();
			var copySource = copies.FirstOrDefault( x => x is CircuitAddGate );
			var copyTarget = copies.FirstOrDefault( x => x is CircuitNegateGate );
			check.True( copySource is not null && copyTarget is not null, "both components copied" );

			var wire = copyTarget?.WireInto( "A" );
			check.True( wire is not null, "the wire is copied" );
			check.True( wire?.Source == copySource, "the copied wire reads the copied source" );
			check.Equal( 1, wire?.Format ?? 0, "the copied wire is still data (format 1)" );
			check.True( wire?.Link is null, "and keeps no link of its own" );
			check.Equal( "gate.negate", copyTarget?.CatalogId, "catalogue id is saved" );
			check.Equal( 0.0, copyTarget is null ? -1 : CircuitTestRig.Number( copyTarget ), "values aren't saved: the copy settles from its own unwired inputs" );

			rig.Feed( copySource, "A", 1.0 );
			check.Equal( -1.0, CircuitTestRig.Number( copyTarget ), "the copy runs" );
			check.Equal( -6.0, CircuitTestRig.Number( target ), "without touching the original" );
			rig.Feed( source, "A", 2.0 );
			check.Equal( -2.0, CircuitTestRig.Number( target ), "the original still runs" );
			check.Equal( -1.0, CircuitTestRig.Number( copyTarget ), "without touching the copy" );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}
}
