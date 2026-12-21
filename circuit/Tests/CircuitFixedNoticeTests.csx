using Sandbox.UI;

/// <summary>Pin the wire IDs and verify that parameterized or unrelated refusals stay native.</summary>
public static class CircuitFixedNoticeTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var names = new[] { "clearance", "door_busy", "door_fit", "door_same", "meter_range",
			"native_links", "paint", "preview_limit", "stale_preview", "model_missing" };
		var empty = new Dictionary<string, string>();
		var tokens = new Dictionary<string, string> { ["count"] = "7" };
		var native = new Label();
		try
		{
			for ( int i = 0; i < names.Length; i++ )
			{
				var reason = "circuit.refuse." + names[i];
				check.Equal( i + 1, CircuitFixedNotice.Code( reason ), reason + " fixed id" );
				check.Equal( i + 1, CircuitFixedNotice.Code( reason, empty ), reason + " empty dictionary" );
				check.Equal( reason, CircuitFixedNotice.Reason( i + 1 ), reason + " decoder" );
				check.Equal( 0, CircuitFixedNotice.Code( reason, tokens ), reason + " keep tokens" );
				check.Equal( 0, CircuitFixedNotice.Code( "#" + reason ), reason + " marked key" );
				native.Text = "#" + reason;
				var value = CircuitSheetPhrase.Resolve( "#" + reason );
				check.True( !string.IsNullOrWhiteSpace( value ) && value != reason && value != "#" + reason,
					reason + " readable on this recipient" );
				if ( native.Text != reason && native.Text != "#" + reason )
					check.Equal( native.Text, value, reason + " preserve local translation" );
			}
			foreach ( var code in new[] { int.MinValue, -1, 0, 11, int.MaxValue } )
				check.Equal( null, CircuitFixedNotice.Reason( code ), "reject code " + code );
			foreach ( var other in new[] { null, "", "circuit.refuse.unknown", "circuit.refuse.not_yours",
				"circuit.refuse.confirm_change", "circuit.refuse.confirm_pair", "circuit.refuse.confirm_weld",
				"circuit.refuse.chip_layout", "circuit.refuse.Clearance", "circuit.refuse.paint " } )
				check.Equal( 0, CircuitFixedNotice.Code( other ), "native path " + other );
			check.Equal( "7", tokens["count"], "keep caller dictionary intact" );
			check.Equal( 0, empty.Count, "empty dictionary still empty" );
			return check.Result();
		}
		finally { native.Delete( true ); }
	}
}
