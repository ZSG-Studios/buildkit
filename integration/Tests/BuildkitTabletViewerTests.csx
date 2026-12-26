/// <summary>Exercise the optional game-context provider and page boundaries in a solo host scene.</summary>
public static class BuildkitTabletViewerTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var hooks = AccessTabletHooks.State();
		if ( hooks.Count == null || hooks.Close == null || hooks.Caption == null || hooks.Picture == null )
			return "Camera provider unavailable";
		check.Equal( CircuitMonitorView.ViewerLimit, AccessTabletView.PageSize, "One shared capture budget" );
		check.Equal( 0, AccessTabletView.Pages( 0 ), "Empty" );
		check.Equal( 1, AccessTabletView.Pages( 2 ), "Full first page" );
		check.Equal( 2, AccessTabletView.Pages( 3 ), "Odd last page" );
		check.Equal( 0, AccessTabletView.Advance( 1, 1, 3 ), "Next wraps" );
		check.Equal( 1, AccessTabletView.Advance( 5, 0, 3 ), "Removed camera clamps page" );
		var rig = new CircuitTestRig();
		var viewer = rig.Object( "tablet_test" ).AddComponent<AccessTabletView>();
		try
		{
			var feed = (CircuitFeedCamera)rig.Spawn( "display.camera" );
			check.True( !CircuitFeedViewer.Owned( feed ), "Unowned source excluded" );
			Ownable.Set( feed.GameObject, Connection.Local );
			feed.GameObject.AddComponent<ModelRenderer>().Model = Model.Load( CircuitField.Root + "cctv.vmdl" );
			feed.RunEvaluate();
			// An earlier test may have reloaded scripts. The camera above published fresh functions.
			hooks = AccessTabletHooks.State();
			check.True( CircuitMonitorView.Live( feed ), "Owner has a live pose" );
			hooks.Close( viewer );
			var count = hooks.Count();
			int found = -1;
			for ( int index = 0; index < count; index++ )
				if ( hooks.Caption( index / 2, index % 2 ) == "#" + feed.WireUUID.Substring( 0, 8 ) ) found = index;
			if ( found < 0 ) return "Owned source missing from viewer";
			feed.WireLabel = "Loading dock";
			check.Equal( "Loading dock", hooks.Caption( found / 2, found % 2 ), "Custom label" );
			feed.Broadcasting = false;
			check.True( !CircuitMonitorView.Live( feed ) && hooks.Picture( viewer, found / 2, found % 2 ) == null,
				"Off cannot keep a live picture" );
			feed.Enabled = false;
			check.Equal( "", hooks.Caption( found / 2, found % 2 ), "Disabled source rejected before rescan" );
			check.Equal( "", hooks.Caption( -1, 0 ), "Invalid page" );
			check.Equal( "", hooks.Caption( 0, 2 ), "Invalid slot" );
		}
		finally
		{
			hooks.Close( viewer );
			rig.Dispose();
		}
		return check.Result();
	}
}
