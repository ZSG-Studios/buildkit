/// <summary>
/// The host side of Circuit, as hooks. Components and tools are shared, but delivery, wiring and
/// spawning run only on the host, in Server/*.server.csx, which fills these in when it loads.
/// Clients never have those files, so on a client calls find no host and do nothing
/// (components) or refuse with <c>circuit.refuse.unavailable</c> (tools).
/// </summary>
/// <summary>What the host does for Circuit. Server/CircuitServerHost.server.csx overrides it.</summary>
public class CircuitHostApi
{
	/// <summary>Whatever a stand-in does not override goes here; tests put the real host in.</summary>
	public CircuitHostApi Next { get; set; }

	public virtual bool CanBuild( Connection caller, GameObject target ) => Next is null ? false : Next.CanBuild( caller, target );
	public virtual bool CanAimCamera( Connection caller, CircuitFeedCamera camera ) => Next is null ? false : Next.CanAimCamera( caller, camera );
	public virtual void Attached( CircuitComponent component ) => Next?.Attached( component );
	public virtual void Detach( CircuitComponent component ) => Next?.Detach( component );
	public virtual void OutputChanged( CircuitComponent source, CircuitPort port ) => Next?.OutputChanged( source, port );
	public virtual void InputChanged( CircuitComponent component ) => Next?.InputChanged( component );
	public virtual void Tick() => Next?.Tick();
	public virtual string Edit( CircuitEditRequest request ) => Next is null ? "circuit.refuse.unavailable" : Next.Edit( request );
	public virtual CircuitHostResult Batch( CircuitLinkRequest request ) => Next?.Batch( request );
	public virtual CircuitHostResult Link( CircuitLinkRequest request ) => Next?.Link( request );
	public virtual CircuitHostResult Rewire( CircuitRewireRequest request ) => Next?.Rewire( request );
	public virtual string UnlinkExact( CircuitRewireRequest request ) => Next is null ? "circuit.refuse.unavailable" : Next.UnlinkExact( request );
	public virtual string Unlink( Connection caller, CircuitComponent target, string input ) => Next is null ? "circuit.refuse.unavailable" : Next.Unlink( caller, target, input );
	public virtual string Unwire( Connection caller, CircuitComponent source, string output ) => Next is null ? "circuit.refuse.unavailable" : Next.Unwire( caller, source, output );
	public virtual CircuitHostResult Spawn( CircuitSpawnRequest request ) => Next?.Spawn( request );
	public virtual CircuitComponentLimits Limits() => Next?.Limits();
	public virtual void Join( CircuitComponent component, string channel ) => Next?.Join( component, channel );
	public virtual void Leave( CircuitComponent component ) => Next?.Leave( component );
	public virtual void Send( CircuitComponent sender, CircuitMessage message ) => Next?.Send( sender, message );
	public virtual bool Sound( CircuitComponent component, double now ) => Next is null ? false : Next.Sound( component, now );
	public virtual void Watch( Connection viewer, CircuitComponent target ) => Next?.Watch( viewer, target );
	public virtual bool Query( CircuitComponent component ) => Next is null ? true : Next.Query( component );
	public virtual bool Display( CircuitComponent component, int chars ) => Next is null ? true : Next.Display( component, chars );
	public virtual bool Press( CircuitComponent button, Connection caller ) => Next is null ? false : Next.Press( button, caller );
	public virtual void Thinking( CircuitComponent component, bool thinking ) => Next?.Thinking( component, thinking );
}

/// <summary>Sandbox's own question before a tool touches an object, as in its ToolMode.AllowsSelection. Asked on the
/// host for every device a request names, which need not be the one under the crosshair. With no listener, it allows.</summary>
public static class CircuitToolSelect
{
	public static bool Allows( Connection caller, GameObject target )
	{
		if ( caller is null || !target.IsValid() ) return false;
		var asked = new IToolgunEvent.SelectEvent { User = caller };
		target.Root.RunEvent<IToolgunEvent>( ( IToolgunEvent x ) => x.OnToolgunSelect( asked ) );
		return !asked.Cancelled;
	}
}

public sealed class CircuitHostHooks
{
	// One object with virtual methods rather than stored delegates: a script reload keeps the object, but not a
	// delegate that names a type, and host scripts never run their startup again.
	public CircuitHostApi Host { get; set; }

	/// <summary>Not null once a host is installed. Other addons check this before they register.</summary>
	public object Attach => Host;

	/// <summary>Check stock access and the current optional host veto before editing an existing target.</summary>
	public bool CanBuild( Connection caller, GameObject target ) => Host is null ? false : Host.CanBuild( caller, target );

	/// <summary>Revalidate the live placement before the camera accepts its initial direction.</summary>
	public bool CanAimCamera( Connection caller, CircuitFeedCamera camera ) => Host is null ? false : Host.CanAimCamera( caller, camera );

	/// <summary>
	/// A component came alive on the host: start delivering to and from it.
	/// </summary>
	public void Attached( CircuitComponent component ) => Host?.Attached( component );

	/// <summary>
	/// A component went away on the host: stop delivering to and from it.
	/// </summary>
	public void Detach( CircuitComponent component ) => Host?.Detach( component );

	/// <summary>
	/// A component's output took a new value: deliver it down every wire from that output.
	/// </summary>
	public void OutputChanged( CircuitComponent source, CircuitPort port ) => Host?.OutputChanged( source, port );

	/// <summary>
	/// Something outside Circuit (a stock Sandbox signal) changed a component's input: evaluate it.
	/// </summary>
	public void InputChanged( CircuitComponent component ) => Host?.InputChanged( component );

	/// <summary>
	/// Called by every component each fixed update; runs one Circuit tick per fixed update.
	/// </summary>
	public void Tick() => Host?.Tick();

	/// <summary>
	/// Wires an output into an input for a player. Returns the link object to put in their
	/// undo, or a refusal reason.
	/// </summary>
	public string Edit( CircuitEditRequest request ) => Host is null ? "circuit.refuse.unavailable" : Host.Edit( request );
	public CircuitHostResult Batch( CircuitLinkRequest request ) => Host?.Batch( request );
	public CircuitHostResult Link( CircuitLinkRequest request ) => Host?.Link( request );
	public CircuitHostResult Rewire( CircuitRewireRequest request ) => Host?.Rewire( request );

	/// <summary>Disconnect one original endpoint pair from the reviewed target snapshot.</summary>
	public string UnlinkExact( CircuitRewireRequest request ) => Host is null ? "circuit.refuse.unavailable" : Host.UnlinkExact( request );

	/// <summary>
	/// Removes the wire into <c>target.input</c> for a player. Returns null, or a refusal reason.
	/// </summary>
	public string Unlink( Connection caller, CircuitComponent target, string input ) => Host is null ? "circuit.refuse.unavailable" : Host.Unlink( caller, target, input );

	/// <summary>
	/// Requests removal by output port. The Wire sheet uses UnlinkExact for individual connections.
	/// </summary>
	public string Unwire( Connection caller, CircuitComponent source, string output ) => Host is null ? "circuit.refuse.unavailable" : Host.Unwire( caller, source, output );

	/// <summary>
	/// Makes a catalogue component on a surface, welded to the object there or frozen on the
	/// world. The object isn't network spawned yet, so the tool can set its owner first.
	/// Returns the object, or a refusal reason.
	/// </summary>
	public CircuitHostResult Spawn( CircuitSpawnRequest request ) => Host?.Spawn( request );

	/// <summary>
	/// The component caps in force (CircuitPolicy's).
	/// </summary>
	public CircuitComponentLimits Limits() => Host?.Limits();

	/// <summary>
	/// Puts a component on a channel (a radio's channel, a numpad key): it hears what others send
	/// there through <see cref="CircuitComponent.Hear"/>, starting with the latest of each value.
	/// A component is on at most one channel; joining another leaves the old one.
	/// </summary>
	public void Join( CircuitComponent component, string channel ) => Host?.Join( component, channel );

	/// <summary>
	/// Takes a component off its channel.
	/// </summary>
	public void Leave( CircuitComponent component ) => Host?.Leave( component );

	/// <summary>
	/// Sends a value from a component to everyone else on the message's channel. The sender must
	/// have joined that channel.
	/// </summary>
	public void Send( CircuitComponent sender, CircuitMessage message ) => Host?.Send( sender, message );

	/// <summary>
	/// Whether a sound emitter may start a sound at a time (in Time.NowDouble seconds) under its
	/// owner's sound rate (all of one player's emitters together). Counts the sound when it's allowed.
	/// </summary>
	public bool Sound( CircuitComponent component, double now ) => Host is null ? false : Host.Sound( component, now );

	/// <summary>
	/// A player's Wire tool watches a component (null clears the watch). The host sends
	/// that player its readout while it changes. Rate limited per player (ReadoutWatchesPerSecond).
	/// </summary>
	public void Watch( Connection viewer, CircuitComponent target ) => Host?.Watch( viewer, target );

	/// <summary>
	/// Whether a component may run one physics query (trace or search) this tick, under its owner's
	/// and the server's per-tick budget. Counts it when allowed. Unset: always allowed.
	/// </summary>
	public bool Query( CircuitComponent component ) => Host is null ? true : Host.Query( component );

	/// <summary>
	/// Whether a screen may send this many characters to clients now, under its owner's
	/// DisplayCharsPerPlayerPerSecond. Counts them when allowed. Unset: always allowed.
	/// </summary>
	public bool Display( CircuitComponent component, int chars ) => Host is null ? true : Host.Display( component, chars );

	/// <summary>
	/// Whether a player may press or release a button now: their pawn is within MaxPressDistance
	/// of it and they are under PressesPerSecond. Counts the press when allowed.
	/// </summary>
	public bool Press( CircuitComponent button, Connection caller ) => Host is null ? false : Host.Press( button, caller );

	/// <summary>
	/// Wakes a thinking component (true) or lets it sleep out of the per-tick think pass (false),
	/// for components that only think while they have something waiting to send.
	/// </summary>
	public void Thinking( CircuitComponent component, bool thinking ) => Host?.Thinking( component, thinking );
}

/// <summary>
/// Where shared code reaches the host side of Circuit.
/// </summary>
public static class CircuitHost
{
	static readonly CircuitHostHooks hooks = new();
	static readonly CircuitComponentLimits defaults = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/CircuitServerHost.server.csx, unset on clients.
	/// </summary>
	public static CircuitHostHooks Hooks() => hooks;

	/// <summary>
	/// The component caps in force on the host; the defaults elsewhere (clients never act on them).
	/// </summary>
	public static CircuitComponentLimits Limits() => hooks.Limits() ?? defaults;
}
