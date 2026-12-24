// Runs the parts of the examples that need no scene. Returns "" when they work.
using Buildkit.Extender;

public sealed class SmokeA { }
public sealed class SmokeB { }

public sealed class SmokeCount
{
	public int A { get; set; }
	public int B { get; set; }
}

public static class Smoke
{
	private static readonly SmokeCount heard = new SmokeCount();

	public static string Run()
	{
		var failures = "";

		// Two script types must stay two different events.
		Events.On<SmokeA>( "smoke.a", _ => heard.A++ );
		Events.On<SmokeB>( "smoke.b", _ => heard.B++ );
		var ran = Events.Publish( new SmokeA() );
		if ( ran != 1 || heard.A != 1 || heard.B != 0 ) failures += $"events ran {ran}, a {heard.A}, b {heard.B}. ";
		Events.Off( "smoke" );

		// The announcer's startup file registered this.
		if ( Rules.Check( "announcer.say", null, "see http://x" ) == null ) failures += "a link was not refused. ";
		if ( Rules.Check( "announcer.say", null, "hello" ) != null ) failures += "plain text was refused. ";

		return failures;
	}
}
