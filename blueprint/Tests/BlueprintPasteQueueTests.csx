/// <summary>
/// A paste is queued: its roots exist switched off and off the network until their tick comes, a few per
/// tick, progress is reported, constraints wait for the last body, every root goes into one undo
/// callback, and a cancelled paste removes what it made.
/// </summary>
public static class BlueprintPasteQueueTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 9 );
		try
		{
			var first = world.Prop( Vector3.Zero );
			var previous = first;
			for ( var i = 1; i < 5; i++ )
			{
				var next = world.Prop( new Vector3( 60f * i, 0f, 0f ) );
				world.Weld( previous, next );
				previous = next;
			}

			check.Equal( 5, world.Copy( first ).Count, "the chain of five copies" );

			var undoCalls = 0;
			var undone = new List<GameObject>();
			var request = world.PasteAt( new Vector3( 0f, 0f, 300f ) );
			request.OnCreated = ( List<GameObject> roots ) =>
			{
				undoCalls++;
				undone.AddRange( roots );
			};

			var result = world.Paste( request );
			check.Equal( null, result.Reason, "the paste starts" );
			check.Equal( 5, result.Total, "it will create five roots" );
			check.Equal( 1, undoCalls, "the undo callback runs once" );
			check.Equal( 5, undone.Count, "with every root, for one undo entry" );

			var job = world.Job;
			if ( job is null ) return check.Result();

			check.True( job.Roots.All( x => !x.Enabled ), "queued roots wait switched off" );
			check.True( job.Roots.All( x => !x.Network.Active ), "queued roots wait off the network" );
			check.True( Game.ActiveScene.GetAllComponents<BlueprintPasteRunner>().Any(), "a runner is ticking the paste" );

			var progress = BlueprintHost.Hooks().Progress( world.Caller );
			check.Equal( 0, progress.Count, "progress starts at zero" );
			check.Equal( 5, progress.Total, "progress knows the total" );
			check.True( !progress.Done, "the paste isn't done" );

			check.True( !job.Step( 2 ), "two roots is not the whole paste" );
			check.Equal( 2, job.Spawned, "two roots are in" );
			check.True( job.Roots.Take( 2 ).All( x => x.Enabled ), "the first two are switched on" );
			check.True( job.Roots.Skip( 2 ).All( x => !x.Enabled ), "the rest still wait" );
			check.Equal( 2, BlueprintHost.Hooks().Progress( world.Caller ).Count, "progress counts them" );

			var joints = job.Roots.SelectMany( x => x.GetComponentsInChildren<FixedJoint>( true, true ) ).ToList();
			check.Equal( 4, joints.Count, "every weld came along" );
			check.True( joints.All( x => !x.GameObject.Enabled ), "welds wait for the last body" );

			check.Equal( "blueprint.refuse.busy", world.Paste( world.PasteAt( new Vector3( 0f, 0f, 600f ) ) ).Reason, "a second paste waits for the first" );
			check.Equal( "blueprint.refuse.busy", BlueprintHost.Hooks().UploadBegin( world.Caller, 10, 1 ).Reason, "an upload waits for the paste" );

			job.Step( 0 );
			check.Equal( 3, job.Spawned, "a step of zero still brings one root in" );
			check.True( job.Step( 100 ), "the rest finish in one big step" );
			check.True( job.IsDone && !job.IsCancelled, "the paste is done" );
			check.True( job.Roots.All( x => x.Enabled ), "every root is switched on" );
			check.True( joints.All( x => x.GameObject.Enabled ), "the welds switch on at the end" );
			check.True( BlueprintHost.Hooks().Progress( world.Caller ).Done, "progress reports done" );
			check.True( job.Step( 1 ), "stepping a done paste does nothing" );

			// Cancel
			var cancelled = world.Paste( world.PasteAt( new Vector3( 0f, 0f, 900f ) ) );
			check.Equal( null, cancelled.Reason, "another paste starts once the first is done" );
			var second = world.Job;
			second.Step( 1 );
			second.Cancel();
			check.True( second.IsDone && second.IsCancelled, "a cancelled paste is done" );
			check.True( second.Roots.All( x => !x.IsValid() || x.IsDestroyed ), "a cancelled paste removes what it made" );

			// Undo removing every root before the paste finished counts as cancelled.
			var third = world.Paste( world.PasteAt( new Vector3( 0f, 0f, 1100f ) ) );
			check.Equal( null, third.Reason, "a third paste starts" );
			foreach ( var root in world.Job.Roots ) root.DestroyImmediate();
			world.Job.RunToEnd();
			check.True( world.Job.IsCancelled, "a paste whose objects were undone ends cancelled" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
