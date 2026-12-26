/// <summary>What wires show on a screen: in place of the owner's values, inside Sign's limits, and gone with the wire.</summary>
public static class SignWireTests
{
	public static string Run()
	{
		var check = new SignCheck();

		var owner = SignFixture.Design( "Mine" );
		var shown = SignWired.Apply( owner, new SignWired { Text = "one\ntwo\u0007", Colour = new Color( 1f, 0f, 0f ), Brightness = 0.5f, Size = 2f }, 128 );
		check.Equal( "one|two", string.Join( "|", shown.Lines.Select( line => line.Text ) ), "a line per line, control characters gone" );
		check.Equal( new Color( 0.5f, 0f, 0f ), shown.Lines[0].Color, "colour and brightness" );
		check.Equal( 2f, shown.Scale, "size" );
		check.Equal( "Mine", owner.Lines[0].Text, "the owner's design is untouched" );
		check.Equal( 3, SignWired.Apply( owner, new SignWired { Text = "abcdef" }, 3 ).Lines[0].Text.Length, "cut to the line limit" );
		check.Equal( SignDesign.MaxLines, SignWired.Apply( owner, new SignWired { Text = new string( '\n', 40 ) }, 0 ).Lines.Count, "line count" );
		check.True( SignWired.Apply( owner, new SignWired { Shown = false, Number = 1f }, 128 ) is null, "plain values need no design" );

		SignWired All() => new() { Text = "a", Number = 1f, Colour = new Color( 1f, 0f, 0f ), Shown = true, Size = 2f, Brightness = 0.5f, Scroll = 1f };
		check.True( SignWired.Same( All(), All() ), "every field set and equal" );
		check.True( SignWired.Same( new SignWired(), new SignWired() ), "every field unset" );
		check.True( SignWired.Same( null, null ) && !SignWired.Same( null, All() ) && !SignWired.Same( All(), null ), "nothing wired" );
		check.True( !SignWired.Same( All(), new SignWired() ) && !SignWired.Same( new SignWired(), All() ), "set against unset" );
		var changes = new Action<SignWired>[]
		{
			x => x.Text = "b", x => x.Number = 2f, x => x.Colour = new Color( 0f, 1f, 0f ), x => x.Shown = false,
			x => x.Size = 3f, x => x.Brightness = 1f, x => x.Scroll = 2f,
			x => x.Text = null, x => x.Number = null, x => x.Colour = null, x => x.Shown = null,
			x => x.Size = null, x => x.Brightness = null, x => x.Scroll = null
		};
		for ( var i = 0; i < changes.Length; i++ )
		{
			var other = All();
			changes[i]( other );
			check.True( !SignWired.Same( All(), other ) && !SignWired.Same( other, All() ), $"one field differs or is unset: change {i}" );
		}
		SignFixture.Reset();
		var go = SignServerHost.Spawn( Connection.Local, SignFixture.Design( "Mine" ), new Transform( SignFixture.Origin() + Vector3.Left * 700f ), null );
		try
		{
			SignRate.Clear();
			SignServerHost.Policy().MaxRequestsPerSecond = 2;
			var screen = go.GetComponent<SignScreen>();
			var mine = screen.Design;

			SignServerHost.Wire( screen, new SignWired { Text = "A", Shown = false, Number = 7f } );
			check.Equal( "A", screen.ShowingText(), "wired text" );
			check.True( !screen.Visible() && screen.Shown, "wired off, the owner's setting kept" );
			check.Equal( 7f, screen.ShownNumber(), "wired number" );
			check.Equal( mine, screen.Design, "saved design" );

			SignServerHost.Wire( screen, new SignWired { Text = "B" } );
			SignServerHost.Wire( screen, new SignWired { Text = "C" } );
			check.True( screen.WirePending && screen.ShowingText() == "B", "the third write in a second waits" );
			SignServerHost.Wire( screen, new SignWired { Text = "D" } );
			SignRate.Clear();
			screen.WireRetry = 0f;
			SignServerHost.Tick( screen );
			check.Equal( "D", screen.ShowingText(), "only the latest is written" );

			SignServerHost.Wire( screen, null );
			check.Equal( "Mine", screen.ShowingText(), "the owner's text is back" );
			check.True( screen.Visible() && !screen.HasWiredNumber && !screen.WirePending, "nothing wired is left" );

			// The Circuit piece: ports on a standing screen, and a wire's value reaching it.
			if ( Game.TypeLibrary.GetType( "CircuitExtensions" ) is not null )
			{
				var rig = new BuildkitRig( 10 );
				try
				{
					check.True( SignCircuitLoader.Attach( go ), "the standing screen gets its ports" );
					var part = go.GetComponent<CircuitComponent>();
					var inputs = string.Join( ",", part.Ports.Inputs.Select( port => port.Id ) );
					check.Equal( "Text,Number,Color,Shown,Toggle,Size,Brightness,ScrollSpeed", inputs, "inputs" );

					var source = new GameObject( false, "bk_sign_source" );
					source.WorldPosition = rig.Base;
					Ownable.Set( source, rig.Caller );
					rig.Track( new[] { source } );
					var button = CircuitCatalog.Find( "input.button" ).Create( source );
					button.CatalogId = "input.button";
					source.Enabled = true;

					var link = CircuitWiring.Link( new CircuitLinkRequest { Caller = rig.Caller, Source = button, Output = "Out", Target = part, Input = "Shown" } );
					check.True( link.Ok, "linked: " + link.Reason );
					part.Accept( "Shown", CircuitValue.Of( false ) );
					part.RunEvaluate();
					check.Equal( 2, screen.WiredShown, "the wire hides it" );
					part.Wires.Clear();
					part.RunEvaluate();
					check.Equal( 0, screen.WiredShown, "and lets go with the wire" );

					// Toggle flips the owner's setting on a rising edge only.
					var toggled = CircuitWiring.Link( new CircuitLinkRequest { Caller = rig.Caller, Source = button, Output = "Out", Target = part, Input = "Toggle" } );
					check.True( toggled.Ok, "toggle linked: " + toggled.Reason );
					var before = screen.Shown;
					part.RunEvaluate();
					part.Accept( "Toggle", CircuitValue.Of( true ) );
					part.RunEvaluate();
					part.RunEvaluate();
					check.True( screen.Shown != before, "one rising edge flips it once" );
				}
				finally
				{
					rig.Clean();
				}
			}
		}
		finally
		{
			SignFixture.Destroy( go );
			SignServerHost.Policy().Reset();
			SignRate.Clear();
		}
		return check.Result();
	}
}
