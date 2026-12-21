/// <summary>
/// The host side of Circuit, as hooks. Components and tools are shared, but delivery, wiring and
/// spawning run only on the host, in Server/*.server.csx, which fills these in when it loads.
/// Clients never have those files, so on a client every hook is null and callers do nothing
/// (components) or refuse with <c>circuit.refuse.unavailable</c> (tools).
/// </summary>
public sealed class CircuitHostHooks
{
	/// <summary>Check stock access and the current optional host veto before editing an existing target.</summary>
	public System.Func<Connection, GameObject, bool> CanBuild { get; set; }

	/// <summary>Revalidate the live placement before the camera accepts its initial direction.</summary>
	public System.Func<Connection, CircuitFeedCamera, bool> CanAimCamera { get; set; }

	/// <summary>
	/// A component came alive on the host: start delivering to and from it.
	/// </summary>
	public System.Action<CircuitComponent> Attach { get; set; }

	/// <summary>
	/// A component went away on the host: stop delivering to and from it.
	/// </summary>
	public System.Action<CircuitComponent> Detach { get; set; }

	/// <summary>
	/// A component's output took a new value: deliver it down every wire from that output.
	/// </summary>
	public System.Action<CircuitComponent, CircuitPort> OutputChanged { get; set; }

	/// <summary>
	/// Something outside Circuit (a stock Sandbox signal) changed a component's input: evaluate it.
	/// </summary>
	public System.Action<CircuitComponent> InputChanged { get; set; }

	/// <summary>
	/// Called by every component each fixed update; runs one Circuit tick per fixed update.
	/// </summary>
	public System.Action Tick { get; set; }

	/// <summary>
	/// Wires an output into an input for a player. Returns the link object to put in their
	/// undo, or a refusal reason.
	/// </summary>
	public System.Func<CircuitEditRequest, string> Edit { get; set; }
	public System.Func<CircuitLinkRequest, CircuitHostResult> Batch { get; set; }
	public System.Func<CircuitLinkRequest, CircuitHostResult> Link { get; set; }
	public System.Func<CircuitRewireRequest, CircuitHostResult> Rewire { get; set; }

	/// <summary>Disconnect one original endpoint pair from the reviewed target snapshot.</summary>
	public System.Func<CircuitRewireRequest, string> UnlinkExact { get; set; }

	/// <summary>
	/// Removes the wire into <c>target.input</c> for a player. Returns null, or a refusal reason.
	/// </summary>
	public System.Func<Connection, CircuitComponent, string, string> Unlink { get; set; }

	/// <summary>
	/// Requests removal by output port. The Wire sheet uses UnlinkExact for individual connections.
	/// </summary>
	public System.Func<Connection, CircuitComponent, string, string> Unwire { get; set; }

	/// <summary>
	/// Makes a catalogue component on a surface, welded to the object there or frozen on the
	/// world. The object isn't network spawned yet, so the tool can set its owner first.
	/// Returns the object, or a refusal reason.
	/// </summary>
	public System.Func<CircuitSpawnRequest, CircuitHostResult> Spawn { get; set; }

	/// <summary>
	/// The component caps in force (CircuitPolicy's).
	/// </summary>
	public System.Func<CircuitComponentLimits> Limits { get; set; }

	/// <summary>
	/// Puts a component on a channel (a radio's channel, a numpad key): it hears what others send
	/// there through <see cref="CircuitComponent.Hear"/>, starting with the latest of each value.
	/// A component is on at most one channel; joining another leaves the old one.
	/// </summary>
	public System.Action<CircuitComponent, string> Join { get; set; }

	/// <summary>
	/// Takes a component off its channel.
	/// </summary>
	public System.Action<CircuitComponent> Leave { get; set; }

	/// <summary>
	/// Sends a value from a component to everyone else on the message's channel. The sender must
	/// have joined that channel.
	/// </summary>
	public System.Action<CircuitComponent, CircuitMessage> Send { get; set; }

	/// <summary>
	/// Whether a sound emitter may start a sound at a time (in Time.NowDouble seconds) under its
	/// owner's sound rate (all of one player's emitters together). Counts the sound when it's allowed.
	/// </summary>
	public System.Func<CircuitComponent, double, bool> Sound { get; set; }

	/// <summary>
	/// A player's Wire tool watches a component (null clears the watch). The host sends
	/// that player its readout while it changes. Rate limited per player (ReadoutWatchesPerSecond).
	/// </summary>
	public System.Action<Connection, CircuitComponent> Watch { get; set; }

	/// <summary>
	/// Whether a component may run one physics query (trace or search) this tick, under its owner's
	/// and the server's per-tick budget. Counts it when allowed. Unset: always allowed.
	/// </summary>
	public System.Func<CircuitComponent, bool> Query { get; set; }

	/// <summary>
	/// Whether a screen may send this many characters to clients now, under its owner's
	/// DisplayCharsPerPlayerPerSecond. Counts them when allowed. Unset: always allowed.
	/// </summary>
	public System.Func<CircuitComponent, int, bool> Display { get; set; }

	/// <summary>
	/// Whether a player may press or release a button now: their pawn is within MaxPressDistance
	/// of it and they are under PressesPerSecond. Counts the press when allowed.
	/// </summary>
	public System.Func<CircuitComponent, Connection, bool> Press { get; set; }

	/// <summary>
	/// Wakes a thinking component (true) or lets it sleep out of the per-tick think pass (false),
	/// for components that only think while they have something waiting to send.
	/// </summary>
	public System.Action<CircuitComponent, bool> Thinking { get; set; }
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
	public static CircuitComponentLimits Limits() => hooks.Limits?.Invoke() ?? defaults;
}
