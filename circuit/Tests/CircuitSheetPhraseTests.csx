using Sandbox.UI;

// Exercise the normal engine path and an exact raw label without changing the active locale.
public static class CircuitSheetPhraseTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var native = new Label();
		var caption = new Label();
		var raw = new Label();
		try
		{
			raw.Tokenize = false;
			CircuitSheetPhrase.Set( raw, "#circuit.edit.ports" );
			check.Equal( "New ports", raw.Text, "unresolved edit caption" );
			CircuitSheetPhrase.Set( raw, "#circuit.mode.monitor" );
			check.Equal( "Video", raw.Text, "reused label changes mode" );
			CircuitSheetPhrase.Set( raw, "#circuit.edit.ports" );
			check.Equal( "New ports", raw.Text, "reused label returns to edit" );

			native.Text = "#circuit.setting.port_names";
			CircuitSheetPhrase.Set( caption, "#circuit.setting.port_names" );
			check.Equal( native.Text, caption.Text, "unlisted native caption" );
			caption.Text = "Ranger";
			CircuitSheetPhrase.Set( caption, "#circuit.component.ranger" );
			check.Equal( "Range Sensor", caption.Text, "replace cached caption" );
			check.Equal( "Motion Sensor", CircuitSheetPhrase.Resolve( "#circuit.component.gps" ), "current sensor" );
			check.Equal( "Media", CircuitSheetPhrase.Resolve( "#circuit.category.display" ), "current category" );
			check.Equal( "Video", CircuitSheetPhrase.Resolve( "#circuit.mode.monitor" ), "English mode" );
			foreach ( var key in new[] { "#circuit.refuse.confirm_change", "#circuit.refuse.confirm_pair",
				"#circuit.refuse.confirm_weld", "#circuit.refuse.chip_layout" } )
			{
				CircuitSheetPhrase.Set( raw, key );
				check.Equal( key, raw.Text, "warning stays on receipt path " + key );
			}
			raw.Text = "A 12 {count}";
			foreach ( var value in new[] { "circuit.edit.ports", "A #circuit.edit.ports", "#other.name", "", null } )
			{
				CircuitSheetPhrase.Set( raw, value );
				check.Equal( "A 12 {count}", raw.Text, "reject unmarked or unrelated input" );
				check.Equal( value, CircuitSheetPhrase.Resolve( value ), "preserve non-caption text" );
			}
			return check.Result();
		}
		finally
		{
			native.Delete( true );
			caption.Delete( true );
			raw.Delete( true );
		}
	}
}
