/// <summary>
/// Scale: memory after building and removing a mixed scene several times. Each cycle wires 300
/// Circuit gates in chains, runs 10 chips, stacks 50 welded copies and pastes a 100-prop blueprint,
/// ticks it all, then removes everything the way the rigs clean up. After a warm-up cycle, every
/// collection the addons keep on the host (live components and their entries, listeners and sources,
/// per-owner counts, chip machines, stack queue and players, Blueprint pastes and sessions) and the
/// scene's live objects, name by name, must be back where they were, so nothing a removed object left
/// behind stays in the scene or reachable from static state. The managed heap itself can't be measured
/// here: GC is unavailable to scripts (so is the engine's PerformanceStats) and a test runs inside one
/// frame, so nothing is collected in between (integration/Docs/Scale.md).
/// </summary>
public static class BuildkitScaleMemoryTests
{
	const int Cycles = 3;

	public static string Run()
	{
		var check = new BuildkitCheck();
		var scale = new BuildkitScale( "memory create-and-clean" );
		try
		{
			var warm = Cycle( check );
			scale.Add( "cycle_ms_warm", warm );

			var before = Counts();
			var namesBefore = Names();
			var cycles = new List<double>();
			for ( var i = 0; i < Cycles; i++ ) cycles.Add( Cycle( check ) );
			var after = Counts();
			var namesAfter = Names();
			foreach ( var name in namesAfter.Keys.Union( namesBefore.Keys ) )
			{
				namesBefore.TryGetValue( name, out var was );
				namesAfter.TryGetValue( name, out var now );
				check.True( was == now, $"scene objects named \"{name}\": {was} before, {now} after" );
			}

			scale.Series( "cycle_ms", cycles );
			foreach ( var entry in before )
			{
				after.TryGetValue( entry.Key, out var now );
				check.Equal( entry.Value, now, $"{entry.Key} is back where it was after {Cycles} cycles" );
			}

			scale.Add( "tracked_collections", before.Count );
			scale.Add( "chip_compile_cache", CircuitChipSystem.State().Cache.Count );
			check.True( CircuitChipSystem.State().Cache.Count <= Math.Max( 0, CircuitChipPolicy.Current().CompileCacheEntries ), "the compile cache stays within its size" );
		}
		catch ( Exception e )
		{
			check.True( false, "a cycle threw: " + e.Message );
		}

		return scale.Finish( check );
	}

	// The size of every host collection that could keep removed objects reachable.
	static Dictionary<string, double> Counts()
	{
		var circuit = CircuitSystem.State();
		var chip = CircuitChipSystem.State();
		var scene = Game.ActiveScene;
		return new Dictionary<string, double>
		{
			["circuit live"] = circuit.Live.Count,
			["circuit entries"] = circuit.Entries.Count,
			["circuit listeners"] = circuit.Listeners.Count,
			["circuit sources"] = circuit.Sources.Count,
			["circuit queued"] = circuit.Queued.Count,
			["circuit deferred"] = circuit.Deferred.Count,
			["circuit readouts"] = circuit.Readouts.Count,
			["circuit watched"] = circuit.Watched.Count,
			["circuit owned"] = circuit.OwnedCount.Values.Sum(),
			["circuit wires by owner"] = circuit.WiresByOwner.Values.Sum(),
			["circuit chips by owner"] = circuit.ChipsByOwner.Values.Sum( x => x.Count ),
			["chip machines"] = chip.Machines.Count,
			["chip failed"] = chip.Failed.Count,
			["chip fresh"] = chip.Fresh.Count,
			["chip resets"] = chip.Resets.Count,
			["chip turns"] = chip.Turns.Values.Sum( x => x.Count ),
			["stack queue"] = StackServerHost.State().Queue.Count,
			["stack players"] = StackServerHost.State().Players.Count,
			["blueprint sessions"] = BlueprintCallers.Count(),
			["blueprint running"] = BlueprintPasteDriver.Running( scene ),
			["blueprint queued"] = BlueprintPasteDriver.Queued( scene ),
			["scene objects"] = scene.GetAllObjects( false ).Count( x => !x.IsDestroyed )
		};
	}

	// How many live (not marked for removal) scene objects carry each name.
	static Dictionary<string, int> Names()
	{
		var names = new Dictionary<string, int>();
		foreach ( var go in Game.ActiveScene.GetAllObjects( false ) )
		{
			if ( go.IsDestroyed ) continue;

			var name = go.Name ?? "";
			names.TryGetValue( name, out var count );
			names[name] = count + 1;
		}

		return names;
	}

	// One create-and-clean cycle. Returns how long it took, in milliseconds.
	static double Cycle( BuildkitCheck check )
	{
		var watch = BuildkitScale.Start();
		var rig = new BuildkitRig( 9 );
		try
		{
			// 300 gates in 30 chains of 10.
			for ( var c = 0; c < 30; c++ )
			{
				CircuitComponent previous = null;
				for ( var i = 0; i < 10; i++ )
				{
					var gate = rig.Circuit( "gate.add", new Vector3( i * 60f, c * 60f, 0f ), "bk_scale_mem_gate" );
					if ( previous is not null )
					{
						var refused = rig.Wire( previous, "Out", gate, "A" );
						if ( refused is not null ) check.True( false, "wiring: " + refused );
					}

					previous = gate;
				}
			}

			// 10 chips that keep a little memory each.
			var bundle = new CircuitChipBundle { Source = "@inputs X\n@outputs Out\n@persist A:array\nevent tick() { A[1, number] = X\nOut = X * 2 }" };
			for ( var i = 0; i < 10; i++ ) rig.Chip( bundle, new Vector3( i * 60f, -200f, 0f ), "bk_scale_mem_chip" );

			// A stack of 50 welded, no-collided copies.
			var source = rig.Prop( new Vector3( -300f, 0f, 0f ), "bk_scale_mem_stack" );
			var request = new StackRequest { Count = 50, Weld = StackWeld.Chain, NoCollide = true, Freeze = true };
			var job = new StackJob( rig.Caller, source, request, StackServerHost.Placements( source, request ), null );
			for ( var i = 0; i < 100 && !job.Done; i++ ) job.Step( 4 );
			rig.Track( job.Copies() );

			for ( var i = 0; i < 10; i++ ) CircuitSystem.Step( 0.015f );

			// A 100-prop blueprint, copied by area and pasted.
			for ( var x = 0; x < 10; x++ )
			{
				for ( var y = 0; y < 10; y++ ) rig.Prop( new Vector3( x * 60f, y * 60f, 2400f ), "bk_scale_mem_prop" );
			}

			var copy = BlueprintHost.Hooks().Copy( new BlueprintSelection
			{
				Caller = rig.Caller,
				Player = rig.Player,
				Point = rig.Base + new Vector3( 270f, 270f, 2400f ),
				Area = true,
				AreaSize = 800f
			} );
			check.True( !copy.Refused && copy.Count == 100, $"the area copy holds 100 props: {copy.Reason} {copy.Count}" );
			var pasted = rig.Paste( new Vector3( 0f, 0f, 3600f ) );
			check.Equal( 100, pasted.Count, "the paste brings 100 props: " + rig.LastReason );
		}
		finally
		{
			rig.Clean();
		}

		return BuildkitScale.Ms( watch );
	}
}
