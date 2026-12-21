/// <summary>One copy, its report and its completion share one charge, including failure cleanup.</summary>
public static class StackJobTimingTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var source = StackFixture.Prop();
		var previous = StackClock.State().Override;
		try
		{
			Measure( check, source, "normal" );
			Measure( check, source, "spawned" );
			Measure( check, source, "placed" );
			Measure( check, source, "finished" );
		}
		finally
		{
			StackClock.State().Override = previous;
			StackFixture.Destroy( source );
		}
		return check.Result();
	}

	static void Measure( StackCheck check, GameObject source, string failure )
	{
		var clock = new double[] { 1000.0 };
		StackClock.State().Override = () => clock[0];
		var budget = new StackTickBudget();
		budget.Begin( 0.75, false );
		var events = new StackJobEvents
		{
			Spawned = ( copy, left ) =>
			{
				clock[0] += 0.125;
				if ( failure == "spawned" ) throw new Exception( "spawned" );
			},
			Placed = copies =>
			{
				check.Equal( 1, copies.Count, failure + " reported copies" );
				clock[0] += 0.25;
				if ( failure == "placed" ) throw new Exception( "placed" );
			},
			Finished = copies =>
			{
				check.Equal( 1, copies.Count, failure + " surviving copies" );
				clock[0] += 0.5;
				if ( failure == "finished" ) throw new Exception( "finished" );
			}
		};
		var job = StackFixture.Job( source, StackFixture.Request( 1 ), events );
		try
		{
			var outcome = "normal";
			try
			{
				job.Step( 1, budget );
			}
			catch ( Exception e )
			{
				outcome = e.Message;
			}
			check.Equal( failure, outcome, "original callback outcome" );
			check.True( job.Done, failure + " finished inside the charge" );
			job.Stop();
			check.Equal( 1000.875, clock[0], failure + " callbacks ran once" );
			check.Equal( 1, budget.Items, failure + " one charge" );
			check.Equal( 0.875, budget.Spent, failure + " complete cost" );
			check.Equal( budget.Spent, budget.LargestItemMs, failure + " single transaction" );
			check.True( !budget.Has(), failure + " no second admission" );
		}
		finally
		{
			StackFixture.Destroy( job.Copies() );
		}
	}
}
