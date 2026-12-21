using Sandbox.UI;

public static class StackGameItemsTests
{
	static int Rows( StackTool tool, Panel body )
	{
		body.DeleteChildren( true );
		tool.BuildSettingsSheet( body );
		var sheet = body.Descendants.OfType<UISheet>().Single();
		sheet.Rebuild();
		return sheet.Descendants.Count( p => p.HasClass( "sheet-row" ) );
	}

	public static string Run()
	{
		var check = new StackCheck();
		var source = StackFixture.Prop();
		var holder = new GameObject( false, "stack_game_items" );
		var before = StackServerHost.State().Queue.Count;
		var finished = 0;
		StackJob job = null;
		Panel body = null;
		System.Action unblock = null;
		var restore = StackGameItems.Restrict( new[] { "weld", "nocollide" } );
		try
		{
			var request = StackFixture.Request( 3 );
			request.Weld = StackWeld.Chain;
			check.Equal( "stack.refuse.unavailable", StackServerHost.Check( Connection.Local, source, request, Time.Now )?.Reason, "weld veto" );
			request.Weld = StackWeld.None;
			request.NoCollide = true;
			check.Equal( "stack.refuse.unavailable", StackServerHost.Check( Connection.Local, source, request, Time.Now )?.Reason, "filter veto" );
			request.NoCollide = false;
			var tool = holder.AddComponent<StackTool>( false );
			body = new Panel();
			check.Equal( 8, Rows( tool, body ), "both blocked options hidden" );
			tool.Weld = StackWeld.Chain;
			check.Equal( 9, Rows( tool, body ), "saved weld remains editable" );
			tool.NoCollide = true;
			check.Equal( 10, Rows( tool, body ), "both saved options remain editable" );
			tool.Weld = StackWeld.None;
			check.Equal( 9, Rows( tool, body ), "saved collision setting remains editable" );
			tool.NoCollide = false;
			check.True( tool.GhostPlacements( source ) is not null, "plain copies still preview" );
			job = StackFixture.Job( source, request, new StackJobEvents
			{
				Spawned = ( copy, remaining ) =>
				{
					if ( unblock is null ) unblock = StackGameItems.Restrict( new[] { "stack" } );
				},
				Finished = copies => finished += copies.Count
			} );
			check.True( job.Step( 3 ) && job.Copies().Count == 1 && finished == 1, "mid-slice veto finishes only existing copies" );
			check.Equal( "stack.refuse.unavailable", StackServerHost.Check( Connection.Local, source, request, Time.Now )?.Reason, "plain admission veto" );
			check.True( tool.GhostPlacements( source ) is null, "cached preview retired" );
			body.DeleteChildren( true );
			tool.BuildSettingsSheet( body );
			check.True( !body.Children.OfType<StackSettingsSheet>().Any(), "no disabled settings" );
			check.Equal( before, StackServerHost.State().Queue.Count, "no queued work" );
		}
		finally
		{
			unblock?.Invoke();
			restore();
			body?.Delete( true );
			if ( job is not null ) StackFixture.Destroy( job.Copies() );
			StackFixture.Destroy( holder );
			StackFixture.Destroy( source );
		}
		check.True( StackRequest.Permitted( StackWeld.Chain, true ), "temporary scopes released" );
		return check.Result();
	}
}
