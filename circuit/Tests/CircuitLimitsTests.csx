/// <summary>
/// Per-player limits from CircuitPolicy: the one-second rate window, the owned-component count,
/// and the spawn and wire checks the host hooks run before acting.
/// </summary>
public static class CircuitLimitsTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var policy = CircuitPolicy.Current();
		var maxComponents = policy.MaxComponentsPerPlayer;
		var spawnRate = policy.SpawnsPerSecond;
		var linkRate = policy.LinksPerSecond;
		try
		{
			// Reset puts every limit back, the component caps included (on a separate object, so the
			// limits in force are left alone).
			var settings = new CircuitPolicySettings();
			var defaults = new CircuitPolicySettings();
			var caps = settings.Components;
			settings.MaxEvaluationsPerTick = 1;
			settings.MaxWorkPerTick = 2;
			settings.MaxWiresPerComponent = 3;
			settings.ReadoutEveryTicks = 4;
			settings.MaxComponentsPerPlayer = 5;
			settings.SpawnsPerSecond = 6;
			settings.LinksPerSecond = 7;
			caps.MaxAcceleration = 8;
			caps.MaxRange = 9;
			caps.MinMass = 10;
			caps.MaxMass = 11;
			caps.MaxHoverSpeed = 12;
			caps.MaxCameraDistance = 13;
			caps.SoundsPerSecond = 14;
			caps.SoundsPerPlayerPerSecond = 15;
			caps.FinderScansPerSecond = 16;
			settings.Reset();
			check.True( settings.MaxEvaluationsPerTick == defaults.MaxEvaluationsPerTick && settings.MaxWorkPerTick == defaults.MaxWorkPerTick
				&& settings.MaxWiresPerComponent == defaults.MaxWiresPerComponent && settings.ReadoutEveryTicks == defaults.ReadoutEveryTicks
				&& settings.MaxComponentsPerPlayer == defaults.MaxComponentsPerPlayer && settings.SpawnsPerSecond == defaults.SpawnsPerSecond
				&& settings.LinksPerSecond == defaults.LinksPerSecond, "reset restores the policy's limits" );
			var fresh = defaults.Components;
			check.True( settings.Components == caps, "reset keeps the caps object (change the values, not the object)" );
			check.True( caps.MaxAcceleration == fresh.MaxAcceleration && caps.MaxRange == fresh.MaxRange && caps.MinMass == fresh.MinMass
				&& caps.MaxMass == fresh.MaxMass && caps.MaxHoverSpeed == fresh.MaxHoverSpeed && caps.MaxCameraDistance == fresh.MaxCameraDistance
				&& caps.SoundsPerSecond == fresh.SoundsPerSecond && caps.SoundsPerPlayerPerSecond == fresh.SoundsPerPlayerPerSecond
				&& caps.FinderScansPerSecond == fresh.FinderScansPerSecond, "and the component caps" );
			settings.Components = null;
			settings.Reset();
			check.True( settings.Components is not null, "a missing caps object is replaced" );

			// The window.
			var rate = new CircuitRateLimit();
			var who = Guid.NewGuid();
			check.True( rate.TryUse( who, 10, 2 ), "first fits" );
			check.True( rate.TryUse( who, 10.5, 2 ), "second fits" );
			check.True( !rate.TryUse( who, 10.9, 2 ), "third in the same second doesn't" );
			check.Equal( 2, rate.Count( who ), "a refused use isn't recorded" );
			check.True( rate.TryUse( who, 11, 2 ), "a second later the first has expired" );
			check.True( rate.TryUse( Guid.NewGuid(), 10.9, 2 ), "other players have their own window" );
			check.True( rate.TryUse( who, 5, 2 ), "times from a later clock (a map change) are dropped" );
			check.True( rate.TryUse( who, 5, 0 ) && rate.TryUse( who, 5, -1 ), "0 or less is no limit" );
			rate.Clear();
			check.Equal( 0, rate.Count( who ), "clear forgets" );

			// Players whose actions have all left the window are forgotten.
			var gone = Guid.NewGuid();
			rate.TryUse( gone, 20, 5 );
			rate.TryUse( who, 20.5, 5 );
			check.Equal( 2, rate.Players, "two players on record" );
			rate.TryUse( who, 21.2, 5 );
			check.Equal( 1, rate.Players, "a player whose actions all expired is forgotten a window later" );
			check.Equal( 2, rate.Count( who ), "while the others keep theirs" );
			check.Equal( 1, rate.Prune( 30 ), "pruning later forgets the rest" );
			check.Equal( 0, rate.Players, "so nobody is left" );

			// One reset clears every Circuit rate, the chip compiles included.
			check.True( CircuitChipUploads.Compiles() == CircuitLimits.Compiles(), "the chip tool uses Circuit's compile window" );
			CircuitLimits.Compiles().TryUse( who, 40, 5 );
			CircuitLimits.Sounds().TryUse( who, 40, 5 );
			CircuitLimits.Reset();
			check.Equal( 0, CircuitLimits.Compiles().Players + CircuitLimits.Sounds().Players, "reset clears compiles and sounds" );

			// Owned components.
			var owned = CircuitLimits.Owned( Connection.Local );
			var mine = rig.Spawn( "gate.add" );
			check.Equal( owned, CircuitLimits.Owned( Connection.Local ), "an unowned component doesn't count" );
			Ownable.Set( mine.GameObject, Connection.Local );
			check.Equal( owned + 1, CircuitLimits.Owned( Connection.Local ), "an owned one does" );
			check.Equal( 0, CircuitLimits.Owned( null ), "nobody owns nothing" );

			// The spawn check.
			CircuitLimits.Reset();
			policy.SpawnsPerSecond = 0;
			policy.MaxComponentsPerPlayer = owned + 1;
			check.Equal( "circuit.refuse.component_limit", CircuitLimits.CheckSpawn( Connection.Local ), "at the component limit" );
			policy.MaxComponentsPerPlayer = owned + 2;
			check.True( CircuitLimits.CheckSpawn( Connection.Local ) is null, "under it" );
			policy.MaxComponentsPerPlayer = 0;
			check.True( CircuitLimits.CheckSpawn( Connection.Local ) is null, "0 is no limit" );
			check.Equal( "circuit.refuse.unavailable", CircuitLimits.CheckSpawn( null ), "needs a player" );

			policy.SpawnsPerSecond = 2;
			check.True( CircuitLimits.CheckSpawn( Connection.Local ) is null, "first spawn this second" );
			check.True( CircuitLimits.CheckSpawn( Connection.Local ) is null, "second" );
			check.Equal( "circuit.refuse.too_fast", CircuitLimits.CheckSpawn( Connection.Local ), "third is too fast" );

			// The hooks refuse before acting.
			var surface = new Transform( new Vector3( 0, 0, 300 ), Rotation.LookAt( Vector3.Up ) );
			var refused = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = "gate.add", Surface = surface } );
			check.Equal( "circuit.refuse.too_fast", refused.Reason, "the spawn hook checks the rate" );
			check.True( refused.Object is null, "and makes nothing" );

			CircuitLimits.Reset();
			policy.LinksPerSecond = 1;
			var a = rig.Spawn( "gate.add" );
			var b = rig.Spawn( "gate.negate" );
			var link = CircuitHost.Hooks().Link( new CircuitLinkRequest { Caller = Connection.Local, Source = a, Output = "Out", Target = b, Input = "A" } );
			check.True( link.Ok, "first wire this second" );
			var fast = CircuitHost.Hooks().Link( new CircuitLinkRequest { Caller = Connection.Local, Source = a, Output = "Out", Target = b, Input = "A" } );
			check.Equal( "circuit.refuse.too_fast", fast.Reason, "the link hook checks the rate" );
			check.True( b.WireInto( "A" )?.Source == a && b.Wires.Count == 1, "the refused wire changed nothing" );
			check.True( link.New && link.Object.IsValid(), "a first wire of a click group makes the group's undo token" );
			check.Equal( "circuit.refuse.unavailable", CircuitLimits.CheckLink( null ), "a wire needs a player" );
			check.True( rig.Wire( a, "Out", b, "A" ) is null, "host code calling CircuitWiring directly isn't rate limited" );

			// Unwiring an input with no wire is refused without using up a wire.
			CircuitLimits.Reset();
			var bare = rig.Spawn( "gate.negate" );
			check.Equal( "circuit.refuse.no_wire", CircuitLimits.Unlink( Connection.Local, bare, "A" ), "nothing to unwire" );
			check.Equal( 0, CircuitLimits.Links().Count( Connection.Local.Id ), "and the refusal used no wire" );
			check.True( CircuitLimits.Unlink( Connection.Local, b, "A" ) is null, "so a real unwire still fits this second" );
			check.Equal( "circuit.refuse.unavailable", CircuitLimits.Unlink( null, bare, "A" ), "an unwire needs a player" );

			// Components nobody owns (their owner has left) share one sound window.
			CircuitLimits.Reset();
			var orphanA = rig.Spawn( "gate.add" );
			var orphanB = rig.Spawn( "gate.negate" );
			var shared = policy.Components.SoundsPerPlayerPerSecond;
			for ( var i = 0; i < shared; i++ ) CircuitLimits.CheckSound( i % 2 == 0 ? orphanA : orphanB, 50 );
			check.True( !CircuitLimits.CheckSound( orphanA, 50.5 ) && !CircuitLimits.CheckSound( orphanB, 50.5 ), "orphaned components share one player's sound rate" );
			check.True( CircuitLimits.CheckSound( orphanA, 51.1 ), "until the window moves on" );
		}
		finally
		{
			policy.MaxComponentsPerPlayer = maxComponents;
			policy.SpawnsPerSecond = spawnRate;
			policy.LinksPerSecond = linkRate;
			CircuitLimits.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
