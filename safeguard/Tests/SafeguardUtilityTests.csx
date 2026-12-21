using Sandbox.UI;

/// <summary>Exercise a detached Utility page with local replies only. Never send or apply a rule.</summary>
public static class SafeguardUtilityTests
{
	static bool Has( Panel panel, string style ) => panel.Descendants.Any( p => p.HasClass( style ) );
	static bool Rule( Panel panel, string text ) => panel.Descendants.Any( p =>
		p.HasClass( "sg-rule" ) && p.Descendants.OfType<Label>().Any( label => label.Text == text ) );

	public static string Run()
	{
		if ( !Networking.IsHost || Connection.Local == null || !Connection.Local.IsHost ||
			Connection.Local.Id == Guid.Empty ) return "Requires a signed-in local host";

		var check = new SafeguardCheck();
		var page = new SafeguardUtilityPage();
		try
		{
			const string reply = "\ntarget=empty\nresult=ok\nSeconds=300\nLimit=8\nGhosting=1\nThrowLimit=1\nGuards=1\nPickups=1\n";
			var names = new[] { "Grant duration (s)", "Spawn and hold", "Limit throws", "Enable guards", "Manage pickups" };
			page.Display( "admin=1" + reply );
			for ( int section = 0; section < names.Length; ++section )
			{
				page.AdminSection( section );
				check.True( Has( page, "sg-admin" ), "Host admin controls " + section );
				for ( int i = 0; i < names.Length; ++i )
					check.Equal( section == i, Rule( page, names[i] ), "Section " + section + " shows only its own rules including " + names[i] );
				if ( section == 0 ) check.True( Rule( page, "Recipient limit" ), "Limit setting" );
			}

			page.Display( "admin=0" + reply );
			check.True( !Has( page, "sg-admin" ) && !Has( page, "sg-rule" ), "Admin downgrade removes controls despite echoed rules" );
			check.True( Has( page, "sg-clear" ), "Regular sharing view survives admin downgrade" );
		}
		finally { page.Delete( true ); }
		return check.Result();
	}
}
