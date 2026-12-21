/// <summary>
/// The inputs and outputs a <see cref="CircuitComponent"/> declares in its <c>DefinePorts</c>.
/// Scripts can't read attributes by reflection, so ports are declared here explicitly, in order.
/// </summary>
public sealed class CircuitPorts
{
	readonly List<CircuitPort> inputs = new();
	readonly List<CircuitPort> outputs = new();

	/// <summary>
	/// The inputs, in declaration order.
	/// </summary>
	public IReadOnlyList<CircuitPort> Inputs => inputs;

	/// <summary>
	/// The outputs, in declaration order.
	/// </summary>
	public IReadOnlyList<CircuitPort> Outputs => outputs;

	/// <summary>
	/// Declares an input. Ids are unique per component and never change once released.
	/// </summary>
	public CircuitPort Input( string id, CircuitType type )
	{
		var port = new CircuitPort( id, type, true, false );
		inputs.Add( port );
		return port;
	}

	/// <summary>
	/// Declares an output. Pass <paramref name="native"/> for a Number or Bool output that the
	/// component mirrors as a <c>[SignalOutput]</c> property (returned from its <c>NativeOutput</c>),
	/// so stock Sandbox inputs can be wired to it too.
	/// </summary>
	public CircuitPort Output( string id, CircuitType type, bool native = false )
	{
		var port = new CircuitPort( id, type, false, native );
		outputs.Add( port );
		return port;
	}

	/// <summary>
	/// The input with this id (ignoring case), or null.
	/// </summary>
	public void RemoveInput( string id )
	{
		var port = FindInput( id );
		if ( port is not null ) inputs.Remove( port );
	}

	public CircuitPort FindInput( string id ) => Find( inputs, id );

	/// <summary>
	/// The output with this id (ignoring case), or null.
	/// </summary>
	public CircuitPort FindOutput( string id ) => Find( outputs, id );

	static CircuitPort Find( List<CircuitPort> ports, string id )
	{
		if ( string.IsNullOrEmpty( id ) ) return null;

		foreach ( var port in ports )
		{
			if ( string.Equals( port.Id, id, StringComparison.OrdinalIgnoreCase ) ) return port;
		}

		return null;
	}
}
