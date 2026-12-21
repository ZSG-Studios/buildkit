/// <summary>Stable input modes shared by Wire settings and host admission.</summary>
public static class CircuitCombine
{
	public const int Single = 0;
	public const int Any = 1;
	public const int All = 2;
	public const int Sum = 3;
	public const int Min = 4;
	public const int Max = 5;

	public static bool Valid( int mode, CircuitPort input )
	{
		if ( input is null || !input.IsInput ) return false;
		if ( mode == Single ) return true;
		if ( input.Auto ) return false;
		if ( mode == Any || mode == All ) return input.Type == CircuitType.Bool;
		return mode >= Sum && mode <= Max && input.Type == CircuitType.Number;
	}
}
