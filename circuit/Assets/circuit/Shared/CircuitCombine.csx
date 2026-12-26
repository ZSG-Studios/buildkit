/// <summary>Stable input modes shared by Wire settings and host admission.</summary>
public static class CircuitCombine
{
	public const int Single = 0;
	public const int Any = 1;
	public const int All = 2;
	public const int Sum = 3;
	public const int Min = 4;
	public const int Max = 5;
	/// <summary>The first source that is on or has something, in the order they were wired. For every kind.</summary>
	public const int First = 6;
	/// <summary>The nearest object.</summary>
	public const int Nearest = 7;
	/// <summary>Texts one after another, with a space between.</summary>
	public const int Join = 8;
	/// <summary>Every entry of every source in one list.</summary>
	public const int Append = 9;
	/// <summary>The highest mode. One digit, because the synced modes carry one.</summary>
	public const int Last = Append;

	/// <summary>The phrase that names a mode.</summary>
	public static string Phrase( int mode ) => "#circuit.wire.combine" + Math.Clamp( mode, Single, Last );

	public static bool Valid( int mode, CircuitPort input )
	{
		if ( input is null || !input.IsInput ) return false;
		if ( mode == Single ) return true;
		if ( mode == First ) return true;
		if ( input.Auto || input.Any ) return false;
		switch ( mode )
		{
			case Any:
			case All: return input.Type == CircuitType.Bool;
			case Sum: return input.Type == CircuitType.Number || input.Type == CircuitType.Vector;
			case Min:
			case Max: return input.Type == CircuitType.Number;
			case Nearest: return input.Type == CircuitType.Entity;
			case Join: return input.Type == CircuitType.String;
			case Append: return input.Type == CircuitType.Array;
			default: return false;
		}
	}
}
