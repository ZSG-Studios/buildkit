/// <summary>
/// The tool's status line, read by the toolgun HUD every frame, works in every state with plain numbers
/// (the HUD shows status text as it is, and scripts can't translate words): nothing held, a blueprint
/// held (its object count), a download coming in (its percentage), a copy being made (done/total) and a
/// paste running (done/total).
/// </summary>
public static class BlueprintStatusTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -6 );
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var holder = new GameObject( player.GameObject, true, "blueprint_test_status_tool" );
		var tool = holder.AddComponent<BlueprintTool>( false );
		try
		{
			check.True( tool.Status is null, "no status with nothing held" );

			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			var text = world.LastText;

			check.Equal( null, tool.Use( text ), "the tool loads it" );
			check.True( tool.Status is null && tool.CopyCount == 2, "holding shows no bare number; the sheet says how many" );

			// The first half of a download.
			var half = (text.Length + 1) / 2;
			check.Equal( null, tool.Clipboard.Receive( 0, 2, text.Length, text.Substring( 0, half ), 8_000_000 ), "a download starts" );
			check.Equal( "50%", tool.Status?.Primary, "a download shows its progress" );
			tool.Clipboard.Download.Reset();

			tool.PasteTotal = 7;
			tool.PasteDone = 3;
			check.Equal( "3/7", tool.Status?.Primary, "a running paste shows done/total" );

			tool.PasteDone = 7;
			check.True( tool.Status is null, "a finished paste leaves no status" );

			tool.CopyTotal = 9;
			tool.CopyDone = 4;
			check.Equal( "4/9", tool.Status?.Primary, "a running copy shows done/total" );
			check.True( tool.IsCopying, "a copy being made is Copying" );

			tool.CopyDone = 9;
			check.True( tool.Status is null, "a finished copy leaves no status" );
		}
		finally
		{
			holder.DestroyImmediate();
			world.Clean();
		}

		return check.Result();
	}
}
