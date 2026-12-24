// An addon script that uses the Extender API, to run in the Extender. Call Start(), let a few frames pass,
// then Report(): "" means every call worked.
// Run it on a listen host: a dedicated server has no sound or models.
using Sandbox;
using Buildkit.Extender;

// Every script compiles into one game, so type names are unique and top level.
internal sealed class ExtenderProbePing { }

// A script's static class may only hold static readonly state, so it lives in an object.
internal sealed class ExtenderProbeState
{
	public int Heard;
	public int Sum;
	public int[] Doubled;
	public int Steps;
	public bool Stepped;
	public Job Job;
	public Job Map;
}

public static class ExtenderProbe
{
	private static readonly ExtenderProbeState _state = new();

	public static void Start()
	{
		_state.Heard = 0;
		_state.Sum = 0;
		_state.Doubled = null;
		_state.Steps = 0;
		_state.Stepped = false;

		Jobs.Cancel( "probe" );
		Events.On<ExtenderProbePing>( "probe.ping", _ => _state.Heard++ );
		Events.Publish( new ExtenderProbePing() );

		// Script lambdas, run by the job queue over later frames.
		_state.Job = Jobs.Run( "probe", 100, ( count, token ) =>
		{
			var sum = 0;
			for ( var i = 1; i <= count && !token.Cancelled; i++ ) sum += i;
			return sum;
		}, x => _state.Sum = x );

		_state.Map = Jobs.Map( "probe", new[] { 1, 2, 3 }, x => x * 2, x => _state.Doubled = x );
		Jobs.Steps( "probe", _ => ++_state.Steps < 3, () => _state.Stepped = true );
	}

	public static string Report()
	{
		var failures = "";

		if ( _state.Heard != 1 ) failures += $"heard {_state.Heard} events. ";
		if ( _state.Sum != 5050 ) failures += $"job {_state.Job?.State} {_state.Job?.Error} sum {_state.Sum}. ";
		if ( _state.Doubled is null || _state.Doubled.Length != 3 || _state.Doubled[2] != 6 ) failures += $"map {_state.Map?.State} {_state.Map?.Error}. ";
		if ( !_state.Stepped || _state.Steps != 3 ) failures += $"steps {_state.Steps}. ";

		var rule = Rules.Deny( "probe.locked", "probe.open", _ => "Locked" );
		if ( Rules.Check( "probe.open" ) != "Locked" ) failures += "rule did not refuse. ";
		rule.Dispose();

		// Engine calls the offline tests cannot make.
		if ( GeneratedAudio.FromPcm( "probe.beep", new byte[8820], 44100 ) is null )
			failures += "no generated sound. ";
		{
			using var feed = GeneratedAudio.CreateFeed( "probe.feed" );
			feed.Write( new short[441] );
		}
		if ( GameAssets.All<PrefabFile>().Length == 0 ) failures += "no prefabs found. ";
		Scores.Increment( "probe.runs" );

		// Needs the host: speech, notices and a chat command.
		if ( Networking.IsHost ) {
			if ( !TextToSpeech.Say( "probe", "Probe", Vector3.Zero ) ) failures += "speech refused. ";
			if ( !HostNotices.SendAll( "probe", "Probe ran" ) ) failures += "notice refused. ";
			ChatCommands.Add( "probe.hello", "hello", ( player, words ) => HostNotices.Send( "probe", player, "Hello" ) );
		}
		if ( !ProceduralModels.Create( new[] { Vector3.Zero, Vector3.Forward * 16f, Vector3.Left * 16f }, new[] { 0, 1, 2 } ).IsValid() ) failures += "no procedural model. ";
		if ( Curves.Perlin( 1.5f, 2.5f ) is < 0f or > 1f || Curves.Ease( "no-such", 0.25f ) != 0.25f ) failures += "curves wrong. ";

		// Without the player's consent nothing listens. With it, this starts and Release stops it.
		var listened = VoiceToText.Listen( "probe", new[] { "hello" }, _ => { } );
		if ( listened && !(VoiceToText.Allowed && VoiceToText.Supported) ) failures += "listened without consent. ";

		Addons.Release( "probe" );

		return failures;
	}
}
