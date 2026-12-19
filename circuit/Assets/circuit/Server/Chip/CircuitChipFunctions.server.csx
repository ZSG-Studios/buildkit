//
// Host only. Part of the Chip libraries.
//

/// <summary>
/// The table of library functions chips may call. Libraries add to it with <see cref="Fn"/> and
/// <see cref="Method"/>, writing types as Expression 2 signature codes: n number, s string,
/// v vector, a angle, e entity, r array, t table; "" for none (or void), and a trailing "..."
/// for any further arguments. Player code can reach nothing else.
/// </summary>
public sealed class CircuitChipFunctions
{
	readonly Dictionary<string, List<CircuitChipFunction>> byName = new( StringComparer.Ordinal );
	readonly List<CircuitChipFunction> all = new();

	/// <summary>
	/// The library the next registrations belong to.
	/// </summary>
	public string Library { get; set; } = "";

	/// <summary>
	/// Every function, in registration order.
	/// </summary>
	public IReadOnlyList<CircuitChipFunction> All => all;

	/// <summary>
	/// Registers a plain function.
	/// </summary>
	public CircuitChipFunction Fn( string name, string args, string returns, System.Func<CircuitChipRuntime, object[], object> run, int cost = 1 )
	{
		return Add( CircuitChipType.Void, name, args, returns, run, cost );
	}

	/// <summary>
	/// Registers a method on values of type <paramref name="receiver"/> (a signature code).
	/// </summary>
	public CircuitChipFunction Method( string receiver, string name, string args, string returns, System.Func<CircuitChipRuntime, object[], object> run, int cost = 1 )
	{
		var type = CircuitChipTypes.FromCode( receiver[0] );
		if ( type is null ) throw new ArgumentException( "Unknown receiver code " + receiver );

		return Add( type.Value, name, args, returns, run, cost );
	}

	CircuitChipFunction Add( CircuitChipType receiver, string name, string args, string returns, System.Func<CircuitChipRuntime, object[], object> run, int cost )
	{
		var variadic = args.EndsWith( "...", StringComparison.Ordinal );
		if ( variadic ) args = args.Substring( 0, args.Length - 3 );

		var function = new CircuitChipFunction
		{
			Name = name,
			Receiver = receiver,
			Params = args.Select( x => Code( x ) ).ToArray(),
			Variadic = variadic,
			Returns = returns.Length == 0 ? CircuitChipType.Void : Code( returns[0] ),
			Cost = cost,
			Library = Library,
			Run = run
		};

		var key = KeyOf( receiver, name );
		if ( !byName.TryGetValue( key, out var list ) ) byName[key] = list = new List<CircuitChipFunction>();
		list.Add( function );
		all.Add( function );
		return function;
	}

	static CircuitChipType Code( char code )
	{
		var type = CircuitChipTypes.FromCode( code );
		if ( type is null ) throw new ArgumentException( "Unknown type code " + code );
		return type.Value;
	}

	static string KeyOf( CircuitChipType receiver, string name ) => receiver == CircuitChipType.Void ? name : CircuitChipTypes.Code( receiver ) + ":" + name;

	/// <summary>
	/// The function called <paramref name="name"/> on <paramref name="receiver"/> (Void for plain
	/// functions) that takes <paramref name="types"/>: an exact match first, then a variadic one.
	/// </summary>
	public CircuitChipFunction Find( CircuitChipType receiver, string name, IReadOnlyList<CircuitChipType> types )
	{
		if ( !byName.TryGetValue( KeyOf( receiver, name ), out var list ) ) return null;

		CircuitChipFunction variadic = null;
		foreach ( var function in list )
		{
			if ( !function.Accepts( types ) ) continue;
			if ( !function.Variadic ) return function;
			variadic ??= function;
		}

		return variadic;
	}

	/// <summary>
	/// Whether any function or method is called <paramref name="name"/> on <paramref name="receiver"/>.
	/// </summary>
	public bool Has( CircuitChipType receiver, string name ) => byName.ContainsKey( KeyOf( receiver, name ) );
}
