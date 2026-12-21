public static class CircuitSpeakerLifecycleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var perEmitter = limits.SoundsPerSecond;
		var perOwner = limits.SoundsPerPlayerPerSecond;
		try
		{
			CircuitLimits.Reset();
			limits.SoundsPerSecond = 1;
			limits.SoundsPerPlayerPerSecond = 1;
			var speaker = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
			var button = (CircuitButton)rig.Spawn( "input.button" );
			speaker.Volume = 0.75f;
			speaker.Pitch = 1.25f;
			speaker.Loop = true;
			check.True( rig.Wire( button, "Out", speaker, "Volume" ) is null, "wire volume" );
			check.True( rig.Wire( button, "Out", speaker, "Pitch" ) is null, "wire pitch" );
			rig.Feed( speaker, "Play", true );
			check.Equal( speaker.Sound, speaker.LoopPath, "late listeners receive active event" );
			check.Equal( 0f, speaker.LiveVolume, "wired zero mutes" );
			check.Equal( 0.5f, speaker.LivePitch, "wired zero pitch has a floor" );
			button.OnValue = 5;
			button.Push( true );
			CircuitSystem.Step( 0.02f );
			check.Equal( 1f, speaker.LiveVolume, "wired gain capped" );
			check.Equal( 2f, speaker.LivePitch, "wired pitch capped" );
			button.Push( false );
			CircuitSystem.Step( 0.02f );
			check.Equal( 0f, speaker.LiveVolume, "mute on release" );
			CircuitWiring.Unlink( Connection.Local, speaker, "Volume" );
			CircuitWiring.Unlink( Connection.Local, speaker, "Pitch" );
			CircuitSystem.Step( 0.02f );
			check.Equal( 0.75f, speaker.LiveVolume, "silent input removed restores gain" );
			check.Equal( 1.25f, speaker.LivePitch, "pitch falls back to setting" );
			speaker.Volume = 0.25f;
			speaker.Pitch = 1.5f;
			check.Equal( 0.25f, speaker.LiveVolume, "live setting gain" );
			check.Equal( 1.5f, speaker.LivePitch, "live setting pitch" );
			check.Equal( 1, speaker.Played, "mix changes never restart playback" );

			var other = (CircuitSoundEmitter)rig.Spawn( "display.sound_emitter" );
			other.Loop = true;
			check.True( !other.Start( Time.NowDouble ) && !other.LoopActive, "loops share owner limit" );
			speaker.Loop = false;
			speaker.Loop = true;
			check.True( !speaker.LoopActive, "setting cannot issue another start" );
			rig.Feed( speaker, "Play", false );
			rig.Feed( speaker, "Play", true );
			check.True( !speaker.LoopActive && speaker.Played == 1, "rapid retrigger refused" );
			check.True( speaker.Start( Time.NowDouble + 2 ), "new window admits a loop" );
			speaker.Enabled = false;
			check.True( !speaker.LoopActive && !speaker.Audible, "disable releases playback" );
			check.True( !speaker.Start( Time.NowDouble + 4 ), "disabled speaker cannot start" );
		}
		finally
		{
			limits.SoundsPerSecond = perEmitter;
			limits.SoundsPerPlayerPerSecond = perOwner;
			CircuitLimits.Reset();
			rig.Dispose();
		}
		return check.Result();
	}
}
