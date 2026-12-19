/// <summary>
/// The kinds of value a Chip program works with. Names and one-letter signature codes follow
/// Expression 2 ("number"/n, "string"/s, "vector"/v, "angle"/a, "entity"/e, "array"/r,
/// "table"/t). <see cref="Void"/> is what a function that returns nothing gives.
/// </summary>
public enum CircuitChipType
{
	Void,
	Number,
	String,
	Vector,
	Angle,
	Entity,
	Array,
	Table
}

/// <summary>
/// Names, signature codes and port kinds of <see cref="CircuitChipType"/>.
/// </summary>
public static class CircuitChipTypes
{
	/// <summary>
	/// The type a type name means ("number", "normal", "string", …, "void"), or null for an unknown name.
	/// </summary>
	public static CircuitChipType? Parse( string name )
	{
		switch ( name )
		{
			case "number":
			case "normal": return CircuitChipType.Number;
			case "string": return CircuitChipType.String;
			case "vector": return CircuitChipType.Vector;
			case "angle": return CircuitChipType.Angle;
			case "entity": return CircuitChipType.Entity;
			case "array": return CircuitChipType.Array;
			case "table": return CircuitChipType.Table;
			case "void": return CircuitChipType.Void;
			default: return null;
		}
	}

	/// <summary>
	/// The type's name as programs write it: "number", "string", …
	/// </summary>
	public static string Name( CircuitChipType type )
	{
		switch ( type )
		{
			case CircuitChipType.Number: return "number";
			case CircuitChipType.String: return "string";
			case CircuitChipType.Vector: return "vector";
			case CircuitChipType.Angle: return "angle";
			case CircuitChipType.Entity: return "entity";
			case CircuitChipType.Array: return "array";
			case CircuitChipType.Table: return "table";
			default: return "void";
		}
	}

	/// <summary>
	/// The one-letter signature code: n, s, v, a, e, r, t, or "" for void.
	/// </summary>
	public static string Code( CircuitChipType type )
	{
		switch ( type )
		{
			case CircuitChipType.Number: return "n";
			case CircuitChipType.String: return "s";
			case CircuitChipType.Vector: return "v";
			case CircuitChipType.Angle: return "a";
			case CircuitChipType.Entity: return "e";
			case CircuitChipType.Array: return "r";
			case CircuitChipType.Table: return "t";
			default: return "";
		}
	}

	/// <summary>
	/// The type a one-letter signature code stands for, or null.
	/// </summary>
	public static CircuitChipType? FromCode( char code )
	{
		switch ( code )
		{
			case 'n': return CircuitChipType.Number;
			case 's': return CircuitChipType.String;
			case 'v': return CircuitChipType.Vector;
			case 'a': return CircuitChipType.Angle;
			case 'e': return CircuitChipType.Entity;
			case 'r': return CircuitChipType.Array;
			case 't': return CircuitChipType.Table;
			default: return null;
		}
	}

	/// <summary>
	/// The Circuit port kind a chip variable of this type uses. Void has none and gives Number.
	/// </summary>
	public static CircuitType Port( CircuitChipType type )
	{
		switch ( type )
		{
			case CircuitChipType.String: return CircuitType.String;
			case CircuitChipType.Vector: return CircuitType.Vector;
			case CircuitChipType.Angle: return CircuitType.Angle;
			case CircuitChipType.Entity: return CircuitType.Entity;
			case CircuitChipType.Array: return CircuitType.Array;
			case CircuitChipType.Table: return CircuitType.Table;
			default: return CircuitType.Number;
		}
	}
}
