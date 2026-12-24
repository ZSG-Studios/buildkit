/// <summary>
/// The Speaker says written words: a real button press travels a real wire into Say, the words
/// come from the setting or a wired Text, lines are rate limited, every clip a line asks for is
/// shipped, and a player's mute silences only the playback.
/// </summary>
public static class CircuitSpeechTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var muted = CircuitSpeechMute.Muted();
		var voice = new CircuitSpeechPlayer();
		try
		{
			CircuitSpeechMute.SetMuted( false );

			check.Equal( "w_warning|.|w_forty|w_two|w_door c_s", string.Join( "|", CircuitSpeechPlan.Words( "Warning! 42 doors" ) ), "words, numbers and plurals" );
			check.Equal( "o_z_ae r_ae_p", string.Join( "|", CircuitSpeechPlan.Words( "zap" ) ), "an unknown word is joined mid vowel" );
			check.True( CircuitSpeechPlan.Clean( new string( 'a', 400 ) ).Length == CircuitSpeechPlan.MaxLength, "a line is capped" );
			var line = "Warning! The quick zorblat jumps over 1234 lazy dogs, then exits the vehicle. TV yonder rhythm shrug.";
			foreach ( var clip in string.Join( " ", CircuitSpeechPlan.Words( line ) ).Split( ' ' ) )
			{
				if ( clip == "," || clip == "." ) continue;
				check.True( CircuitSpeechPlan.Seconds( clip ) > 0.02f, "known length of " + clip );
				check.True( FileSystem.Mounted.FileExists( "circuit/speech/" + clip + ".wav" ) || FileSystem.Mounted.FileExists( "circuit/speech/" + clip + ".vsnd_c" ), "shipped clip " + clip );
			}

			// The host refuses a press out of reach, so stand the parts in front of the player.
			var eye = Player.FindForConnection( Connection.Local ).EyeTransform;
			CircuitLimits.Reset();
			var button = (CircuitButton)rig.Spawn( "input.button", eye.Position + eye.Rotation.Forward * 30 );
			var speaker = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter", eye.Position + eye.Rotation.Forward * 60 );
			speaker.Speech = "door open";
			speaker.Volume = 0.1f;
			check.Equal( null, rig.Wire( button, "Out", speaker, "Say" ), "button to Say" );
			button.PressFrom( Connection.Local, true );
			rig.Run( 3, 0.02f );
			check.Equal( 1, speaker.Spoken, "the wired press says the line" );
			check.True( speaker.Speaking, "and this machine is saying it" );
			check.True( !speaker.Say( Time.NowDouble + 1 ), "a second line within two seconds is refused" );
			check.True( speaker.Say( Time.NowDouble + 3 ), "and allowed later" );

			var words = rig.Spawn( "input.constant", Vector3.Right * 60 );
			check.Equal( null, rig.Wire( words, "Text", speaker, "Text" ), "constant to Text" );
			rig.Run( 3, 0.02f );
			speaker.Speech = "";
			rig.Feed( speaker, "Text", "" );
			check.True( !speaker.Say( Time.NowDouble + 6 ), "nothing to say is not a line" );
			rig.Feed( speaker, "Text", "alarm" );
			check.True( speaker.Say( Time.NowDouble + 9 ), "wired text is said" );

			voice.Speak( "door open", 1, 1, 0.1f );
			voice.Update( Vector3.Zero );
			check.True( voice.Speaking, "a line is under way while its clips load" );
			voice.Stop();
			check.True( !voice.Speaking, "stop ends the line" );

			check.True( CircuitSpeechPlan.Words( new string( 'z', 160 ) ).Sum( w => w.Split( ' ' ).Length ) <= 40, "one long word cannot flood" );
			var crowd = new List<CircuitSpeechPlayer>();
			for ( var i = 0; i < 6; i++ ) { var p = new CircuitSpeechPlayer(); p.Speak( "door", 1, 1, 0 ); crowd.Add( p ); }
			check.True( crowd.Count( p => p.Speaking ) <= CircuitSpeechPlayer.MaxTalking, "only a few lines at once" );
			foreach ( var p in crowd ) p.Stop();

			var listener = new CircuitSpeechTestSpeaker();
			CircuitSpeechBackend.Use( listener );
			voice.Speak( "door open", 2, 1, 0.1f );
			check.Equal( "door open 2", string.Join( "|", listener.Asked ), "a registered speaker is asked first" );
			check.True( voice.Speaking, "and the clips take over when it says nothing" );
			voice.Stop();
			CircuitSpeechBackend.Clear();

			CircuitSpeechMute.SetMuted( true );
			voice.Speak( "door open", 1, 1, 0.1f );
			voice.Update( Vector3.Zero );
			check.True( !voice.Speaking && voice.Clips == 0, "muted players hear nothing" );
		}
		finally
		{
			voice.Stop();
			CircuitSpeechMute.SetMuted( muted );
			rig.Dispose();
		}

		return check.Result();
	}
}

/// <summary>Records what it is asked to say and says nothing, so the clips take over.</summary>
public sealed class CircuitSpeechTestSpeaker : CircuitSpeechSpeaker
{
	public List<string> Asked { get; set; } = new();

	public override SoundHandle Say( CircuitSpeechLine line )
	{
		Asked.Add( line.Text + " " + line.Voice );
		return null;
	}
}