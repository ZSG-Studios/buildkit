/// <summary>
/// The display components' host logic: lamp and indicator state and tint, the text, console and
/// digital screens' contents, and the sound emitter's path check and rate limit.
/// </summary>
public static class CircuitDisplayComponentTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		try
		{
			// Lamp and indicator contents with their send rate off; the rate itself is in CircuitDisplayRateTests.
			limits.IndicatorUpdatesPerSecond = 0;
			Lamp( check, rig );
			Indicator( check, rig );
			limits.IndicatorUpdatesPerSecond = new CircuitComponentLimits().IndicatorUpdatesPerSecond;

			// The contents first, with the screens' update rate off; then the rate itself.
			limits.ScreenUpdatesPerSecond = 0;
			TextScreen( check, rig );
			ConsoleScreen( check, rig );
			DigitalScreen( check, rig );
			limits.ScreenUpdatesPerSecond = new CircuitComponentLimits().ScreenUpdatesPerSecond;
			ScreenRate( check, rig );
			Sound( check, rig );
		}
		finally
		{
			limits.Reset();
			CircuitLimits.Reset();
			rig.Dispose();
		}

		return check.Result();
	}

	// A screen sends at most ScreenUpdatesPerSecond updates a second (the newest content wins), and
	// one owner's screens share DisplayCharsPerPlayerPerSecond characters a second.
	static void ScreenRate( CircuitCheck check, CircuitTestRig rig )
	{
		var limits = CircuitHost.Limits();
		var screen = (CircuitTextScreen)rig.Spawn( "display.text_screen" );
		var rate = limits.ScreenUpdatesPerSecond;
		var sends = screen.Sends;
		var now = Time.NowDouble;
		for ( var i = 0; i < 100; i++ )
		{
			rig.Feed( screen, "Value", i + 1.0 );
			screen.Send( now + i * 0.001 );
		}

		check.True( screen.Sends - sends <= rate + 1, $"100 changes in a tenth of a second send at most {rate + 1} updates ({screen.Sends - sends})" );
		check.Equal( "100", screen.Showing, "the newest content is waiting" );
		check.True( screen.Send( now + 1 ), "and goes out once the rate allows" );
		check.Equal( "100", screen.Shown, "the newest content is shown" );

		var digital = (CircuitDigitalScreen)rig.Spawn( "display.digital_screen" );
		digital.Resolution = 4;
		var digitalSends = digital.Sends;
		for ( var i = 0; i < 50; i++ )
		{
			rig.Feed( digital, "X", (double)(i % 4) );
			rig.Feed( digital, "Draw", i % 2 == 0 );
			digital.Send( now + i * 0.001 );
		}

		check.True( digital.Sends - digitalSends <= rate + 1, $"a drawing loop sends at most {rate + 1} pictures in a tenth of a second ({digital.Sends - digitalSends})" );

		// The drawing screen still has a picture waiting; it would share the owner's characters.
		digital.GameObject.Enabled = false;
		CircuitLimits.Reset();
		var chars = limits.DisplayCharsPerPlayerPerSecond;
		try
		{
			limits.DisplayCharsPerPlayerPerSecond = 10;
			limits.ScreenUpdatesPerSecond = 0;
			rig.Feed( screen, "Text", "12345678" );
			check.Equal( "12345678", screen.Shown, "8 characters fit the owner's 10 a second" );
			rig.Feed( screen, "Text", "abcdefgh" );
			check.Equal( "12345678", screen.Shown, "8 more in the same second wait" );
			check.Equal( "abcdefgh", screen.Showing, "and are kept for later" );
		}
		finally
		{
			limits.DisplayCharsPerPlayerPerSecond = chars;
			limits.ScreenUpdatesPerSecond = rate;
			CircuitLimits.Reset();
		}
	}

	static void Lamp( CircuitCheck check, CircuitTestRig rig )
	{
		var lamp = (CircuitLamp)rig.Spawn( "display.lamp" );
		var light = lamp.GameObject.Components.Get<PointLight>( FindMode.EverythingInSelf );
		check.True( light is not null, "a lamp brings its light" );

		lamp.Colour = Color.Red;
		CircuitSystem.Step( 0 );
		lamp.Show();
		check.True( !lamp.Lit && !light.Enabled, "off until On" );

		rig.Feed( lamp, "On", true );
		lamp.Show();
		check.True( lamp.Lit && light.Enabled, "On lights it" );
		check.True( lamp.Tint == Color.Red, "in its colour while the Color input is black" );

		rig.Feed( lamp, "Color", new Vector3( 0, 255, 510 ) );
		check.True( lamp.Tint == new Color( 0, 1, 1 ), "the Color input wins, clamped to 0-255" );

		lamp.Radius = 100000;
		check.Equal( 1024f, lamp.Radius, "radius is clamped" );
		lamp.Brightness = float.PositiveInfinity;
		check.Equal( 1f, lamp.Brightness, "a non-finite brightness is refused" );

		rig.Feed( lamp, "On", false );
		lamp.Show();
		check.True( !light.Enabled, "off again" );
	}

	static void Indicator( CircuitCheck check, CircuitTestRig rig )
	{
		var indicator = (CircuitIndicator)rig.Spawn( "display.indicator" );
		indicator.OffValue = 0;
		indicator.OnValue = 10;
		indicator.OffColor = Color.Black;
		indicator.OnColor = Color.White;

		rig.Feed( indicator, "A", 5.0 );
		check.Near( 0.5f, indicator.Level, 0.003f, "halfway between the values (in 1/255 steps)" );
		check.Near( 0.5f, indicator.Current.r, 0.003f, "is halfway between the colours" );
		rig.Feed( indicator, "A", 50.0 );
		check.Equal( 1f, indicator.Level, "beyond the on value is fully on" );
		rig.Feed( indicator, "A", -50.0 );
		check.Equal( 0f, indicator.Level, "below the off value is fully off" );

		indicator.OnValue = 0;
		rig.Feed( indicator, "A", 0.0 );
		check.Equal( 1f, indicator.Level, "equal values: at or above is on" );
	}

	static void TextScreen( CircuitCheck check, CircuitTestRig rig )
	{
		var screen = (CircuitTextScreen)rig.Spawn( "display.text_screen" );
		rig.Feed( screen, "Value", 12.5 );
		check.Equal( "12.5", screen.Shown, "with no text it shows Value" );
		rig.Feed( screen, "Text", "hi" );
		check.Equal( "hi", screen.Shown, "text wins" );
		rig.Feed( screen, "Text", new string( 'x', 3000 ) );
		check.Equal( CircuitScreen.MaxShown, screen.Shown.Length, "long text is cut" );
		screen.TextSize = 1000;
		check.Equal( 64f, screen.TextSize, "text size is clamped" );
	}

	static void ConsoleScreen( CircuitCheck check, CircuitTestRig rig )
	{
		var console = (CircuitConsoleScreen)rig.Spawn( "display.console_screen" );
		console.Lines = 2;

		rig.Feed( console, "Text", "one" );
		check.Equal( 0, console.Written.Count, "nothing until Write" );
		rig.Feed( console, "Write", true );
		rig.Feed( console, "Text", "two" );
		check.Equal( 1, console.Written.Count, "one line per Write, not per text change" );
		rig.Feed( console, "Write", false );
		rig.Feed( console, "Write", true );
		rig.Feed( console, "Write", false );
		rig.Feed( console, "Text", "three" );
		rig.Feed( console, "Write", true );
		check.Equal( "two\nthree", console.Shown, "the oldest line scrolls off past Lines" );
		console.Lines = 1;
		CircuitSystem.Step( 0.02f );
		check.Equal( "three", console.Shown, "reducing Lines republishes the idle console without another Write" );

		rig.Feed( console, "Clear", true );
		check.Equal( "", console.Shown, "Clear empties it" );

		rig.Feed( console, "Write", false );
		rig.Feed( console, "Clear", false );
		rig.Feed( console, "Text", new string( 'y', 500 ) );
		rig.Feed( console, "Write", true );
		check.Equal( CircuitConsoleScreen.MaxLineLength, console.Written[0].Length, "long lines are cut" );
		console.Lines = 99;
		check.Equal( 16, console.Lines, "lines are clamped" );
	}

	static void DigitalScreen( CircuitCheck check, CircuitTestRig rig )
	{
		var screen = (CircuitDigitalScreen)rig.Spawn( "display.digital_screen" );
		screen.Resolution = 4;
		check.Equal( 16 * 4, screen.Picture.Length, "a 4x4 picture is 16 pixels of 3 bytes in base64 (4 characters each)" );

		rig.Feed( screen, "X", 2.0 );
		rig.Feed( screen, "Y", 1.0 );
		rig.Feed( screen, "Color", new Vector3( 255, 128, 0 ) );
		check.Equal( 0, screen.Pixel( 2, 1 ), "nothing drawn until Draw" );
		rig.Feed( screen, "Draw", true );
		check.Equal( 0xff8000, screen.Pixel( 2, 1 ), "Draw sets the pixel" );
		check.Equal( 0xff8000, CircuitDigitalScreen.Decode( screen.Picture )[1 * 4 + 2], "and the synced picture" );
		var replica = (CircuitDigitalScreen)rig.Spawn( "display.digital_screen" );
		check.Equal( 0, replica.PublishedPixel( 0, 0 ), "a new display starts blank" );
		replica.Picture = screen.Picture;
		check.Equal( 0xff8000, replica.PublishedPixel( 2, 1 ), "a snapshot restores the pixel before settings arrive" );
		check.Equal( -1, replica.PublishedPixel( 4, 1 ), "the frame sets its own bounds" );
		var sends = screen.Sends;
		rig.Feed( screen, "Draw", false );
		rig.Feed( screen, "Draw", true );
		check.Equal( sends, screen.Sends, "drawing an unchanged pixel needs no extra publication" );

		var pixels = new[] { 0, 0xffffff, 0x123456, 0xabcdef };
		check.True( CircuitDigitalScreen.Decode( CircuitDigitalScreen.Encode( pixels ) ).SequenceEqual( pixels ), "a picture decodes to what was encoded" );
		check.Equal( 32 * 32 * 4, CircuitDigitalScreen.Encode( new int[32 * 32] ).Length, "a 32x32 picture is 4096 characters (6144 as hex)" );

		rig.Feed( screen, "Draw", false );
		rig.Feed( screen, "X", 99.0 );
		rig.Feed( screen, "Draw", true );
		check.Equal( -1, screen.Pixel( 99, 1 ), "off-screen pixels don't exist" );

		rig.Feed( screen, "Clear", true );
		check.Equal( 0, screen.Pixel( 2, 1 ), "Clear blanks it" );
		replica.Picture = screen.Picture;
		check.Equal( 0, replica.PublishedPixel( 2, 1 ), "a same-size clear replaces the cached snapshot" );
		check.Equal( 0x0000ff, CircuitDigitalScreen.Pack( new Vector3( -5, 0, 999 ) ), "colours are clamped" );

		screen.Resolution = 1000;
		check.Equal( CircuitDigitalScreen.MaxResolution, screen.Resolution, "resolution is clamped" );
	}

	static void Sound( CircuitCheck check, CircuitTestRig rig )
	{
		check.True( CircuitSoundEmitter.Allowed( "sounds/ui/ui.select.sound" ), "a .sound path is allowed" );
		check.True( !CircuitSoundEmitter.Allowed( "sounds/x.vsnd" ), "other files aren't" );
		check.True( !CircuitSoundEmitter.Allowed( "../secret.sound" ), "nor paths leaving the game's files" );
		check.True( !CircuitSoundEmitter.Allowed( "c:/x.sound" ), "nor drives" );
		check.True( !CircuitSoundEmitter.Allowed( new string( 'a', 300 ) + ".sound" ), "nor long paths" );

		var emitter = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
		var before = emitter.Sound;
		emitter.Sound = "../x.sound";
		check.Equal( before, emitter.Sound, "a refused path keeps the old one" );

		var rate = CircuitHost.Limits().SoundsPerSecond;
		var played = 0;
		for ( var i = 0; i < rate + 3; i++ )
		{
			if ( emitter.Start( 1000 ) ) played++;
		}

		check.Equal( rate, played, "the host plays at most SoundsPerSecond a second" );
		check.True( emitter.Start( 1001 ), "and more a second later" );

		// All of one owner's emitters share SoundsPerPlayerPerSecond.
		var limits = CircuitHost.Limits();
		var perPlayer = limits.SoundsPerPlayerPerSecond;
		try
		{
			CircuitLimits.Reset();
			limits.SoundsPerPlayerPerSecond = 3;
			var other = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
			var first = emitter.Start( 2000 ) && emitter.Start( 2000 ) && other.Start( 2000 );
			check.True( first, "three sounds from two emitters fit" );
			check.True( !other.Start( 2000 ) && !emitter.Start( 2000 ), "a fourth from either doesn't" );
			check.True( other.Start( 2001 ), "a second later it does" );
		}
		finally
		{
			limits.SoundsPerPlayerPerSecond = perPlayer;
			CircuitLimits.Reset();
		}

		var count = emitter.Played;
		rig.Feed( emitter, "Play", true );
		check.Equal( count + 1, emitter.Played, "Play turning on plays it" );
		rig.Feed( emitter, "Volume", 0.5 );
		check.Equal( count + 1, emitter.Played, "holding Play doesn't replay" );
		emitter.Volume = 7;
		check.Equal( 1f, emitter.Volume, "volume is clamped" );
		emitter.Pitch = 0;
		check.Equal( 0.5f, emitter.Pitch, "pitch is clamped" );
	}
}
