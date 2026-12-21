/// <summary>Drive the local cue gate with synthetic receipts, without playing audio.</summary>
public static class AccessHackFeedbackTests
{
	public static string Run()
	{
		var check = new AccessFixtureCheck();
		var meter = new AccessDisplay();
		try
		{
			meter.ShowProgress( false, -1 );
			check.True( !meter.MeterVisible(), "idle lockpick hides the bar" );
			meter.ShowProgress( false, 0 );
			check.True( meter.MeterVisible(), "lockpick bar starts with the gesture" );
			meter.ShowProgress( false, 78 );
			check.True( meter.MeterVisible(), "lockpick progress stays visible" );
			meter.ShowProgress( false, -1 );
			check.True( !meter.MeterVisible(), "release clears the bar" );
		}
		finally { meter.Delete( true ); }
		check.Equal( 0f, AccessPadScreen.Fraction( -1 ), "idle" );
		check.Equal( 0.5f, AccessPadScreen.Fraction( 50 ), "screen halfway" );
		check.True( AccessPadScreen.Fraction( 99 ) < 1f, "pending cannot fill" );
		check.Equal( 1f, AccessPadScreen.Fraction( 100 ), "complete" );
		var feedback = new AccessHackFeedback();
		check.Equal( 0f, feedback.Cue( 1f, 0 ), "unsolicited success is silent" );
		feedback.Begin();
		check.Equal( 0f, feedback.Cue( 0f, 0 ), "idle is not an acknowledgement" );
		var start = feedback.Cue( 0.0001f, 0 );
		check.True( start > 0f, "first host acknowledgement starts feedback" );
		check.Equal( 0f, feedback.Cue( 0.24f, 1 ), "progress does not beep per receipt" );
		var first = feedback.Cue( 0.25f, 1.25 );
		var second = feedback.Cue( 0.5f, 2.5 );
		var third = feedback.Cue( 0.75f, 3.75 );
		check.True( first > start && second > first && third > second, "quarter cues climb" );
		check.Equal( 0f, feedback.Cue( 0.9999f, 5 ), "elapsed time cannot complete hacking" );
		check.True( feedback.Cue( 1f, 5.1 ) > third, "exact success receipt" );
		check.Equal( 0f, feedback.Cue( 1f, 6 ), "no duplicate completion" );

		feedback.Begin();
		check.True( feedback.Cue( 0.01f, 7 ) > 0f, "new attempt" );
		check.Equal( 0f, feedback.Cue( 0.51f, 7.1 ), "burst suppressed" );
		check.Equal( 0f, feedback.Cue( 0.52f, 7.6 ), "no delayed catch-up" );
		feedback.Stop();
		check.Equal( 0f, feedback.Cue( 1f, 8 ), "cancel suppresses late result" );
		feedback.Begin();
		var denied = feedback.Cue( -1f, 9 );
		check.True( denied > 0f && denied < start, "distinct denial" );
		feedback.Begin();
		check.Equal( 0f, feedback.Cue( -1f, 9.1 ), "rapid denied retries stay quiet" );
		check.Equal( 0f, feedback.Cue( 1f, 10 ), "denied gesture stays closed" );
		return check.Result();
	}
}
