/// <summary>
/// A chip wired to a Circuit gate goes through Blueprint: copied, sent back through a chunked upload
/// and pasted. The pasted chip keeps its source and includes, recompiles, re-declares its ports, keeps
/// its wire (pointing at the pasted gate), starts fresh with duped() true, and runs on its own. A chip
/// pasted while its owner is at the chip limit doesn't start.
/// </summary>
public static class BuildkitBlueprintChipTests
{
	const string Source = "@name Doubler\n@inputs A\n@outputs Out Duped\n@persist Runs\n#include \"lib\"\nRuns++\nDuped = duped()\nOut = twice(A)";

	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -4 );
		try
		{
			var bundle = new CircuitChipBundle { Source = Source };
			bundle.Includes["lib"] = "function number twice(X) { return X * 2 }";
			var chip = rig.Chip( bundle, Vector3.Zero, "bk_chip" );
			var reader = rig.Circuit( "gate.negate", new Vector3( 60f, 0f, 0f ), "bk_reader" );
			check.True( chip.Running, "the chip runs: " + chip.Error );
			check.Equal( null, rig.Wire( chip, "Out", reader, "A" ), "the chip wires into the gate" );
			BuildkitRig.Feed( chip, "A", CircuitValue.Of( 3.0 ) );
			CircuitSystem.Step( 0.02f );
			check.Equal( -6.0, BuildkitRig.Number( reader ), "the original runs" );
			check.Equal( 0.0, BuildkitRig.Number( chip, "Duped" ), "the original isn't duped" );

			var text = rig.Copy( chip.GameObject );
			check.True( text is not null, "the chip contraption copies: " + rig.LastReason );
			check.Equal( 2, rig.LastCount, "with both props" );
			if ( text is null ) return check.Result();

			// Back through an upload in small chunks, so the source crosses chunk edges.
			BlueprintPolicy.Current().ChunkChars = 512;
			check.True( text.Length > 1024, "the blueprint spans several chunks" );
			check.Equal( null, rig.Upload( text, 512 ), "the blueprint uploads" );

			var roots = rig.Paste( new Vector3( 0f, 0f, 400f ) );
			check.Equal( 2, roots.Count, "the paste brings both props: " + rig.LastReason );
			var copyChip = BuildkitRig.CircuitOn( roots, "bk_chip" ) as CircuitChipComponent;
			var copyReader = BuildkitRig.CircuitOn( roots, "bk_reader" );
			check.True( copyChip is not null && copyChip != chip, "the chip is pasted" );
			check.True( copyReader is not null && copyReader != reader, "the gate is pasted" );
			if ( copyChip is null || copyReader is null ) return check.Result();

			check.Equal( Source, copyChip.Source, "the source survives" );
			check.Equal( 1, copyChip.Includes.Count, "the include survives" );
			check.Equal( chip.PortSpec, copyChip.PortSpec, "the port spec survives" );
			check.True( copyChip.Running, "the pasted chip recompiled and runs: " + copyChip.Error );
			check.True( copyChip.Ports.FindInput( "A" ) is not null && copyChip.Ports.FindOutput( "Out" ) is not null && copyChip.Ports.FindOutput( "Duped" ) is not null, "its ports are declared again" );
			check.Equal( 1.0, BuildkitRig.Number( copyChip, "Duped" ), "duped() is true in the paste" );
			check.True( copyChip.Owner == rig.Caller, "the pasted chip belongs to the paster" );

			var wire = copyReader.WireInto( "A" );
			check.True( wire is not null && wire.Source == copyChip, "the wire reads the pasted chip, not the original" );
			check.True( wire?.IsLive == true && wire.Format == 1 && wire.Link is null, "the pasted wire is live data on the pasted gate" );

			BuildkitRig.Feed( copyChip, "A", CircuitValue.Of( 5.0 ) );
			CircuitSystem.Step( 0.02f );
			check.Equal( -10.0, BuildkitRig.Number( copyReader ), "the pasted chip runs its program into the pasted gate" );
			check.Equal( -6.0, BuildkitRig.Number( reader ), "without touching the original" );
			BuildkitRig.Feed( chip, "A", CircuitValue.Of( 1.0 ) );
			CircuitSystem.Step( 0.02f );
			check.Equal( -2.0, BuildkitRig.Number( reader ), "the original still runs" );
			check.Equal( -10.0, BuildkitRig.Number( copyReader ), "without touching the paste" );

			// At the owner's chip limit a pasted chip is stored but doesn't start.
			CircuitChipPolicy.Current().MaxChipsPerPlayer = CircuitChipSystem.RunningOf( rig.Caller );
			var over = rig.Paste( new Vector3( 0f, 200f, 400f ) );
			var overChip = BuildkitRig.CircuitOn( over, "bk_chip" ) as CircuitChipComponent;
			check.True( overChip is not null, "the paste itself is allowed" );
			check.True( overChip is not null && !overChip.Running && overChip.Error.Contains( "Too many chips" ), "a chip pasted over the limit doesn't start: " + overChip?.Error );
			check.Equal( Source, overChip?.Source, "though it keeps its program" );
		}
		finally
		{
			rig.Clean();
		}

		return check.Result();
	}
}
