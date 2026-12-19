/// <summary>
/// A chip's holograms leave through Circuit's removal queue when there are more than
/// ImmediateRoots (8) of them: the counts drop at once, the holograms are taken (NotSaved, out of
/// reach of tools and finds) and destroyed a few per step within the removal lane and its
/// RemoveObjectsPerTick cap, never on a catch-up step. Clearing inside another removal step only
/// queues, and so does a clear outside a step: handing over never bursts, so the one drain a step
/// (CircuitSystem.Step) destroys at most RemoveObjectsPerTick objects, shared by every chip that
/// cleared in the same frame. A chip deleting holograms in a loop destroys 8 a tick at once and
/// queues the rest; a small clear destroys at once as before.
/// </summary>
public static class CircuitHologramClearTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var chips = CircuitChipPolicy.Current();
		var policy = CircuitPolicy.Current();
		var queue = CircuitRemoval.Queue();
		try
		{
			chips.Reset();
			policy.Reset();
			chips.HologramCreatesPerTick = 64;
			chips.OpsPerTick = 100000;
			chips.TimePerRunMs = 1000;
			chips.SoftTimePerTickMs = 1000;
			Stage( check, "Clear", () => Clear( check, rig ) );
			Stage( check, "Delete", () => Delete( check, rig ) );
			Stage( check, "Small", () => Small( check, rig ) );
			Stage( check, "Spread", () => Spread( check, rig ) );
		}
		finally
		{
			queue.Draining = false;
			chips.Reset();
			policy.Reset();
			CircuitRemoval.Flush();
			rig.Dispose();
		}

		return check.Result();
	}

	static void Stage( CircuitCheck check, string name, System.Action run )
	{
		try
		{
			run();
		}
		catch ( Exception exception )
		{
			check.True( false, $"{name} threw: {exception.Message}" );
		}
		finally
		{
			CircuitRemoval.Queue().Draining = false;
			CircuitPolicy.Current().Reset();
		}
	}

	// 64 holograms cleared while the queue drains (inside another removal): all taken, none destroyed
	// at once; then 16 objects a step within the lane, nothing on a catch-up step.

	static void Clear( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var queue = CircuitRemoval.Queue();
		var system = CircuitSystem.State();
		policy.RemoveObjectsPerTick = 16;

		var chip = rig.Chip( "if (first()) { for (I = 1, 64) { holoCreate(I) } }", new Vector3( 0, 0, 4800 ) );
		var holograms = CircuitChipTestRig.Runtime( chip ).Holograms.Objects.ToList();
		check.Equal( 64, holograms.Count, "the chip made 64 holograms" );
		var counted = CircuitChipSystem.HologramsOf( Connection.Local );

		var taken = queue.Taken;
		queue.Draining = true;
		chip.GameObject.Enabled = false;
		queue.Draining = false;
		check.Equal( 64L, queue.Taken - taken, "all 64 were handed to the removal queue" );
		check.Equal( counted - 64, CircuitChipSystem.HologramsOf( Connection.Local ), "the counts dropped at once" );
		check.True( holograms.All( x => x.IsValid() && !x.IsDestroyed ), "inside another removal nothing is destroyed at once" );
		check.True( holograms.All( x => (x.Flags & GameObjectFlags.NotSaved) != 0 && CircuitRemoval.IsPending( x ) ), "they are pending" );
		check.True( CircuitLimits.IsPendingRoot( holograms[0] ), "and out of reach of tools and finds" );

		var destroyed = queue.ObjectsDestroyed;
		CircuitSystem.Step( 0.02f, true );
		check.Equal( destroyed, queue.ObjectsDestroyed, "a catch-up step destroys nothing" );

		var steps = 0;
		while ( queue.PendingCount > 0 && steps < 20 )
		{
			destroyed = queue.ObjectsDestroyed;
			CircuitSystem.Step( 0.02f );
			steps++;
			check.True( queue.ObjectsDestroyed - destroyed <= 16, $"step {steps} destroys at most RemoveObjectsPerTick ({queue.ObjectsDestroyed - destroyed})" );
			check.True( system.Removal.Within( 0 ), $"and stays within the removal lane plus one root ({system.Removal.Spent:0.000} ms)" );
		}

		check.True( holograms.All( x => x.IsDestroyed ), "every hologram is gone in the end" );
		check.True( steps >= 4 && steps <= 6, $"64 objects at 16 a step take about 4 steps ({steps})" );
		check.Equal( 0, queue.PendingCount, "the queue drains" );
		check.Equal( 0, queue.OwnerCount, "and its owner ring empties" );
	}

	// Deleting 12 holograms in one run: 8 go at once, the 4 past ImmediateRoots are queued.
	static void Delete( CircuitCheck check, CircuitChipTestRig rig )
	{
		var queue = CircuitRemoval.Queue();
		CircuitSystem.Step( 0.02f );
		var taken = queue.Taken;
		var chip = rig.Chip( "if (first()) { for (I = 1, 12) { holoCreate(I) }\nfor (I = 1, 12) { holoDelete(I) } }", new Vector3( 0, 60, 4800 ) );
		check.Equal( 0, CircuitChipTestRig.Runtime( chip ).Holograms.Count, "the chip deleted all 12" );
		check.Equal( 4L, queue.Taken - taken, "the 4 past ImmediateRoots went to the removal queue" );
		for ( var i = 0; i < 4 && queue.PendingCount > 0; i++ ) CircuitSystem.Step( 0.02f );
		check.Equal( 0, queue.PendingCount, "and are gone within a few steps" );
		chip.GameObject.Destroy();
	}

	// A chip with ImmediateRoots or fewer holograms clears them at once, as before.
	static void Small( CircuitCheck check, CircuitChipTestRig rig )
	{
		var queue = CircuitRemoval.Queue();
		var chip = rig.Chip( "if (first()) { for (I = 1, 5) { holoCreate(I) } }", new Vector3( 0, 120, 4800 ) );
		var holograms = CircuitChipTestRig.Runtime( chip ).Holograms.Objects.ToList();
		var taken = queue.Taken;
		chip.GameObject.Enabled = false;
		check.Equal( 0L, queue.Taken - taken, "five holograms aren't queued" );
		check.True( holograms.Count == 5 && holograms.All( x => x.IsDestroyed ), "they are destroyed at once" );
	}

	// Two chips (40 holograms each) cleared in the same frame, outside a removal step and without
	// forcing Draining: handing over only queues (no burst), so nothing is destroyed in that frame,
	// and the step's one removal drain then destroys at most RemoveObjectsPerTick a step — shared by
	// both chips — until the queue ends empty within the predicted number of steps.
	static void Spread( CircuitCheck check, CircuitChipTestRig rig )
	{
		var policy = CircuitPolicy.Current();
		var queue = CircuitRemoval.Queue();
		var system = CircuitSystem.State();
		policy.RemoveObjectsPerTick = 16;

		var a = rig.Chip( "if (first()) { for (I = 1, 40) { holoCreate(I) } }", new Vector3( 0, 180, 4800 ) );
		var b = rig.Chip( "if (first()) { for (I = 1, 40) { holoCreate(I) } }", new Vector3( 0, 240, 4800 ) );
		var inA = CircuitChipTestRig.Runtime( a ).Holograms.Objects.ToList();
		var inB = CircuitChipTestRig.Runtime( b ).Holograms.Objects.ToList();
		check.Equal( 40, inA.Count, "the first chip made 40 holograms" );
		check.Equal( 40, inB.Count, "and the second 40 more" );

		var taken = queue.Taken;
		var destroyed = queue.ObjectsDestroyed;
		a.GameObject.Enabled = false;
		b.GameObject.Enabled = false;
		check.Equal( 80L, queue.Taken - taken, "all 80 were handed to the removal queue" );
		check.Equal( 80, queue.PendingCount, "and all 80 wait for the step's one drain" );
		check.Equal( destroyed, queue.ObjectsDestroyed, "handing over outside a step destroys nothing" );
		check.True( inA.Concat( inB ).All( x => x.IsValid() && CircuitRemoval.IsPending( x ) ), "and every hologram is pending (not destroyed)" );

		var steps = 0;
		while ( queue.PendingCount > 0 && steps < 12 )
		{
			destroyed = queue.ObjectsDestroyed;
			CircuitSystem.Step( 0.02f );
			steps++;
			check.True( queue.ObjectsDestroyed - destroyed <= 16, $"step {steps} destroys at most RemoveObjectsPerTick ({queue.ObjectsDestroyed - destroyed})" );
			check.True( system.Removal.Within( 0 ), $"and stays within the removal lane plus one root ({system.Removal.Spent:0.000} ms)" );
		}

		var expected = (int)Math.Ceiling( 80.0 / 16 );
		check.True( steps >= expected && steps <= expected + 1, $"80 objects at 16 a step take about {expected} steps ({steps})" );
		check.True( inA.Concat( inB ).All( x => x.IsDestroyed ), "every hologram is gone in the end" );
		check.Equal( 0, queue.PendingCount, "the queue drains" );
		check.Equal( 0, queue.OwnerCount, "and its owner ring empties" );
	}
}
