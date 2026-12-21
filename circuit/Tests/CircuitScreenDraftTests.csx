using System.Text.Json.Nodes;

/// <summary>Exercise the same draft setters and mode changes as the Components sheet.</summary>
public static class CircuitScreenDraftTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var place = new CircuitPlacer( false );
		place.Choose( "display.console_screen" );
		var console = CircuitPartSettings.For( place ) as CircuitConsoleScreenDraft;
		if ( console is null ) return "missing Console draft";
		console.Colour = Color.Red;
		console.TextSize = 23;
		console.Lines = 4;
		place.TvScale = 1.75f;
		var same = place.Settings;
		place.Choose( "display.console_screen" );
		check.Equal( same, place.Settings, "same mode retains Lines too" );

		Choose( check, place, "display.text_screen", Color.Red, 23, 1.75f );
		console.Lines = 12;
		console.Colour = Color.Blue;
		Appearance( check, place, Color.Red, 23, "stale Console controls cannot change Text" );
		var text = CircuitPartSettings.For( place ) as CircuitScreenDraft;
		if ( text is null ) return "missing Text draft";
		text.Colour = Color.Blue;
		text.TextSize = 31;
		place.TvScale = 0.75f;
		foreach ( var id in new[] { "display.gauge", "display.progress", "display.graph" } )
		{
			Choose( check, place, id, Color.Blue, 31, 0.75f );
			var meter = CircuitPartSettings.For( place ) as CircuitMeterDraft;
			if ( meter is null ) return "missing meter draft " + id;
			check.True( meter.Minimum == 0 && meter.Maximum == 100 && meter.Units == "", id + " fresh range and units" );
			meter.Minimum = -12;
			meter.Maximum = 88;
			meter.Units = "km";
		}

		Choose( check, place, "display.monitor", Color.Blue, 31, 0.75f );
		Choose( check, place, "display.digital_screen", Color.Blue, 31, 0.75f );
		var pixels = CircuitPartSettings.For( place ) as CircuitDigitalScreenDraft;
		if ( pixels is null ) return "missing Pixels draft";
		pixels.Width = 96;
		pixels.Resolution = 24;
		Choose( check, place, "display.console_screen", Color.Blue, 31, 0.75f );
		check.Equal( 8, console.Lines, "old console line count does not return" );

		place.Choose( "display.monitor" );
		place.ResetSettings();
		Defaults( check, place, "reset while on Video" );
		place.Choose( "display.text_screen" );
		Defaults( check, place, "no appearance resurrected after reset" );
		text.TextSize = 28;
		text.Colour = Color.Red;
		place.TvScale = 2f;
		Choose( check, place, "display.digital_screen", Color.Red, 28, 2f );
		place.Choose( "display.lamp" );
		check.Equal( "display.lamp", place.Entry, "leave the Screen family" );
		Defaults( check, place, "Light cannot inherit Screen settings" );
		place.Choose( "display.console_screen" );
		Defaults( check, place, "returning to Screen starts fresh" );

		// Replacing the entry and snapshot through the public tool properties is distinct
		// from Choose. A newly copied Pixels preset has no text appearance of its own.
		console.Colour = Color.Blue;
		console.TextSize = 29;
		place.TvScale = 1.5f;
		Choose( check, place, "display.monitor", Color.Blue, 29, 1.5f );
		place.Entry = "display.digital_screen";
		place.TvScale = 1.25f;
		place.Settings = "{\"Width\":96,\"Resolution\":24}";
		place.Choose( "display.text_screen" );
		check.True( place.Settings is null && place.ResetHint is null && place.TvScale == 1.25f &&
			text.Colour == Color.White && text.TextSize == 16f, "new Pixels copy replaces held styling and retains its own scale" );

		// A partial replacement must not merge a previous Colour, range or display content.
		text.Colour = Color.Red;
		text.TextSize = 32;
		place.Settings = "{\"TextSize\":19,\"Shown\":\"old\",\"Minimum\":2,\"Units\":\"m\",\"Lines\":3}";
		place.Choose( "display.graph" );
		var graph = CircuitPartSettings.For( place ) as CircuitMeterDraft;
		check.True( graph is not null && graph.TextSize == 19f && graph.Colour == Color.White &&
			!string.IsNullOrEmpty( place.Settings ) && JsonNode.Parse( place.Settings ).AsObject().Count == 1,
			"new Text snapshot transfers only its own size" );
		place.ResetSettings();
		Defaults( check, place, "reset active Graph" );
		return check.Result();
	}

	static void Choose( CircuitCheck check, CircuitPlacer place, string id, Color colour, float size, float scale )
	{
		place.Choose( id );
		check.Equal( id, place.Entry, "chosen screen mode" );
		check.Equal( scale, place.TvScale, id + " keeps TV scale" );
		if ( id == "display.monitor" || id == "display.digital_screen" )
			check.True( place.Settings is null && place.ResetHint == "#circuit.hint.reset_settings",
				id + " holds appearance for later without sending text options" );
		else Appearance( check, place, colour, size, id );
	}

	static void Appearance( CircuitCheck check, CircuitPlacer place, Color colour, float size, string label )
	{
		var values = string.IsNullOrEmpty( place.Settings ) ? null : JsonNode.Parse( place.Settings ).AsObject();
		if ( values is null || values["Colour"] is null || values["TextSize"] is null )
		{
			check.True( false, label + " missing shared appearance" );
			return;
		}
		check.True( values.Count == 2, label + " keeps only Colour and TextSize" );
		check.True( Json.FromNode<Color>( values["Colour"] ) == colour, label + " colour" );
		check.Equal( size, Json.FromNode<float>( values["TextSize"] ), label + " size" );
		var draft = CircuitPartSettings.For( place ) as CircuitScreenDraft;
		if ( draft is not null )
			check.True( draft.Colour == colour && draft.TextSize == size, label + " reads shared draft" );
	}

	static void Defaults( CircuitCheck check, CircuitPlacer place, string label )
	{
		check.True( place.Settings is null && place.ResetHint is null && place.TvScale == 1f, label );
		var draft = CircuitPartSettings.For( place ) as CircuitScreenDraft;
		if ( draft is not null )
			check.True( draft.Colour == Color.White && draft.TextSize == 16f, label + " default colour and size" );
	}
}
