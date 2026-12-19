//
// Host only. Part of the Chip compiler.
//

/// <summary>
/// The events a chip can handle and the parameters each hands its handler:
/// <c>event tick()</c> every tick, <c>event chat(Player:entity, Message:string, Team:number)</c>
/// for every chat message, <c>event input(Name:string)</c> when an input changes, and
/// <c>event removed(Resetting:number)</c> when the chip goes away or gets a new program.
/// </summary>
public static class CircuitChipEvents
{
	/// <summary>
	/// The parameter types of event <paramref name="name"/>, or null for an unknown event.
	/// </summary>
	public static CircuitChipType[] Params( string name )
	{
		switch ( name )
		{
			case "tick": return new CircuitChipType[0];
			case "chat": return new[] { CircuitChipType.Entity, CircuitChipType.String, CircuitChipType.Number };
			case "input": return new[] { CircuitChipType.String };
			case "removed": return new[] { CircuitChipType.Number };
			default: return null;
		}
	}

	/// <summary>
	/// "event chat(entity, string, number)", for error messages.
	/// </summary>
	public static string Signature( string name )
	{
		var types = Params( name ) ?? new CircuitChipType[0];
		return $"event {name}({string.Join( ", ", types.Select( x => CircuitChipTypes.Name( x ) ) )})";
	}
}
