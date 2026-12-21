public static class BlueprintNativeRefreshTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 12 );
		try
		{
			var source = world.Prop( Vector3.Zero, "blueprint_dc_source" );
			var receiver = world.Prop( new Vector3( 72, 0, 0 ), "blueprint_dc_receiver" );
			var ordinaryA = world.Prop( new Vector3( 0, 72, 0 ), "blueprint_dc_ordinary_a" );
			var ordinaryB = world.Prop( new Vector3( 72, 72, 0 ), "blueprint_dc_ordinary_b" );
			world.Link( ordinaryA, ordinaryB );
			var button = source.AddComponent<ButtonEntity>();
			var light = receiver.AddComponent<PointLightEntity>();
			var ends = world.Link( source, receiver );
			foreach ( var child in ends )
			{
				var link = child.GetComponent<ManualLink>();
				link.SignalSource = button;
				link.SignalOutputId = "Pressed";
				link.SignalTarget = light;
				link.SignalInputId = "On";
			}
			button.Pressed.Connections.Add( new SignalConnection { Target = light, Input = "On" } );
			source.NetworkSpawn( true, null );
			receiver.NetworkSpawn( true, null );
			ends[1].NetworkSpawn();
			ends[0].NetworkSpawn();
			if ( !ends.All( x => x.IsNetworkRoot ) ) return "source native ends must be independent network roots";

			check.Equal( null, world.CopyArea( new Vector3( 36, 36, 0 ), 256f, false ), "copy native and ordinary link pairs" );
			check.Equal( 4, world.LastCount, "four fixture roots" );
			check.Equal( null, world.Paste( new Vector3( 0, 0, 240 ) ), "queued paste accepted" );
			var job = BlueprintCallers.For( world.Caller ).Job;
			if ( job is null ) return "paste did not create a job";
			var refused = job.Prepare();
			world.Track( job.Roots );
			check.Equal( null, refused, "paste prepares" );
			check.Equal( 4, job.Roots.Count, "only the four requested roots are pasted" );
			if ( !job.IsPrepared || job.Roots.Count != 4 ) return check.Result();

			for ( var i = 0; i < job.Roots.Count; i++ )
			{
				var spawn = new BlueprintPasteBudget { Roots = 1, Objects = int.MaxValue, Release = 1, OneItem = true };
				check.True( !job.Step( spawn ), "paste remains pending through root spawn " + i );
				check.Equal( i + 1, job.Spawned, "one root per spawn turn" );
				check.Equal( 0, spawn.Released, "no resend while bringing roots in" );
				check.Equal( 0, job.RefreshTargets.Count, "resends are queued after spawning" );
			}

			var startRelease = new BlueprintPasteBudget { Release = 1, OneItem = true };
			check.True( !job.Step( startRelease ), "release remains pending after target collection" );
			check.Equal( 0, startRelease.Released, "collection is separate from resends" );
			var links = job.Roots.SelectMany( x => x.GetComponentsInChildren<ManualLink>( true, true ) ).ToList();
			var native = links.Where( x => x.SignalOutputId == "Pressed" && x.SignalInputId == "On" ).ToList();
			var ordinary = links.Where( x => string.IsNullOrEmpty( x.SignalOutputId ) && string.IsNullOrEmpty( x.SignalInputId ) ).ToList();
			check.Equal( 2, native.Count, "pasted native pair is stamped on both ends" );
			check.Equal( 2, ordinary.Count, "pasted ordinary pair is present" );
			if ( native.Count != 2 || ordinary.Count != 2 ) return check.Result();
			check.True( native.All( x => x.GameObject.IsNetworkRoot && x.GameObject.Network.Active &&
				job.Roots.Contains( x.GameObject.Parent ) && x.SignalSource.IsValid() && x.SignalTarget.IsValid() &&
				job.Roots.Contains( x.SignalSource.GameObject.Root ) && job.Roots.Contains( x.SignalTarget.GameObject.Root ) ),
				"native ends are independently spawned children referencing pasted devices" );
			check.True( native[0].Body == native[1].GameObject && native[1].Body == native[0].GameObject,
				"native end references are reciprocal" );
			check.True( ordinary.All( x => !x.GameObject.IsNetworkRoot && !job.RefreshTargets.Contains( x.GameObject ) ),
				"ordinary child links remain in parent updates" );
			check.True( ordinary[0].Body == ordinary[1].GameObject && ordinary[1].Body == ordinary[0].GameObject,
				"ordinary end references remain reciprocal" );
			foreach ( var root in job.Roots )
				check.Equal( 1, job.RefreshTargets.Count( x => x == root ), "each linked parent remains a resend target" );
			foreach ( var link in native )
				check.Equal( 1, job.RefreshTargets.Count( x => x == link.GameObject ), "each native child is a resend target" );
			check.Equal( 6, job.RefreshTargets.Count, "parents plus only their independent native ends" );

			var released = 0;
			for ( var i = 0; i < 6 && !job.IsDone; i++ )
			{
				var budget = new BlueprintPasteBudget { Release = 1, OneItem = true };
				job.Step( budget );
				check.Equal( 1, budget.Released, "parents and children share the one-target resend budget" );
				released += budget.Released;
			}
			check.Equal( 6, released, "all six targets consume a release allowance" );
			check.True( job.IsDone && !job.IsCancelled, "paste completes after the resend queue drains" );
		}
		finally { world.Clean(); }
		return check.Result();
	}
}
