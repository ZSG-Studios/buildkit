using Sandbox.UI;

/// <summary>Keep the preset-backed Sandbox settings alongside the axis controls.</summary>
public sealed class StackSettingsSheet : Panel
{
	public void Bind( StackTool tool )
	{
		AddClass( "stack-sheet" );
		Style.Width = Length.Percent( 100 );
		Style.FlexDirection = FlexDirection.Column;
		Style.FlexShrink = 0;
		StyleSheet.Load( "/stack/Client/StackOffsetPanel.scss" );
		AddChild<StackOffsetPanel>().Bind( tool );
		var settings = AddChild<UISheet>( "stack-settings" );
		var standard = new StackStandardSettings( tool );
		settings.Target = Game.TypeLibrary.GetSerializedObject( standard )
			.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
	}
}
