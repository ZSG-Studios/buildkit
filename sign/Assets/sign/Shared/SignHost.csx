/// <summary>
/// The host side of Sign. Server/SignServerHost.server.csx overrides these; the base is never used.
/// A class with virtual methods, not stored delegates: those are dropped by a script reload.
/// </summary>
public class SignHostApi
{
	public virtual SignResult Place( SignRequest request ) => null;
	public virtual SignResult Update( SignRequest request ) => null;
	public virtual void Arrived( SignScreen screen ) { }
	public virtual void Removed( SignScreen screen ) { }
	/// <summary>Wires show these values on the screen; null when nothing is wired any more.</summary>
	public virtual void Wire( SignScreen screen, SignWired wired ) { }
	/// <summary>A screen whose wired design waits for the rate limit.</summary>
	public virtual void Tick( SignScreen screen ) { }
}

/// <summary>How shared code calls the host. Clients never have the host, so there it refuses.</summary>
public sealed class SignHostHooks
{
	/// <summary>Null on a client.</summary>
	public SignHostApi Host { get; set; }

	public SignResult Place( SignRequest request )
		=> Host is null ? SignResult.Refuse( "sign.refuse.unavailable" ) : Host.Place( request );

	public SignResult Update( SignRequest request )
		=> Host is null ? SignResult.Refuse( "sign.refuse.unavailable" ) : Host.Update( request );

	/// <summary>A screen appeared some other way (paste, duplicate, save): hold it to the policy.</summary>
	public void Arrived( SignScreen screen ) => Host?.Arrived( screen );

	public void Removed( SignScreen screen ) => Host?.Removed( screen );

	public void Wire( SignScreen screen, SignWired wired ) => Host?.Wire( screen, wired );

	public void Tick( SignScreen screen ) => Host?.Tick( screen );
}

/// <summary>Where shared code reaches the host side of Sign.</summary>
public static class SignHost
{
	static readonly SignHostHooks hooks = new();

	public static SignHostHooks Hooks() => hooks;
}
