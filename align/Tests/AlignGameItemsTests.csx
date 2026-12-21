using Sandbox.UI;

public static class AlignGameItemsTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var caller = Connection.Local;
		var root = new GameObject( true, "align_game_target" );
		var holder = new GameObject( false, "align_game_items" );
		var before = AlignServerHost.Undo().Count;
		var start = root.WorldPosition;
		var guard = AlignBuildGuard.Current();
		Panel body = null;
		System.Action unblock = null;
		var restore = AlignGameItems.Restrict( new[] { "mirror" } );
		try
		{
			var tool = holder.AddComponent<AlignTool>( false );
			tool.Action = AlignActionMode.Mirror;
			body = new Panel();
			tool.BuildSettingsSheet( body );
			check.Equal( AlignActionMode.Mirror, tool.Action, "binding preserves saved choice" );
			check.True( body.Children.OfType<AlignConstructSheet>().Any(), "other actions remain available" );
			check.Equal( 7, body.Descendants.Count( p => p.HasClass( "align-choice" ) ), "only seven choices remain" );
			var sheet = body.Descendants.OfType<UISheet>().Single();
			sheet.Rebuild();
			check.Equal( 12, sheet.Descendants.Count( p => p.HasClass( "sheet-row" ) ), "only native action dropdown removed" );
			var request = new AlignActionRequest
			{
				Mode = AlignActionMode.Mirror, Target = root, Constructs = new AlignConstructSet(),
				NudgeStep = 5f, Space = AlignSpace.World, NudgeDirection = AlignNudgeDirection.Up
			};
			check.Equal( "align.refuse.unavailable", AlignActions.Act( caller, request ).Reason, "mirror blocked before solve" );
			request.Mode = AlignActionMode.NudgeMove;
			AlignBuildGuard.Install( ( who, go, duplicate ) =>
			{
				if ( guard is not null && !guard( who, go, duplicate ) ) return false;
				if ( go == root && unblock is null ) unblock = AlignGameItems.Restrict( new[] { "align" } );
				return true;
			} );
			check.Equal( "align.refuse.unavailable", AlignActions.Act( caller, request ).Reason, "restriction during authorization" );
			check.True( unblock is not null, "allowed nudge reached commit guard" );
			check.Equal( "align.refuse.unavailable", AlignServerHost.Pick( caller, new AlignPickRequest() ), "pick veto" );
			check.Equal( "align.refuse.unavailable", AlignServerHost.Edit( caller ), "edit veto" );
			check.Equal( "align.refuse.unavailable", AlignServerHost.Average( caller, request.Constructs ), "average veto" );
			check.Equal( "align.refuse.unavailable", AlignServerHost.Act( caller, request ).Reason, "action veto" );
			check.Equal( before, AlignServerHost.Undo().Count, "no new undo" );
			check.Near( start, root.WorldPosition, 0.0001f, "no movement" );
			body.DeleteChildren( true );
			tool.BuildSettingsSheet( body );
			check.True( !body.Children.OfType<AlignConstructSheet>().Any(), "no disabled settings" );
		}
		finally
		{
			AlignBuildGuard.Install( guard );
			unblock?.Invoke();
			restore();
			body?.Delete( true );
			holder.DestroyImmediate();
			root.DestroyImmediate();
		}
		check.True( AlignActionRequest.Permitted( AlignActionMode.Mirror ), "temporary scopes released" );
		return check.Result();
	}
}
