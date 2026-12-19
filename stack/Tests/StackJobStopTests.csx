/// <summary>
/// A job stops early, keeping what it placed, when the original is gone or no longer a prop, a copy
/// was undone, the tool went away, or it is stopped.
/// </summary>
public static class StackJobStopTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var all = new List<GameObject>();
		var prop = StackFixture.Prop();

		try
		{
			// The original is removed.
			var gone = StackFixture.Prop( StackFixture.Origin + Vector3.Left * 200, Rotation.Identity );
			List<GameObject> finished = null;
			var job = StackFixture.Job( gone, StackFixture.Request( 4 ), new StackJobEvents { Finished = ( List<GameObject> c ) => finished = c } );
			job.Step( 1 );
			gone.DestroyImmediate();
			check.True( job.Step( 1 ), "stops when the original is gone" );
			check.Equal( 1, job.Copies().Count, "keeps the copy it placed" );
			check.Equal( 1, finished?.Count ?? -1, "Finished got the placed copy" );
			all.AddRange( job.Copies() );

			// The original stops being a prop between ticks.
			var changed = StackFixture.Prop( StackFixture.Origin + Vector3.Left * 400, Rotation.Identity );
			all.Add( changed );
			var changing = StackFixture.Job( changed, StackFixture.Request( 4 ) );
			changing.Step( 1 );
			changed.GetComponent<Prop>().Destroy();
			check.True( StackSource.Find( changed ) is null, "the original is no longer a prop" );
			check.True( changing.Step( 1 ), "stops when the original is no longer a prop" );
			check.Equal( 1, changing.Copies().Count, "places nothing from it" );
			all.AddRange( changing.Copies() );

			// A copy is undone.
			var undone = StackFixture.Job( prop, StackFixture.Request( 4 ) );
			undone.Step( 2 );
			undone.Copies()[0].DestroyImmediate();
			check.True( undone.Step( 1 ), "stops when a copy was undone" );
			check.Equal( 2, undone.Copies().Count, "places nothing more" );
			all.AddRange( undone.Copies() );

			// The tool is gone.
			var alive = true;
			var toolGone = StackFixture.Job( prop, StackFixture.Request( 4 ), new StackJobEvents { Alive = () => alive } );
			toolGone.Step( 1 );
			alive = false;
			check.True( toolGone.Step( 1 ), "stops when the tool says so" );
			check.Equal( 1, toolGone.Copies().Count, "only the first copy" );
			all.AddRange( toolGone.Copies() );

			// Stopped directly.
			var calls = 0;
			var stopped = StackFixture.Job( prop, StackFixture.Request( 4 ), new StackJobEvents { Finished = ( List<GameObject> c ) => calls++ } );
			stopped.Step( 1 );
			stopped.Stop();
			stopped.Stop();
			check.True( stopped.Done, "stop ends the job" );
			check.Equal( 0, stopped.Remaining(), "nothing remaining after stop" );
			check.Equal( 1, calls, "Finished runs once" );
			all.AddRange( stopped.Copies() );
		}
		finally
		{
			StackFixture.Destroy( all );
			StackFixture.Destroy( prop );
		}

		return check.Result();
	}
}
