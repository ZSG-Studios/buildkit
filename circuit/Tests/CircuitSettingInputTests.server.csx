/// <summary>
/// Memory, Delay, Radio and data connectors carry any kind of value, and screens, lights and the
/// speaker take their settings from wires. Unwired, the setting counts as before.
/// </summary>
public static class CircuitSettingInputTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			AnyValue( check, rig );
			Screens( check, rig );
			Lights( check, rig );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	// A setting input counts only while a wire is in it, so each value goes through a real one.
	static readonly Dictionary<string, CircuitComponent> sources = new();

	static void Wired( CircuitCheck check, CircuitTestRig rig, CircuitComponent part, string input, CircuitValue value )
	{
		var key = part.Id + " " + input;
		if ( !sources.TryGetValue( key, out var memory ) )
		{
			memory = sources[key] = rig.Spawn( "gate.latch", part.WorldPosition + Vector3.Up * 200 );
			Store( rig, memory, value );
			check.Equal( null, rig.Wire( memory, "Out", part, input ), "wired " + input );
		}
		else Store( rig, memory, value );
		rig.Run( 2, 0.02f );
	}

	static void Store( CircuitTestRig rig, CircuitComponent memory, CircuitValue value )
	{
		rig.Feed( memory, "Data", value );
		rig.Feed( memory, "Store", false );
		rig.Feed( memory, "Store", true );
	}

	static void AnyValue( CircuitCheck check, CircuitTestRig rig )
	{
		var memory = rig.Spawn( "gate.latch" );
		rig.Feed( memory, "Data", "hello" );
		rig.Feed( memory, "Store", true );
		check.Equal( "hello", CircuitTestRig.Text( memory ), "Memory keeps text" );
		rig.Feed( memory, "Reset", true );
		check.Equal( CircuitType.Number, memory.Output( "Out" ).Type, "Reset leaves the number 0" );

		var delay = rig.Spawn( "gate.delay" );
		Wired( check, rig, delay, "Seconds", CircuitValue.Of( 0.0 ) );
		rig.Feed( delay, "In", new Vector3( 1, 2, 3 ) );
		check.Equal( new Vector3( 1, 2, 3 ), CircuitTestRig.Vector( delay ), "Delay passes a vector, with the wired time" );

		var plug = rig.Spawn( "comms.plug" );
		rig.Feed( plug, "A", "plugged" );
		check.True( plug.Ports.FindInput( "A" ).Any, "a plug slot takes anything" );
	}

	static void Screens( CircuitCheck check, CircuitTestRig rig )
	{
		var text = (CircuitScreen)rig.Spawn( "display.text_screen" );
		rig.Feed( text, "Text", "lit" );
		check.True( !text.Dark && text.Ink == text.Colour && text.InkSize == text.TextSize, "unwired, a screen is on with its settings" );
		Wired( check, rig, text, "Color", CircuitValue.Of( new Vector3( 255, 0, 0 ) ) );
		Wired( check, rig, text, "TextSize", CircuitValue.Of( 500.0 ) );
		check.Equal( new Color( 1, 0, 0 ), text.Ink, "the wired colour" );
		check.Equal( 64f, text.InkSize, "the wired size keeps the screen's limit" );
		Wired( check, rig, text, "On", CircuitValue.Of( false ) );
		check.True( text.Dark && !CircuitTestRig.Bool( text, "Active" ), "On blanks the screen" );

		var meter = rig.Spawn( "display.progress" );
		Wired( check, rig, meter, "Maximum", CircuitValue.Of( 10.0 ) );
		rig.Feed( meter, "Value", 10.0 );
		check.True( ((CircuitScreen)meter).Showing.Contains( "████████████" ), "a wired maximum scales the bar" );

		var digital = (CircuitDigitalScreen)rig.Spawn( "display.digital_screen" );
		Wired( check, rig, digital, "Width", CircuitValue.Of( 1000.0 ) );
		check.Equal( 256f, digital.WiredWidth, "the wired width keeps the screen's limit" );
		Wired( check, rig, digital, "On", CircuitValue.Of( false ) );
		check.True( digital.Dark, "On blanks a digital screen" );
	}

	static void Lights( CircuitCheck check, CircuitTestRig rig )
	{
		var lamp = (CircuitLamp)rig.Spawn( "display.lamp" );
		Wired( check, rig, lamp, "Brightness", CircuitValue.Of( 100.0 ) );
		Wired( check, rig, lamp, "Radius", CircuitValue.Of( 1.0 ) );
		Wired( check, rig, lamp, "CastLight", CircuitValue.Of( false ) );
		check.True( lamp.WiredBrightness == 10 && lamp.WiredRadius == 16 && lamp.WiredCast == 1, "wired light settings, within limits" );

		lamp.ToggleOn = true;
		Wired( check, rig, lamp, "On", CircuitValue.Of( true ) );
		Wired( check, rig, lamp, "On", CircuitValue.Of( false ) );
		check.True( CircuitTestRig.Bool( lamp, "Active" ), "with Toggle one press leaves the lamp on" );
		Wired( check, rig, lamp, "On", CircuitValue.Of( true ) );
		check.True( !CircuitTestRig.Bool( lamp, "Active" ), "the next press switches it off" );

		var indicator = (CircuitIndicator)rig.Spawn( "display.indicator" );
		rig.Feed( indicator, "A", 1.0 );
		check.True( CircuitTestRig.Bool( indicator, "Active" ), "the indicator follows A" );
		Wired( check, rig, indicator, "On", CircuitValue.Of( false ) );
		check.True( !CircuitTestRig.Bool( indicator, "Active" ), "On switches it off" );
	}
}
