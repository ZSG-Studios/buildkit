/// <summary>
/// A chip's ports as one line of text, so the declared ports can be saved and synced to clients
/// (which need them for wiring) without the compiler: "in:A:number in:On:bool out:Out:vector".
/// The first <see cref="NativeSlots"/> Number/Bool inputs and outputs are also stock Sandbox
/// signal ports (In1…In8 and Out1…Out8 on the chip).
/// </summary>
public static class CircuitChipPortSpec
{
	/// <summary>
	/// How many Number/Bool inputs, and how many outputs, are mirrored as stock Sandbox signals.
	/// </summary>
	public const int NativeSlots = 8;

	/// <summary>
	/// The most ports a chip may declare in each direction.
	/// </summary>
	public const int MaxPorts = 64;

	/// <summary>
	/// The ports as one line of text.
	/// </summary>
	public static string Format( IEnumerable<CircuitChipPort> ports )
	{
		if ( ports is null ) return "";

		return string.Join( " ", ports.Where( x => x is not null && IsName( x.Name ) )
			.Select( x => (x.IsInput ? "in:" : "out:") + x.Name + ":" + x.Type.ToString().ToLowerInvariant() ) );
	}

	/// <summary>
	/// The ports in <paramref name="spec"/>. Anything malformed, duplicated or past
	/// <see cref="MaxPorts"/> per direction is skipped, so a tampered save can't break the chip.
	/// </summary>
	public static List<CircuitChipPort> Parse( string spec )
	{
		var ports = new List<CircuitChipPort>();
		if ( string.IsNullOrWhiteSpace( spec ) ) return ports;

		var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var part in spec.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var bits = part.Split( ':' );
			if ( bits.Length != 3 || (bits[0] != "in" && bits[0] != "out") || !IsName( bits[1] ) ) continue;
			if ( !Enum.TryParse<CircuitType>( bits[2], true, out var type ) ) continue;

			var input = bits[0] == "in";
			if ( !seen.Add( bits[0] + ":" + bits[1] ) ) continue;
			if ( ports.Count( x => x.IsInput == input ) >= MaxPorts ) continue;

			ports.Add( new CircuitChipPort { Name = bits[1], Type = type, IsInput = input } );
		}

		return ports;
	}

	/// <summary>
	/// Declares the ports of <paramref name="spec"/> on <paramref name="ports"/>, in order. Number
	/// and Bool outputs within the first <see cref="NativeSlots"/> are declared native.
	/// </summary>
	public static void Declare( CircuitPorts ports, string spec )
	{
		var outputs = 0;
		foreach ( var port in Parse( spec ) )
		{
			if ( port.IsInput )
			{
				ports.Input( port.Name, port.Type );
				continue;
			}

			var native = port.CanBeNative && outputs < NativeSlots;
			if ( port.CanBeNative ) outputs++;
			ports.Output( port.Name, port.Type, native );
		}
	}

	/// <summary>
	/// The name of the port mirrored by native slot <paramref name="slot"/> (1-based) in one
	/// direction, or null when the slot is unused.
	/// </summary>
	public static string NativeName( string spec, bool input, int slot )
	{
		var index = 0;
		foreach ( var port in Parse( spec ) )
		{
			if ( port.IsInput != input || !port.CanBeNative ) continue;

			index++;
			if ( index == slot ) return port.Name;
			if ( index >= NativeSlots ) break;
		}

		return null;
	}

	/// <summary>
	/// Whether <paramref name="name"/> is a valid port or variable name: a capital letter, then
	/// letters, digits or '_', at most 64 characters.
	/// </summary>
	public static bool IsName( string name )
	{
		if ( string.IsNullOrEmpty( name ) || name.Length > 64 || !char.IsUpper( name[0] ) ) return false;

		foreach ( var c in name )
		{
			if ( !char.IsLetterOrDigit( c ) && c != '_' ) return false;
		}

		return true;
	}
}
