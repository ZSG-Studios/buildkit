/// <summary>
/// Chips are saved and duplicated with their program: a clone (as saves, duplicators and
/// Blueprint pastes make) carries the source, includes and ports, recompiles on load, starts
/// fresh with duped() true and @persist values reset, keeps its wires, and runs on its own. A
/// chip whose owner is already at the chip limit doesn't start.
/// </summary>
public static class CircuitChipSaveTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		try
		{
			var root = rig.Circuit.Object( "circuit_test_chip_contraption", new Vector3( -1500, 1500, 2400 ) );
			var chip = rig.Chip( "@inputs A\n@outputs Out Duped\n@persist Runs\n#include \"lib\"\nRuns++\nDuped = duped()\nOut = twice(A) + Runs * 0", root.WorldPosition );
			var bundle = new CircuitChipBundle { Source = chip.Source };
			bundle.Includes["lib"] = "function number twice(X) { return X * 2 }";
			CircuitChipSystem.Program( chip, bundle, CircuitChipCompiler.Compile( bundle ) );
			chip.GameObject.SetParent( root );
			var reader = rig.Circuit.Spawn( "gate.negate" );
			reader.GameObject.SetParent( root );
			rig.Circuit.Wire( chip, "Out", reader, "A" );
			rig.Circuit.Feed( chip, "A", 3.0 );
			rig.Run( 1 );
			check.Equal( -6.0, CircuitTestRig.Number( reader ), "the original runs" );
			check.Equal( 0.0, CircuitTestRig.Number( chip, "Duped" ), "the original isn't duped" );

			var copy = rig.Circuit.Keep( root.Clone() );
			CircuitSystem.Step( 0 );
			var copyChip = copy.Components.Get<CircuitChipComponent>( FindMode.EverythingInDescendants );
			var copyReader = copy.Components.GetAll<CircuitComponent>( FindMode.EverythingInDescendants ).FirstOrDefault( x => x is CircuitNegateGate );
			check.True( copyChip is not null && copyChip != chip, "the chip is copied" );
			check.Equal( chip.Source, copyChip?.Source, "with its source" );
			check.Equal( 1, copyChip?.Includes.Count ?? 0, "and includes" );
			check.Equal( chip.PortSpec, copyChip?.PortSpec, "and ports" );
			check.True( copyChip?.Running == true, "the copy compiled and runs: " + copyChip?.Error );
			check.Equal( 1.0, copyChip is null ? -1 : CircuitTestRig.Number( copyChip, "Duped" ), "duped() is true in the copy" );
			check.Equal( 1.0, copyChip is null ? -1 : CircuitChipTestRig.Number( copyChip, "Runs" ), "the copy starts its own persists" );
			check.True( copyReader?.WireInto( "A" )?.Source == copyChip, "the wire is copied" );

			rig.Circuit.Feed( copyChip, "A", 5.0 );
			rig.Run( 1 );
			check.Equal( -10.0, CircuitTestRig.Number( copyReader ), "the copy runs on its own" );
			check.Equal( -6.0, CircuitTestRig.Number( reader ), "without touching the original" );

			policy.MaxChipsPerPlayer = CircuitChipSystem.RunningOf( Connection.Local );
			var overChip = rig.Chip( "@persist R", root.WorldPosition );
			check.True( !overChip.Running && overChip.Error.Contains( "Too many chips" ), "a chip loaded over the owner's limit doesn't start: " + overChip.Error );
			CircuitChipSystem.Program( overChip, new CircuitChipBundle { Source = "@persist S" }, CircuitChipCompiler.Compile( "@persist S" ) );
			check.True( !overChip.Running && overChip.Error.Contains( "Too many chips" ), "a new program doesn't start it while still over the limit: " + overChip.Error );
			check.Equal( "@persist S", overChip.Source, "though the program is stored" );
			policy.Reset();
			CircuitChipSystem.Restart( overChip );
			check.True( overChip.Running, "under the limit it starts" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
