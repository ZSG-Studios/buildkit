/// <summary>the announcement example: pressing the button makes the speaker say its line.</summary>
public static class CircuitExampleSpeakerTests
{
	public static string Run()
	{
		var rig = new CircuitExampleRig();
		var check = rig.Check;
		try
		{
			if ( !rig.Place( CircuitExamples.SpeakerAnnounce ) ) return rig.Finish();
			var button = rig.Part( "Announce" ) as CircuitButton;
			var speaker = rig.Part( "Announcement" ) as CircuitSoundEmitter;
			check.True( button.IsValid() && speaker.IsValid(), "button and sound emitter" );
			if ( !button.IsValid() || !speaker.IsValid() ) return rig.Finish();
			var before = speaker.Spoken;
			check.True( speaker.Speech.Length > 0, "it has words to say" );
			rig.Press( button );
			check.Equal( before + 1, speaker.Spoken, "pressing the button says the announcement" );
			check.True( speaker.Speaking, "the line is under way; clips start on later frames" );
			rig.Release( button );
		}
		catch ( Exception e ) { check.True( false, e.Message ); }
		return rig.Finish();
	}
}
