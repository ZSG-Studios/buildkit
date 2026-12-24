/// <summary>
/// Sandbox's preset bar captures and applies the tool's settings: the whole design travels in one.
/// Nothing is written to disk.
/// </summary>
public static class SignPresetTests
{
	public static string Run()
	{
		var check = new SignCheck();
		var holder = new GameObject( true, "sign_test_preset" );
		var tool = holder.AddComponent<SignTool>( false );

		try
		{
			var design = tool.Editable();
			design.Lines[0].Text = "Preset sign";
			design.Lines.Add( new SignLine { Text = "Second", Effect = SignEffect.Pulse } );
			design.TwoSided = true;
			tool.Store( design );
			var saved = ToolPresetSettings.Capture( tool );
			check.True( saved.ContainsKey( "Design" ), "a preset holds the design" );

			tool.Store( SignDesign.Default() );
			ToolPresetSettings.Apply( tool, saved );
			var back = tool.Current();
			check.Equal( 2, back.Lines.Count, "both lines come back" );
			check.Equal( "Preset sign", back.Lines[0].Text, "with their text" );
			check.True( back.TwoSided && back.Lines[1].Effect == SignEffect.Pulse, "and their settings" );
		}
		finally
		{
			holder.DestroyImmediate();
		}
		return check.Result();
	}
}
