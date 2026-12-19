/// <summary>
/// The host side of Chip, as hooks. The chip component and tool are shared, but compiling and
/// running programs happens only on the host, in Server/Chip/*.server.csx, which fills these in
/// when it loads. On clients every hook is null: chips do nothing there and the tool refuses
/// with <c>circuit.refuse.unavailable</c>.
/// </summary>
public sealed class CircuitChipHostHooks
{
	/// <summary>
	/// A chip's inputs changed (or it just came alive): run it.
	/// </summary>
	public System.Action<CircuitChipComponent> Evaluate { get; set; }

	/// <summary>
	/// One Circuit tick passed for a chip: run its timers and tick events.
	/// </summary>
	public System.Action<CircuitChipComponent, float> Think { get; set; }

	/// <summary>
	/// A chip went away: stop it and remove what it made.
	/// </summary>
	public System.Action<CircuitChipComponent> Removed { get; set; }

	/// <summary>
	/// A player said something in chat. Returns true when a chip asked to hide the message.
	/// </summary>
	public System.Func<CircuitChipComponent, Connection, string, bool> Chat { get; set; }

	/// <summary>
	/// Places a chip, or uploads a program into one, for a player.
	/// </summary>
	public System.Func<CircuitChipRequest, CircuitChipResult> Upload { get; set; }

	/// <summary>
	/// Compiles an uploaded program without placing it, for the editor's error list.
	/// </summary>
	public System.Func<CircuitChipRequest, CircuitChipResult> Check { get; set; }

	/// <summary>
	/// Restarts a player's chip (or clears its error) as if it had just been placed.
	/// </summary>
	public System.Func<CircuitChipRequest, CircuitChipResult> Reset { get; set; }
}

/// <summary>
/// Where shared Chip code reaches the host side.
/// </summary>
public static class CircuitChipHost
{
	static readonly CircuitChipHostHooks hooks = new();

	/// <summary>
	/// The host hooks. Set on the host by Server/Chip/CircuitChipServerHost.server.csx, unset on clients.
	/// </summary>
	public static CircuitChipHostHooks Hooks() => hooks;
}
