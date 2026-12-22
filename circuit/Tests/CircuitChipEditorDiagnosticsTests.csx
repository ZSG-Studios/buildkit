using Sandbox.UI;

/// <summary>Deliver host answers out of order to the real tool and reopen its settings.</summary>
public static class CircuitChipEditorDiagnosticsTests
{
	const string Good = "@outputs Out\nOut = 7";
	const string Bad = "@outputs Out\nOut = nope()";
	const string Reason = "circuit.chip.refuse.errors";

	public static string Run()
	{
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || !player.IsValid() ) return "Requires the local playing host";
		var check = new CircuitCheck();
		var holder = new GameObject( player.GameObject, true, "chip_diagnostic_test" );
		CircuitChipEditor panel = null;
		try
		{
			var tool = holder.AddComponent<CircuitChipTool>( false );
			var diagnostic = CircuitChipDiagnostic.At( "", 2, 7, "Unknown function nope" );
			var errors = CircuitChipDiagnostic.Pack( new List<CircuitChipDiagnostic> { diagnostic } );
			var draft = CircuitChipSamples.Voice + "\nMic:voice";
			tool.Source = draft;
			panel = new CircuitChipEditor( tool );
			var source = panel.Descendants.OfType<CircuitChipSource>().Single();
			source.CaretPosition = draft.Length;
			panel.Tick();
			var samples = panel.Descendants.Where( x => x.HasClass( "entry" ) ).ToList();
			check.True( samples.Any( x => x.UserData as string == "Voice Controls" && x.HasClass( "voice-pending" ) == CircuitVoice.Pending ) &&
				samples.Any( x => x.UserData as string == "Counter" && !x.HasClass( "voice-pending" ) ), "only the voice sample is pending" );
			var options = panel.Descendants.Where( x => x.HasClass( "completion" ) ).ToList();
			check.True( options.Count == 2 && options.All( x => x.HasClass( "voice-pending" ) == CircuitVoice.Pending ),
				"both voice methods stay visible and reflect availability" );
			check.Equal( draft, source.Text, "existing voice program is retained" );
			panel.Delete( true );
			tool.Source = Bad;
			panel = new CircuitChipEditor( tool );
			panel.Tick();

			var staleFailure = tool.BeginProgramRequest();
			Edit( panel, Good );
			tool.Answer( Reason, errors, staleFailure );
			Expect( check, panel, 0, false, "delayed error after correction" );
			panel.Delete( true );
			panel = new CircuitChipEditor( tool );
			Expect( check, panel, 0, false, "reopen after delayed error" );

			var current = tool.BeginProgramRequest();
			tool.Answer( null, "", current );
			Expect( check, panel, 0, true, "current success" );
			panel.Delete( true );
			panel = new CircuitChipEditor( tool );
			Expect( check, panel, 0, true, "reopen unchanged success" );
			Edit( panel, Bad );
			Expect( check, panel, 0, false, "edit clears success" );

			current = tool.BeginProgramRequest();
			tool.Answer( Reason, errors, current );
			Expect( check, panel, 1, false, "current failure" );
			panel.Delete( true );
			panel = new CircuitChipEditor( tool );
			Expect( check, panel, 1, false, "reopen unchanged failure" );
			Edit( panel, Good );
			Expect( check, panel, 0, false, "edit clears failure" );

			var staleSuccess = tool.BeginProgramRequest();
			Edit( panel, Bad );
			panel.Delete( true );
			panel = new CircuitChipEditor( tool );
			tool.Answer( null, "", staleSuccess );
			Expect( check, panel, 0, false, "delayed success after reopening changed text" );

			var superseded = tool.BeginProgramRequest();
			current = tool.BeginProgramRequest();
			tool.Answer( Reason, errors, current );
			tool.Answer( null, "", superseded );
			Expect( check, panel, 1, false, "older success cannot replace current failure" );
			Edit( panel, Good );
			Edit( panel, Bad );
			panel.Delete( true );
			panel = new CircuitChipEditor( tool );
			Expect( check, panel, 0, false, "returning to earlier text does not resurrect an answer" );
		}
		finally
		{
			panel?.Delete( true );
			holder.DestroyImmediate();
		}
		return check.Result();
	}

	static void Edit( CircuitChipEditor panel, string code )
	{
		var source = panel.Descendants.OfType<CircuitChipSource>().Single();
		source.Text = code;
		panel.Tick();
	}

	static void Expect( CircuitCheck check, CircuitChipEditor panel, int rows, bool success, string step )
	{
		panel.Tick();
		var status = panel.Descendants.OfType<Label>().Single( p => p.HasClass( "status" ) );
		check.Equal( rows, panel.Descendants.Count( p => p.HasClass( "problem" ) ), step + " problem rows" );
		check.Equal( success, !string.IsNullOrEmpty( status.Text ), step + " result label" );
	}
}
