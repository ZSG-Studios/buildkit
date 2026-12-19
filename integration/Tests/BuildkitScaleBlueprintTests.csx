/// <summary>
/// Scale: a 500-prop Blueprint (the default MaxObjects) copied by area and pasted through the host
/// hooks. Measures the copy (serializing every prop), the paste request (which reads only what one
/// tick's read budget, PrepareObjectsPerTick, takes: the props share nothing, so each is its own group),
/// then every tick of the scene's paste drivers until the paste is in, as the engine runs them once per
/// update: objects read per tick, roots per tick, the slowest tick, the other ticks and the total.
/// Budgets are several times the measured numbers (integration/Docs/Scale.md).
/// </summary>
public static class BuildkitScaleBlueprintTests
{
	const int Columns = 25;
	const int Rows = 20;
	const float Spacing = 60f;

	// Budgets, milliseconds.
	const double CopyBudget = 500;
	const double RequestBudget = 300;
	const double ReadTickBudget = 150;
	const double SlowestTickBudget = 50;
	const double TickBudget = 10;
	const double TotalBudget = 3000;

	public static string Run()
	{
		var check = new BuildkitCheck();
		var scale = new BuildkitScale( "blueprint 500-prop paste" );
		var rig = new BuildkitRig( 6 );
		var policy = BlueprintPolicy.Current();
		BlueprintPasteJob job = null;
		try
		{
			var corner = new Vector3( 0f, 0f, 2400f );
			for ( var x = 0; x < Columns; x++ )
			{
				for ( var y = 0; y < Rows; y++ )
					rig.Prop( corner + new Vector3( x * Spacing, y * Spacing, 0f ), "bk_scale_prop" );
			}

			var count = Columns * Rows;
			check.True( count <= policy.MaxObjects, "the scene fits the default object limit" );
			var centre = rig.Base + corner + new Vector3( (Columns - 1) * Spacing / 2f, (Rows - 1) * Spacing / 2f, 0f );

			var copyWatch = BuildkitScale.Start();
			var copy = BlueprintHost.Hooks().Copy( new BlueprintSelection
			{
				Caller = rig.Caller,
				Player = rig.Player,
				Point = centre,
				Area = true,
				AreaSize = Math.Max( Columns, Rows ) * Spacing + 200f
			} );
			var copyMs = BuildkitScale.Ms( copyWatch );
			check.True( !copy.Refused, "the area copy works: " + copy.Reason );
			if ( copy.Refused ) return scale.Finish( check );
			check.Equal( count, copy.Count, "the copy holds every prop" );
			scale.Add( "copy_ms", copyMs );
			scale.Add( "blueprint_chars", copy.Text?.Length ?? 0 );
			check.True( copyMs < CopyBudget, $"copying 500 props took {copyMs:0} ms (budget {CopyBudget})" );

			var total = BuildkitScale.Start();
			var requestWatch = BuildkitScale.Start();
			var paste = BlueprintHost.Hooks().Paste( new BlueprintPasteRequest
			{
				Caller = rig.Caller,
				Player = rig.Player,
				Point = rig.Base + new Vector3( 0f, 0f, 4000f ),
				Frozen = true,
				KeepConstraints = true
			} );
			var requestMs = BuildkitScale.Ms( requestWatch );
			check.True( !paste.Refused, "the paste starts: " + paste.Reason );
			job = BlueprintCallers.For( rig.Caller )?.Job;
			check.True( job is not null, "the paste is queued" );
			if ( paste.Refused || job is null ) return scale.Finish( check );
			scale.Add( "paste_request_ms", requestMs );
			scale.Add( "request_read_objects", job.ReadObjects );
			check.True( requestMs < RequestBudget, $"the paste request took {requestMs:0} ms (budget {RequestBudget})" );

			// The props share nothing, so every group is one object: the request, and each tick after it,
			// read no more than one tick's read budget.
			var readBudget = policy.PrepareObjectsPerTick;
			if ( readBudget > 0 ) check.True( job.ReadObjects <= readBudget, $"the request reads at most PrepareObjectsPerTick objects ({job.ReadObjects} of {count})" );

			// Tick the scene's paste drivers as the engine does once per update, until the paste is in.
			var scene = Game.ActiveScene;
			var ticks = new List<double>();
			var perTick = new List<double>();
			var readTicks = new List<double>();
			var spawnTicks = new List<double>();
			var readPerTick = 0;
			var guard = count * 2 + 50;
			while ( !job.IsDone && guard-- > 0 )
			{
				var before = job.Spawned;
				var readBefore = job.ReadObjects;
				var reading = !job.IsPrepared;
				var watch = BuildkitScale.Start();
				foreach ( var driver in scene.GetAllComponents<BlueprintPasteDriver>().ToList() ) driver.Tick();
				var ms = BuildkitScale.Ms( watch );
				ticks.Add( ms );
				perTick.Add( job.Spawned - before );
				if ( reading ) readTicks.Add( ms );
				else spawnTicks.Add( ms );
				readPerTick = Math.Max( readPerTick, job.ReadObjects - readBefore );
			}

			var totalMs = BuildkitScale.Ms( total );
			rig.Track( job.Roots );
			check.True( job.IsDone && !job.IsCancelled, "the paste finishes" );
			check.Equal( count, job.Roots.Count( x => x.IsValid() && x.Enabled ), "every pasted prop is in the world" );
			check.True( perTick.Max() <= policy.PastePerTick, $"no tick brings in more than PastePerTick roots ({perTick.Max()})" );
			if ( readBudget > 0 ) check.True( readPerTick <= readBudget, $"no tick reads more than PrepareObjectsPerTick objects ({readPerTick})" );
			scale.Add( "read_per_tick_max", readPerTick );
			scale.Add( "read_ticks", readTicks.Count );
			scale.Series( "read_tick_ms", readTicks.DefaultIfEmpty( 0 ).ToList() );
			if ( readTicks.Count > 0 ) check.True( readTicks.Max() < ReadTickBudget, $"the slowest reading tick took {readTicks.Max():0.0} ms (budget {ReadTickBudget})" );

			// Once read: the slowest tick (the last switches the constraints on) against the rest, which
			// bring roots onto the network.
			var slowest = spawnTicks.DefaultIfEmpty( 0 ).Max();
			var rest = spawnTicks.Where( x => x < slowest ).DefaultIfEmpty( 0 ).ToList();
			scale.Add( "paste_per_tick", policy.PastePerTick );
			scale.Add( "ticks", ticks.Count );
			scale.Add( "roots_per_tick_avg", perTick.Where( x => x > 0 ).DefaultIfEmpty( 0 ).Average() );
			scale.Add( "slowest_spawn_tick_ms", slowest );
			scale.Series( "other_spawn_tick_ms", rest );
			scale.Add( "paste_total_ms", totalMs );
			check.True( slowest < SlowestTickBudget, $"the slowest paste tick after reading took {slowest:0} ms (budget {SlowestTickBudget})" );
			check.True( rest.Max() < TickBudget, $"the other paste ticks after reading took up to {rest.Max():0.00} ms (budget {TickBudget})" );
			check.True( totalMs < TotalBudget, $"the whole paste took {totalMs:0} ms of host time (budget {TotalBudget})" );
		}
		finally
		{
			if ( job is not null ) rig.Track( job.Roots );
			rig.Clean();
		}

		return scale.Finish( check );
	}
}
