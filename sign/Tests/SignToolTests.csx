/// <summary>
/// The tool's RPC runs the whole chain on the host: tool action, host checks, and the settings
/// the sheet edits. The undo entry itself is Sandbox's, which scripts can't drive.
/// </summary>
public static class SignToolTests
{
	public static string Run()
	{
		var check = new SignCheck();
		SignFixture.Reset();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "sign_test_tool" );
		var tool = holder.AddComponent<SignTool>( false );
		var prop = SignFixture.Prop( player.WorldPosition + new Vector3( 100, 0, 60 ) );
		var before = SignServerHost.All().Count;

		try
		{
			check.True( tool.Current().HasText(), "a fresh tool has something to place" );
			var design = tool.Editable();
			design.Lines[0].Text = "Tool sign";
			tool.Store( design );
			check.Equal( "Tool sign", tool.Current().Lines[0].Text, "the settings are stored in Design" );

			tool.Place( prop, prop.WorldPosition + Vector3.Backward * 25f, Vector3.Backward, Vector3.Forward, tool.Design );
			var screens = SignServerHost.All();
			check.Equal( before + 1, screens.Count, "the RPC placed a screen" );
			var screen = screens.FirstOrDefault( x => x.Current()?.Lines[0].Text == "Tool sign" );
			check.True( screen.IsValid(), "with the tool's text" );
			if ( !screen.IsValid() ) return check.Result();

			design.Lines[0].Text = "Changed";
			tool.Store( design );
			tool.Apply( screen.GameObject, tool.Design );
			check.Equal( "Changed", screen.Current().Lines[0].Text, "update writes onto the screen" );

			var other = SignTool.Find( screen.GameObject.Children.FirstOrDefault() ?? screen.GameObject );
			check.True( other == screen, "a child of the screen finds it" );

			var hooks = SignHost.Hooks();
			var host = hooks.Host;
			hooks.Host = null;
			try
			{
				check.Equal( "sign.refuse.unavailable", tool.ActPlace( SignFixture.Request( prop, design ) ).Reason, "no host hook" );
			}
			finally
			{
				hooks.Host = host;
			}
		}
		finally
		{
			foreach ( var screen in SignServerHost.All() )
				if ( screen.Current()?.Lines[0].Text is "Tool sign" or "Changed" ) screen.GameObject.DestroyImmediate();
			SignFixture.Reset();
			SignFixture.Destroy( prop );
			holder.DestroyImmediate();
		}
		return check.Result();
	}
}
