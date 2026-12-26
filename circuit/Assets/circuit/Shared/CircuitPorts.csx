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
	/// Declares a port that keeps the value's own kind, for parts that store or pass on anything.
	/// A <paramref name="native"/> output also sends its number to stock Sandbox inputs.
	/// </summary>
	public CircuitPort Any( string id, bool isInput, bool native = false )
	{
		var port = isInput ? Input( id, CircuitType.Number ) : Output( id, CircuitType.Number, native );
		port.Any = true;
		return port;
	}

	/// <summary>
	/// Declares an optional input that replaces a setting while it is wired. Read it with
	/// <c>SettingNumber</c>, <c>SettingBool</c>, <c>SettingText</c> or <c>SettingVector</c>.
	/// </summary>
	public CircuitPort Setting( string id, CircuitType type )
	{
		var port = Input( id, type );
		port.IsSetting = true;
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

		// No foreach: in a script each one allocates, and every value on a wire is looked up here.
		for ( var i = 0; i < ports.Count; i++ )
		{
			var port = ports[i];
			if ( string.Equals( port.Id, id, StringComparison.OrdinalIgnoreCase ) ) return port;
		}

		return null;
	}
}
