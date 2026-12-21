/// <summary>
/// Comms: the loose end of a data connection. Brought within reach of a data socket it plugs in,
/// and from then on its A–D inputs come out of the socket's OutA–OutD and the socket's inputs come
/// out of its own, until the socket lets go or they're pulled apart. Connected is also a Sandbox
/// signal output.
/// </summary>
[Title( "#circuit.component.plug" ), Icon( "power" )]
public sealed class CircuitDataPlug : CircuitComponent
{
	/// <summary>
	/// The slots a plug and socket carry.
	/// </summary>
	public static readonly string[] Slots = { "A", "B", "C", "D" };

	static readonly HashSet<CircuitDataPlug> enabled = new();

	/// <summary>
	/// Every enabled plug on this machine, so a socket looking for one doesn't walk the scene.
	/// </summary>
	public static HashSet<CircuitDataPlug> All() => enabled;

	/// <summary>
	/// The socket it's plugged into, or null. Set by that socket on the host. (Typed as a plain
	/// component: two script files that name each other's types can't be unloaded.)
	/// </summary>
	public CircuitComponent Socket { get; set; }

	/// <summary>
	/// Whether it's plugged in, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Connected { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutA { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutB { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutC { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog] public SignalOutput OutD { get; set; } = new();

	/// <summary>
	/// Defines A–D inputs, OutA–OutD outputs and Connected, shared with the socket.
	/// </summary>
	public static void DefineSlots( CircuitPorts ports )
	{
		foreach ( var slot in Slots ) ports.Input( slot, CircuitType.Number );
		foreach ( var slot in Slots ) ports.Output( "Out" + slot, CircuitType.Number, native: true );
		ports.Output( "Connected", CircuitType.Bool, native: true );
	}

	protected override void DefinePorts( CircuitPorts ports ) => DefineSlots( ports );

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "OutA": return OutA;
			case "OutB": return OutB;
			case "OutC": return OutC;
			case "OutD": return OutD;
			case "Connected": return Connected;
			default: return null;
		}
	}

	/// <summary>
	/// Shows the inputs of <paramref name="from"/>, the far end, on its outputs (zeros and not
	/// Connected for null). Called by the socket on the host.
	/// </summary>
	public void Carry( CircuitComponent from )
	{
		foreach ( var slot in Slots ) Set( "Out" + slot, from is null ? 0.0 : from.Input( slot )?.Number ?? 0 );
		Set( "Connected", from is not null );
		FieldText = from is not null ? "LINK" : "";
	}

	protected override void OnEnabled()
	{
		enabled.Add( this );
		base.OnEnabled();
	}

	protected override void OnDisabled()
	{
		if ( Networking.IsHost && Socket.IsValid() ) Socket.Release();
		enabled.Remove( this );
		base.OnDisabled();
	}
}
