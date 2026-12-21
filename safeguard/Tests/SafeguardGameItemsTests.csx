/// <summary>Temporary per-game restrictions must hide stale controls and deny direct host requests.</summary>
public static class SafeguardGameItemsTests
{
	public static string Run()
	{
		var actor = Connection.Local;
		if ( !Networking.IsHost || actor == null || Connection.All.Count() != 1 ||
			!Permissions.Has( actor, Permissions.Admin ) ) return "Requires a solo admin host";
		var check = new SafeguardCheck();
		var page = new SafeguardUtilityPage();
		var host = SafeguardHost.For( Game.ActiveScene );
		var empty = Guid.Empty;
		var seconds = host.Seconds;
		var enabled = host.Physics.Rules.Enabled;
		try
		{
			var original = SafeguardUtilities.Handle( actor, "read", empty, empty, "", 0 );
			page.Display( original );
			check.True( page.IsPageVisible() && Has( page, "sg-player" ) && Has( page, "sg-admin" ), "Both items by default" );
			var restoreSharing = SafeguardGameItems.Restrict( new[] { "sharing" } );
			try
			{
				page.Display( original );
				check.True( !Has( page, "sg-player" ) && !Has( page, "sg-clear" ) && Has( page, "sg-rule" ), "Server opens without sharing" );
				var read = SafeguardUtilities.Handle( actor, "read", empty, empty, "", 0 );
				check.True( read.Contains( "admin=1" ) && read.Contains( "target=\n" ) && !read.Contains( "prop." ) &&
					!read.Contains( "trust." ), "No sharing snapshot" );
				check.True( SafeguardUtilities.Handle( actor, "clear", empty, empty, "", 0 ) == SafeguardMenu.Denied &&
					SafeguardUtilities.Handle( actor, "prop", Guid.NewGuid(), Guid.NewGuid(), "locks", 1 ) == SafeguardMenu.Denied &&
					SafeguardUtilities.Handle( actor, "trust", empty, Guid.NewGuid(), "collisions", 0 ) == SafeguardMenu.Denied,
					"All sharing requests denied before targeting" );
				var restoreBoth = SafeguardGameItems.Restrict( new[] { "server" } );
				try
				{
					page.Display( original );
					check.True( !page.IsPageVisible() && !Has( page, "sg-btn" ) &&
						SafeguardUtilities.Handle( actor, "read", empty, empty, "", 0 ) == SafeguardMenu.Denied, "No items or snapshot" );
				}
				finally { restoreBoth(); }
				check.True( !SafeguardGameItems.Allows( "sharing" ), "Nested scope preserves outer restriction" );
			}
			finally { restoreSharing(); }
			var restoreServer = SafeguardGameItems.Restrict( new[] { "server" } );
			try
			{
				page.Display( original );
				page.AdminSection( 0 );
				check.True( Has( page, "sg-clear" ) && !Has( page, "sg-admin" ) && !Has( page, "sg-rule" ), "No stale admin controls" );
				var read = SafeguardUtilities.Handle( actor, "read", empty, empty, "", 0 );
				check.True( read.Contains( "admin=0" ) && !read.Contains( "Seconds=" ) && read.Contains( "result=ok" ), "Sharing only" );
				check.True( SafeguardUtilities.Handle( actor, "rule", empty, empty, "Seconds", seconds == 1 ? 2 : 1 ) ==
					SafeguardMenu.Denied && host.Seconds == seconds && host.Physics.Rules.Enabled == enabled, "No admin override" );
			}
			finally { restoreServer(); }
			check.True( SafeguardGameItems.Allows( "sharing" ) && SafeguardGameItems.Allows( "server" ), "Restored both items" );
		}
		finally
		{
			host.Seconds = seconds;
			page.Delete( true );
		}
		return check.Result();
	}

	static bool Has( SafeguardUtilityPage page, string style ) => page.Descendants.Any( p => p.HasClass( style ) );
}
