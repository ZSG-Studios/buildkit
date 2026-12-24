/// <summary>Chips left running while ChipReload.ps1 makes the engine reload scripts.</summary>
public static class CircuitChipReloadStage
{
	const string Source = "@persist Ticks\n@outputs Out\nevent tick() { Ticks++\nOut = Ticks }";
	const int Chips = 5;

	// A script's static class may only hold readonly fields, so what changes lives in one object.
	static readonly Kept kept = new();

	sealed class Kept
	{
		public CircuitChipTestRig Rig;
		public long Recovered;
		public readonly List<CircuitChipComponent> Chips = new();
		public readonly List<double> Seen = new();
		public readonly List<Guid> Owners = new();
	}

	public static string Start()
	{
		Stop();
		kept.Rig = new CircuitChipTestRig();
		for ( var i = 0; i < Chips; i++ ) kept.Chips.Add( kept.Rig.Chip( Source, Vector3.Forward * i * 32 ) );
		Remember();
		return kept.Chips.All( x => x.Running ) ? "pass" : "chips did not start: " + kept.Chips[0].Error;
	}

	// Call a few seconds after a reload: every chip must be running again and have counted on.
	public static string Check()
	{
		var problems = new List<string>();
		for ( var i = 0; i < kept.Chips.Count; i++ )
		{
			var chip = kept.Chips[i];
			var machine = CircuitChipSystem.Machine( chip );
			if ( machine is null ) { problems.Add( $"chip {i} has no program: {chip.Error}" ); continue; }
			if ( machine.Stale || machine.Runtime.Halted || !string.IsNullOrEmpty( chip.Error ) )
				problems.Add( $"chip {i} stopped: stale={machine.Stale} {chip.Error}" );
			var count = CircuitChipTestRig.Number( chip, "Ticks" );
			if ( !(count > kept.Seen[i]) ) problems.Add( $"chip {i} did not count on: {kept.Seen[i]} -> {count}" );
			if ( CircuitSystem.OwnerOf( chip ) != kept.Owners[i] ) problems.Add( $"chip {i} changed owner" );
		}

		if ( CircuitChipSystem.State().Recovered < kept.Recovered + kept.Chips.Count )
			problems.Add( "the reload was not noticed, so nothing was compiled again" );
		Remember();
		return problems.Count == 0 ? "pass" : string.Join( " | ", problems );
	}

	public static string Stop()
	{
		kept.Rig?.Dispose();
		kept.Rig = null;
		kept.Chips.Clear();
		return "pass";
	}

	static void Remember()
	{
		kept.Seen.Clear();
		kept.Owners.Clear();
		foreach ( var chip in kept.Chips )
		{
			kept.Seen.Add( CircuitChipTestRig.Number( chip, "Ticks" ) is var count && !double.IsNaN( count ) ? count : 0 );
			kept.Owners.Add( CircuitSystem.OwnerOf( chip ) );
		}
		kept.Recovered = CircuitChipSystem.State().Recovered;
	}
}
