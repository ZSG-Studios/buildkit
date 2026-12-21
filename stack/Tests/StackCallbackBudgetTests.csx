/// <summary>A mandatory batch report belongs to the last admitted copy even at the time cutoff.</summary>
public static class StackCallbackBudgetTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var previous = StackClock.State().Override;
		var clock = new double[] { 1000.0 };
		var batches = new List<int>();
		var source = StackFixture.Prop();
		StackJob job = null;
		try
		{
			StackClock.State().Override = () => clock[0];
			var budget = new StackTickBudget();
			job = StackFixture.Job( source, StackFixture.Request( 3 ), new StackJobEvents
			{
				Spawned = ( copy, left ) => clock[0] += 0.5,
				Placed = copies =>
				{
					batches.Add( copies.Count );
					clock[0] += 0.5;
				},
				Finished = copies => clock[0] += 0.125
			} );

			// The second copy crosses the limit. Its report must still run before the step returns.
			budget.Begin( 0.75, false );
			check.True( !job.Step( 3, budget ), "third copy waits" );
			check.Equal( 1, job.Remaining(), "two copies admitted" );
			check.Equal( 1, batches.Count, "one report at cutoff" );
			check.True( batches.Count == 1 && batches[0] == 2, "both copies reported together" );
			check.Equal( 1.5, budget.Spent, "both copies and report charged exactly once" );
			check.Equal( 2, budget.Items, "no extra admission for the report" );
			check.Equal( 1.0, budget.LargestItemMs, "second copy includes the report" );
			check.True( budget.Within( 0 ), "cutoff stays within limit plus one item" );

			budget.Begin( 0.75, false );
			check.True( job.Step( 3, budget ), "last copy finishes next step" );
			check.True( batches.Count == 2 && batches[1] == 1, "only the remaining copy reported" );
			check.Equal( 1, budget.Items, "one final transaction" );
			check.Equal( 1.125, budget.Spent, "last copy, report and completion charged once" );
			check.Equal( budget.Spent, budget.LargestItemMs, "final charge includes completion" );
		}
		finally
		{
			StackClock.State().Override = previous;
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.Destroy( source );
		}
		return check.Result();
	}
}
