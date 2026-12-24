public static class StackBuildGuardTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var saved = StackBuildGuard.Current();
		var rule = StackBuildGuard.Rule();
		StackBuildGuard.Use( null );
		var caller = Connection.Local;
		var source = StackFixture.Prop();
		var hit = new GameObject( source, true, "stack_guard_hit" );
		var jobs = new List<StackJob>();
		StackFixture.ResetHost();
		try
		{
			var request = StackFixture.Request( 3 );
			StackBuildGuard.Install( ( who, go, duplicate ) => go != hit || !duplicate );
			check.Equal( "stack.refuse.not_yours", StackServerHost.Check( caller, hit, request, Time.Now )?.Reason,
				"the original child can veto duplication" );
			StackBuildGuard.Install( ( who, go, duplicate ) => go != source || !duplicate );
			check.Equal( "stack.refuse.not_yours", StackServerHost.Check( caller, hit, request, Time.Now )?.Reason,
				"the resolved source can veto duplication" );

			StackBuildGuard.Install( ( who, go, duplicate ) => duplicate );
			check.Equal( null, StackServerHost.Check( caller, hit, request, Time.Now ), "plain copy needs no edit" );
			request.Weld = StackWeld.Chain;
			check.Equal( "stack.refuse.not_yours", StackServerHost.Check( caller, hit, request, Time.Now )?.Reason,
				"first chain link edits the source" );

			StackBuildGuard.Install( null );
			var job = StackServerHost.Begin( caller, hit, request, null, out var refusal );
			check.True( job is not null && refusal is null, "standalone admission" );
			if ( job is not null )
			{
				jobs.Add( job );
				check.True( !job.Step( 1 ), "first slice" );
				StackBuildGuard.Install( ( who, go, duplicate ) => go != hit );
				check.True( job.Step( 2 ), "child permission revoked between slices" );
				check.Equal( 1, job.Copies().Count, "no copy after revocation" );
			}

			var reports = 0;
			StackBuildGuard.Install( ( who, go, duplicate ) => duplicate || go == source );
			var chain = StackFixture.Job( source, request, new StackJobEvents
			{
				Placed = copies => reports += copies.Count
			} );
			jobs.Add( chain );
			check.True( chain.Step( 3 ), "previous endpoint veto stops the current slice" );
			check.Equal( 1, chain.Copies().Count, "no extra root spawned before checking the endpoint" );
			check.Equal( 1, reports, "completed copy still reported" );

			var filter = StackFixture.Request( 3 );
			filter.NoCollide = true;
			var filtered = StackFixture.Job( source, filter );
			jobs.Add( filtered );
			filtered.Step( 3 );
			check.Equal( 1, filtered.Copies().Count, "collision filter also checks its previous endpoint" );
		}
		finally
		{
			StackBuildGuard.Install( saved );
			StackBuildGuard.Use( rule );
			foreach ( var job in jobs ) StackFixture.Destroy( job.Copies() );
			StackFixture.Destroy( source );
			StackFixture.ResetHost();
		}
		return check.Result();
	}
}
