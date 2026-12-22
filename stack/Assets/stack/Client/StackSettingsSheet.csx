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
		StyleSheet.Parse( @"
			.stack-sheet {
				// On narrow sheets the control wraps below the label.
				UISheet.stack-settings .sheet-row {
					flex-wrap: wrap;
					padding: 2px 0;
					gap: 4px;
					> .label {
						width: 32%;
						min-width: 104px;
						padding-right: 0;
						white-space: normal;
						text-overflow: clip;
					}
					> .control { flex-basis: 140px; }
				}
			}", true );
		StyleSheet.Load( "/stack/Client/StackOffsetPanel.scss" );
		AddChild<StackOffsetPanel>().Bind( tool );
		var settings = AddChild<UISheet>( "stack-settings" );
		var standard = new StackStandardSettings( tool );
		var fields = Game.TypeLibrary.GetSerializedObject( standard )
			.Where( p => UISheet.PropertiesAndButtons( p ) ).ToList();
		// Scripts cannot read property names. StackStandardSettings declares Weld and
		// NoCollide at indices 5 and 6. Remove from the end, retaining saved values
		// that the player needs to turn off. Never guess if the field list changes.
		if ( fields.Count == 10 )
		{
			if ( !tool.NoCollide && !StackGameItems.Allows( "nocollide" ) ) fields.RemoveAt( 6 );
			if ( tool.Weld == StackWeld.None && !StackGameItems.Allows( "weld" ) ) fields.RemoveAt( 5 );
		}
		settings.Target = fields;
	}
}
