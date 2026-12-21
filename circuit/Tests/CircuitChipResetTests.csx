/// <summary>Ordered Chip layout review, interrupted confirmation and two-sided reset.</summary>
public static class CircuitChipResetTests
{
	static CircuitChipRequest Request( CircuitChipComponent chip, string source ) => new()
	{
		Caller = Connection.Local,
		Target = chip,
		Bundle = new CircuitChipBundle { Source = source }.Pack()
	};

	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		var rate = policy.CompilesPerSecond;
		try
		{
			policy.CompilesPerSecond = 0;
			const string initial = "@inputs A B\n@outputs Out Other\nOut = A";
			const string reordered = "@inputs B A\n@outputs Other Out\nOut = A";
			const string preview = "circuit.refuse.chip_layout";
			var chip = rig.Chip( initial );
			var add = rig.Circuit.Spawn( "gate.add" );
			var after = rig.Circuit.Spawn( "gate.negate" );
			Ownable.Set( add.GameObject, Connection.Local );
			Ownable.Set( after.GameObject, Connection.Local );
			check.Equal( null, rig.Circuit.Wire( add, "Out", chip, "A" ), "input" );
			check.Equal( null, rig.Circuit.Wire( chip, "Out", after, "A" ), "output" );
			var input = chip.WireInto( "A" );
			var output = after.WireInto( "A" );
			var edit = Request( chip, reordered );
			check.Equal( preview, CircuitChipUploads.Upload( edit ).Reason, "slot reorder requires confirmation" );
			check.Equal( initial, chip.Source, "cancel preserves program" );
			check.Equal( "circuit.chip.refuse.errors", CircuitChipUploads.Upload( Request( chip, "X = nope()" ) ).Reason, "bad upload" );
			check.Equal( initial, chip.Source, "compile error preserves program" );
			var codeOnly = initial + " + 1";
			check.True( CircuitChipUploads.Upload( Request( chip, codeOnly ) ).Ok, "code-only update" );
			check.True( chip.WireInto( "A" ) == input && after.WireInto( "A" ) == output, "same wire objects survive" );
			check.Equal( "circuit.refuse.stale_preview", CircuitChipUploads.Upload( edit ).Reason, "stale source" );
			check.Equal( codeOnly, chip.Source, "preserve intervening program" );
			edit = Request( chip, reordered );
			check.Equal( preview, CircuitChipUploads.Upload( edit ).Reason, "preview again" );
			check.Equal( null, rig.Circuit.Wire( add, "Out", chip, "B" ), "second input" );
			check.True( !CircuitChipUploads.Upload( edit ).Ok, "intervening wire vetoes confirmation" );
			check.True( chip.Wires.Count == 2 && after.WireInto( "A" ) == output, "no partial reset" );
			edit = Request( chip, reordered );
			check.Equal( preview, CircuitChipUploads.Upload( edit ).Reason, "replacement review" );
			check.True( CircuitChipUploads.Upload( edit ).Ok, "confirm exact review" );
			check.True( chip.Wires.Count == 0 && after.Wires.Count == 0, "both directions cleared" );
			check.Equal( reordered, chip.Source, "installed" );
			chip.In2 = 7;
			check.Equal( 7.0, chip.Input( "A" ).Number, "slot two is now A" );
			check.Equal( preview, CircuitChipUploads.Upload( Request( chip, "@inputs C A\n@outputs Other Out\nOut = A" ) ).Reason, "unwired rename" );
			check.Equal( reordered, chip.Source, "declining rename preserves program" );
		}
		finally
		{
			policy.CompilesPerSecond = rate;
			rig.Dispose();
		}
		return check.Result();
	}
}
