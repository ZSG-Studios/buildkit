/// <summary>The sheet's line and screen settings write into the tool's design.</summary>
public static class SignSheetTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var holder = new GameObject( true, "sign_sheet_test" );
		var tool = holder.AddComponent<SignTool>( false );

		try
		{
			var line = new SignLineSettings( tool, 0 );
			line.Text = "Sheet";
			line.Size = 20f;
			line.Bold = true;
			line.Effect = SignEffect.Rainbow;
			var screen = new SignScreenSettings( tool );
			screen.TwoSided = true;
			screen.Scale = 3f;

			var design = tool.Current();
			check.Equal( "Sheet", design.Lines[0].Text, "text" );
			check.Equal( 20f, design.Lines[0].Size, "size" );
			check.True( design.Lines[0].Bold && design.Lines[0].Effect == SignEffect.Rainbow, "style" );
			check.True( design.TwoSided && design.Scale == 3f, "screen" );
			check.Equal( "Sheet", line.Text, "reads back" );

			var gone = new SignLineSettings( tool, 7 );
			gone.Text = "nothing";
			check.Equal( 1, tool.Current().Lines.Count, "a removed line isn't written" );

			var fields = Game.TypeLibrary.GetSerializedObject( line ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
			check.Equal( 11, fields.Count, "the line sheet has every setting" );
			var screenFields = Game.TypeLibrary.GetSerializedObject( screen ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
			check.Equal( 10, screenFields.Count, "and the screen sheet" );
			var webFields = Game.TypeLibrary.GetSerializedObject( new SignWebSettings( tool ) ).Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
			check.Equal( 1, webFields.Count, "and the web address" );

			// The panel itself, as the tool menu builds it: a script error in there fails this test.
			var sheet = new SignSheet();
			sheet.Bind( tool );
			check.True( sheet.ChildrenCount >= 7, "the whole panel is built" );
			sheet.Delete( true );
		}
		finally
		{
			holder.DestroyImmediate();
		}
		return check.Result();
	}
}
