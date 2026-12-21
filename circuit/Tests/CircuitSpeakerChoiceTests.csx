public static class CircuitSpeakerChoiceTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var emitterRate = limits.SoundsPerSecond;
		var ownerRate = limits.SoundsPerPlayerPerSecond;
		try
		{
			check.True( CircuitSounds.Count >= 8, "distinct Speaker choices" );
			for ( var i = 0; i < CircuitSounds.Count; i++ )
			{
				var path = CircuitSounds.Path( i );
				check.True( !string.IsNullOrWhiteSpace( CircuitSounds.Name( i ) ), "readable choice " + i );
				check.True( CircuitSounds.Mounted( path ), "mounted event " + path );
				check.Equal( i, CircuitSounds.Index( path ), "unique event " + i );
			}
			check.True( CircuitSounds.Path( -1 ) is null && CircuitSounds.Name( CircuitSounds.Count ) is null, "invalid choice refused" );
			check.Equal( -1, CircuitSounds.Index( null ), "absent path has no choice" );
			check.Equal( 0, CircuitSounds.Index( "SOUNDS/UI/UI.SELECT.SOUND" ), "recognize imported path" );

			CircuitLimits.Reset();
			limits.SoundsPerSecond = 2;
			limits.SoundsPerPlayerPerSecond = 2;
			var speaker = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
			check.Equal( CircuitSounds.Path( 0 ), speaker.Sound, "default event" );
			speaker.Loop = true;
			speaker.Volume = 0.35f;
			speaker.Pitch = 1.25f;
			speaker.Sound = CircuitSounds.Path( 4 );
			check.Equal( 0, speaker.Played, "choice with Play low stays quiet" );
			rig.Feed( speaker, "Play", true );
			check.Equal( CircuitSounds.Path( 4 ), speaker.LoopPath, "selected event plays" );
			speaker.Sound = CircuitSounds.Path( 4 );
			speaker.Sound = "../bad.sound";
			check.Equal( 1, speaker.Played, "unchanged and invalid choices do not retrigger" );
			speaker.Sound = CircuitSounds.Path( 5 );
			check.Equal( 1, speaker.Stopped, "old event stopped once" );
			check.Equal( 2, speaker.Played, "replacement admitted once" );
			check.Equal( CircuitSounds.Path( 5 ), speaker.LoopPath, "replacement published" );
			check.Equal( 0.35f, speaker.LiveVolume, "gain retained" );
			check.Equal( 1.25f, speaker.LivePitch, "pitch retained" );
			speaker.Sound = CircuitSounds.Path( 6 );
			check.Equal( 2, speaker.Played, "replacement obeys start budget" );
			check.True( !speaker.LoopActive && speaker.Stopped == 2, "refusal retires prior loop" );
			rig.Feed( speaker, "Play", false );
			check.Equal( 2, speaker.Stopped, "release after refusal is silent" );

			CircuitLimits.Reset();
			var imported = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
			imported.Loop = true;
			imported.Sound = "sounds/ui/ui.hover.sound";
			check.Equal( -1, CircuitSounds.Index( imported.Sound ), "custom event is not a picker choice" );
			rig.Feed( imported, "Play", true );
			check.Equal( "sounds/ui/ui.hover.sound", imported.LoopPath, "valid imported event retained" );
			imported.Sound = "sounds/circuit_missing_choice_fp.sound";
			check.True( !imported.LoopActive && imported.Stopped == 1 && imported.Played == 1, "missing event cannot keep or replace loop" );
			rig.Feed( imported, "Play", false );
			imported.Sound = CircuitSounds.Path( 0 );
			rig.Feed( imported, "Play", true );
			check.True( imported.LoopActive && imported.Played == 2, "missing event spent no start" );
			rig.Feed( imported, "Play", false );
			check.True( !imported.LoopActive && imported.Stopped == 2, "release ends recovered event" );
		}
		finally
		{
			limits.SoundsPerSecond = emitterRate;
			limits.SoundsPerPlayerPerSecond = ownerRate;
			CircuitLimits.Reset();
			rig.Dispose();
		}
		return check.Result();
	}
}
