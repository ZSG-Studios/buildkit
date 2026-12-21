/// <summary>
/// Copy all six display parts through their wires. Check settings, both ends of each
/// grouping pair and separate signal propagation without waiting for network sends.
/// </summary>
public static class BuildkitDisplayBlueprintTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -2 );
		var clock = CircuitClock.State();
		var previous = clock.Override;
		var now = CircuitClock.Now();
		try
		{
			// This fixture checks round-trip state. CircuitBudgetTests measures real work.
			clock.Override = () => now;
			var ids = new[] { "input.constant", "gate.greater", "display.lamp", "display.indicator",
				"display.text_screen", "display.console_screen", "display.digital_screen", "display.sound_emitter" };
			var original = new List<CircuitComponent>();
			for ( var i = 0; i < ids.Length; i++ )
				original.Add( rig.Circuit( ids[i], new Vector3( i % 4 * 80f, i / 4 * 80f, 0f ), "bk_display_" + i ) );

			var source = (CircuitConstant)original[0];
			source.Value = 2;
			source.Message = "ready";
			var lamp = (CircuitLamp)original[2];
			lamp.Colour = Color.Red;
			lamp.Radius = 384;
			lamp.Brightness = 2.5f;
			var indicator = (CircuitIndicator)original[3];
			indicator.OffValue = -2;
			indicator.OnValue = 6;
			indicator.OffColor = Color.Black;
			indicator.OnColor = Color.Red;
			var text = (CircuitTextScreen)original[4];
			text.TextSize = 28;
			text.Colour = Color.Red;
			((CircuitConsoleScreen)original[5]).Lines = 3;
			var digital = (CircuitDigitalScreen)original[6];
			digital.Resolution = 8;
			digital.Width = 96;
			var sound = (CircuitSoundEmitter)original[7];
			sound.Volume = 0.25f;
			sound.Pitch = 1.5f;

			// One incoming wire per target. Only the lamp uses the comparator.
			var inputs = new[] { "", "A", "On", "A", "Text", "Text", "X", "Volume" };
			for ( var i = 1; i < ids.Length; i++ )
				check.Equal( null, rig.Wire( original[i == 2 ? 1 : 0], Output( i ), original[i], inputs[i] ), "wire " + ids[i] );
			CircuitSystem.Step( 0 );
			State( check, original, 2, "ready" );

			var blueprint = rig.Copy( text.GameObject );
			check.True( blueprint is not null, "copy from the text screen succeeds " + rig.LastReason );
			check.Equal( ids.Length, rig.LastCount, "the connected selection reaches every display" );
			if ( blueprint is null ) return check.Result();
			var roots = rig.Paste( new Vector3( 0f, 0f, 500f ) );
			rig.Track( roots );
			check.Equal( ids.Length, roots.Count, "all eight roots paste " + rig.LastReason );
			check.True( original.All( part => !roots.Contains( part.GameObject ) ), "pasted roots are separate" );
			var copy = new List<CircuitComponent>();
			for ( var i = 0; i < ids.Length; i++ )
			{
				var part = BuildkitRig.CircuitOn( roots, "bk_display_" + i );
				check.True( part.IsValid() && part.CatalogId == ids[i], "pasted part " + ids[i] );
				if ( !part.IsValid() || part.CatalogId != ids[i] ) return check.Result();
				copy.Add( part );
			}

			var pasted = (CircuitConstant)copy[0];
			check.True( pasted.Value == 2 && pasted.Message == "ready", "source settings survive" );
			var light = (CircuitLamp)copy[2];
			check.True( light.Colour == Color.Red && light.Radius == 384 && light.Brightness == 2.5f, "lamp settings survive" );
			var gauge = (CircuitIndicator)copy[3];
			check.True( gauge.OffValue == -2 && gauge.OnValue == 6 && gauge.OffColor == Color.Black && gauge.OnColor == Color.Red, "indicator range and colours survive" );
			var label = (CircuitTextScreen)copy[4];
			check.True( label.TextSize == 28 && label.Colour == Color.Red, "text settings survive" );
			check.Equal( 3, ((CircuitConsoleScreen)copy[5]).Lines, "console row count survives" );
			var grid = (CircuitDigitalScreen)copy[6];
			check.True( grid.Resolution == 8 && grid.Width == 96, "digital screen settings survive" );
			var speaker = (CircuitSoundEmitter)copy[7];
			check.True( speaker.Volume == 0.25f && speaker.Pitch == 1.5f, "sound settings survive without playing audio" );

			CircuitSystem.Step( 0 );
			Wiring( check, copy, inputs );
			State( check, copy, 2, "ready" );
			pasted.Value = -2;
			pasted.Message = "copy";
			CircuitSystem.Step( 0 );
			State( check, copy, -2, "copy" );
			State( check, original, 2, "ready" );
			source.Value = 6;
			source.Message = "original";
			text.TextSize = 12;
			CircuitSystem.Step( 0 );
			State( check, original, 6, "original" );
			State( check, copy, -2, "copy" );
			check.Equal( 28f, label.TextSize, "editing the original leaves the copy configured" );
			Wiring( check, original, inputs );
		}
		finally
		{
			clock.Override = previous;
			rig.Clean();
		}

		return check.Result();
	}

	static string Output( int index ) => index == 4 || index == 5 ? "Text" : "Out";

	static void Wiring( BuildkitCheck check, List<CircuitComponent> parts, string[] inputs )
	{
		for ( var i = 1; i < parts.Count; i++ )
		{
			var source = parts[i == 2 ? 1 : 0];
			var target = parts[i];
			var wire = target.WireInto( inputs[i] );
			check.True( target.Wires.Count == 1 && wire is not null && wire.IsLive && wire.Source == source
				&& wire.Output == Output( i ) && wire.Format == 1 && wire.Link is null, "local wire into " + target.CatalogId );
			check.True( Paired( target.GameObject, source.GameObject ) && Paired( source.GameObject, target.GameObject ),
				"both grouping links stay in the same assembly for " + target.CatalogId );
		}
	}

	static bool Paired( GameObject root, GameObject other )
	{
		foreach ( var child in root.Children )
		{
			if ( !child.IsValid() || !child.Tags.Has( CircuitGrouping.Tag ) ) continue;
			var body = child.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
			if ( !body.IsValid() || body.Root != other || !body.Tags.Has( CircuitGrouping.Tag ) ) continue;
			if ( body.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body == child ) return true;
		}
		return false;
	}

	static void State( BuildkitCheck check, List<CircuitComponent> parts, double value, string message )
	{
		check.Equal( value > 0, ((CircuitLamp)parts[2]).ShowingLit, "comparator drives lamp for " + message );
		check.Near( (float)(value + 2) / 8f, ((CircuitIndicator)parts[3]).Showing, 0.003f, "indicator level for " + message );
		check.Equal( message, ((CircuitTextScreen)parts[4]).Showing, "text screen follows its source" );
		check.Equal( message, parts[5].Input( "Text" )?.Text, "console receives its own text" );
		check.Equal( value, parts[6].Input( "X" )?.Number, "digital screen receives its own coordinate" );
		check.Equal( value, parts[7].Input( "Volume" )?.Number, "emitter receives its own volume input" );
	}
}
