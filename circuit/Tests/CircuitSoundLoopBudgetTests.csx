/// <summary>Host session capacity persists beyond the sound start-rate window.</summary>
public static class CircuitSoundLoopBudgetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var budget = new CircuitSoundLoopBudget();
		var owner = Guid.NewGuid();
		var other = Guid.NewGuid();
		var limits = new CircuitComponentLimits { SoundsPerPlayerPerSecond = 1, SoundsPerSecondTotal = 2 };
		budget.Take( owner );
		check.True( budget.Fits( owner, limits, true ) && !budget.Fits( owner, limits, false ),
			"one existing session can repeat without admitting a second" );
		check.True( budget.Fits( other, limits, false ), "another owner has independent capacity" );
		budget.Take( other );
		check.True( !budget.Fits( Guid.Empty, limits, false ), "server capacity includes all owners" );
		limits.SoundsPerSecondTotal = 1;
		check.True( !budget.Fits( other, limits, true ), "reduced server cap requires release" );
		budget.Release( owner );
		check.True( budget.Fits( other, limits, true ), "remaining session fits" );
		limits.SoundsPerPlayerPerSecond = 0;
		limits.SoundsPerSecondTotal = -1;
		check.True( budget.Fits( other, limits, false ), "nonpositive aggregate caps stay unlimited" );
		limits.SoundsPerSecond = 0;
		check.True( !budget.Fits( other, limits, true ), "zero emitter allowance stops loops" );
		budget.Release( other );

		var rig = new CircuitTestRig();
		var speakers = new List<CircuitSoundEmitter>();
		try
		{
			var live = CircuitHost.Limits();
			var cap = live.SoundsPerPlayerPerSecond;
			if ( live.SoundsPerSecondTotal > 0 && (cap <= 0 || live.SoundsPerSecondTotal < cap) )
				cap = live.SoundsPerSecondTotal;
			// Use the normal disposable test policy without mutating shared limits.
			check.True( cap > 0 && cap <= 32, "fixture requires bounded default owner capacity" );
			if ( cap <= 0 || cap > 32 ) return check.Result();
			for ( int i = 0; i <= cap; i++ )
			{
				var part = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
				speakers.Add( part );
				part.Loop = true;
			}
			var first = speakers[0];
			var waiting = speakers[cap];
			rig.Feed( first, "Play", true );
			check.True( first.LoopActive, "loop begins on high input" );
			var now = Time.NowDouble + 2;
			for ( int i = 1; i < cap; i++ )
				check.True( speakers[i].Start( now ), "fill concurrent owner capacity" );
			check.True( !waiting.Start( now + 2 ) && !waiting.LoopActive && waiting.Played == 0,
				"a later second does not free a still-playing slot" );

			Ownable.Set( first.GameObject, Connection.Local );
			first.RunEvaluate();
			check.True( first.Play && !first.LoopActive && first.Stopped == 1 && first.Played == 1,
				"transfer ends former owner's session despite held input" );
			first.RunEvaluate();
			check.True( !first.LoopActive && first.Played == 1, "held input does not replay after transfer" );
			check.True( waiting.Start( now + 2 ), "old owner immediately reuses capacity" );
			waiting.Enabled = false;
			var replacement = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
			speakers.Add( replacement );
			replacement.Loop = true;
			check.True( replacement.Start( now + 4 ), "disable returns exactly one slot" );
			replacement.GameObject.DestroyImmediate();
			waiting.Enabled = true;
			check.True( waiting.Start( now + 6 ), "destruction releases active reservation" );
			waiting.Stop();
			waiting.Stop();
			check.True( waiting.Start( now + 8 ), "repeat stop is safe" );
			var excess = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
			speakers.Add( excess );
			excess.Loop = true;
			check.True( !excess.Start( now + 10 ), "no spare slot after double stop" );
		}
		finally
		{
			foreach ( var part in speakers )
				if ( part.IsValid() ) part.Enabled = false;
			rig.Dispose();
		}
		return check.Result();
	}
}
