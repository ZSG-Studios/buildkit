/// <summary>
/// Chip's per-player limits count by the owner id Circuit keys a chip under, not by a live
/// Connection: a simulated owner's (or a departed player's) chips and holograms count under their
/// own id, MaxChipsPerPlayer and MaxHologramsPerPlayer hold for them, and they don't touch the
/// local player's counts.
/// </summary>
public static class CircuitChipOwnerLimitTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		var owner = Guid.NewGuid();
		try
		{
			policy.Reset();
			var source = "if (first()) { holoCreate(1)\nholoCreate(2) }";
			var mineBefore = CircuitChipSystem.HologramsOf( Connection.Local );
			var runningBefore = CircuitSystem.RunningBy( Connection.Local.Id );

			policy.MaxChipsPerPlayer = 2;
			var a = rig.ChipFor( owner, source, new Vector3( 0, 0, 4200 ) );
			var b = rig.ChipFor( owner, source, new Vector3( 30, 0, 4200 ) );
			var c = rig.ChipFor( owner, "@persist N", new Vector3( 60, 0, 4200 ) );
			check.True( CircuitChipSystem.Machine( a ) is not null && CircuitChipSystem.Machine( b ) is not null, "the first two run" );
			check.True( CircuitChipSystem.Machine( c ) is null, "the third doesn't: MaxChipsPerPlayer holds for a simulated owner" );
			check.True( (c.Error ?? "").Contains( "Too many chips" ), "it says why" );
			check.Equal( 2, CircuitSystem.RunningBy( owner ), "two running under the owner's id" );
			check.Equal( 3, CircuitSystem.ChipsBy( owner ), "three placed" );
			check.Equal( owner, CircuitChipSystem.Machine( a ).Owner, "a chip's time is charged to its owner id" );
			check.Equal( owner, CircuitChipTestRig.Runtime( a ).OwnerId, "and its runtime knows it" );
			check.True( CircuitChipTestRig.Runtime( a ).Owner is null, "while no real player owns it" );

			check.Equal( 4, CircuitChipSystem.HologramsOf( owner ), "their holograms count under the owner id" );
			check.Equal( mineBefore, CircuitChipSystem.HologramsOf( Connection.Local ), "not under the local player" );
			check.Equal( runningBefore, CircuitSystem.RunningBy( Connection.Local.Id ), "nor do their chips" );

			policy.MaxHologramsPerPlayer = 5;
			var holograms = CircuitChipTestRig.Runtime( a ).Holograms;
			check.Equal( 1, holograms.Remaining(), "the per-player hologram cap counts the owner's other chip" );
			check.True( holograms.Create( 3, Vector3.Zero, Vector3.One, Angles.Zero, Color.White, "" ) is not null, "one more fits" );
			check.Equal( "player", holograms.CantCreate(), "and then the player cap refuses" );

			var mine = rig.Chip( "@persist N", new Vector3( 90, 0, 4200 ) );
			check.True( CircuitChipSystem.Machine( mine ) is not null, "the local player's chips aren't held by the simulated owner's cap" );

			a.GameObject.Enabled = false;
			check.Equal( 2, CircuitChipSystem.HologramsOf( owner ), "a removed chip's holograms leave the owner's count at once" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
			CircuitOwners.Clear();
		}

		return check.Result();
	}
}
