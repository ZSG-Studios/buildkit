/// <summary>The host derives the verb from the mounted hardware and the caller's actual aim.</summary>
public class CircuitDoorAccessApi
{
	public virtual void Submit( CircuitDoorPress request ) { }
	public virtual void Tick( CircuitDoorDevice door ) { }
	public virtual void Forget( Component device ) { }
}

public sealed class CircuitDoorAccess
{
	static readonly CircuitDoorAccess hooks = new();
	public static CircuitDoorAccess Hooks() => hooks;
	/// <summary>The host's object, kept across a script reload. Wrap it by assigning a subclass that holds the old one.</summary>
	public CircuitDoorAccessApi Host { get; set; }
	System.Action<CircuitDoorPress> wrapper;
	bool wrapped;

	/// <summary>
	/// The older delegate form. Read it, then assign a wrapper that calls what you read. A reload can lose
	/// an assigned wrapper, and then every press is refused. Assigning null removes it. Null on a client.
	/// </summary>
	public System.Action<CircuitDoorPress> Submit
	{
		get => wrapped && wrapper is not null ? wrapper : Host is null ? null : Plain();
		set { wrapper = value; wrapped = value is not null; }
	}

	/// <summary>A new delegate on every read, so nothing stored can go stale. Null on a client.</summary>
	public System.Action<Component> Forget => Host is null ? null : Releaser();

	// A block, not an expression: the script runtime fails on a void `?.` call used as a lambda's body.
	static System.Action<CircuitDoorPress> Plain() => request =>
	{
		var host = CircuitDoorAccess.Hooks().Host;
		if ( host is not null ) host.Submit( request );
	};
	static System.Action<Component> Releaser() => device => CircuitDoorAccess.Hooks().Release( device );

	/// <summary>Handle one keypad press, through the assigned wrapper if there is one.</summary>
	public void Press( CircuitDoorPress request )
	{
		if ( Host is null ) return;
		if ( !wrapped )
		{
			Host.Submit( request );
			return;
		}
		// Never fall back to the unwrapped press: the wrapper carries the game's own checks.
		try { wrapper?.Invoke( request ); }
		catch ( System.Exception e ) { Log.Warning( $"Circuit keypad wrapper refused a press: {e.Message}" ); }
	}

	public void Advance( CircuitDoorDevice door ) => Host?.Tick( door );
	public void Release( Component device ) => Host?.Forget( device );
}

public sealed class CircuitDoorPress
{
	public Component Device { get; set; }
	public Connection Caller { get; set; }
	public int Key { get; set; }
	public int Entry { get; set; }
}
