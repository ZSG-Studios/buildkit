//
// Host only. Chip library: sound.
//

/// <summary>
/// Sound functions: soundPlay(Path) and soundPlay(Path, Volume) play a sound event (a
/// ".sound" path) at the chip for everyone, at most SoundsPerSecond per chip. They return 1
/// when the sound was started, 0 when the path was refused or the allowance is used up.
/// </summary>
public static class CircuitChipSoundLib
{
	/// <summary>
	/// The longest sound path accepted.
	/// </summary>
	public const int MaxPathLength = 160;

	/// <summary>
	/// Adds the sound functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "soundPlay", "s", "n", ( r, a ) => Play( r, (string)a[0], 1 ), 5 );
		t.Fn( "soundPlay", "sn", "n", ( r, a ) => Play( r, (string)a[0], (double)a[1] ), 5 );
		t.Fn( "soundCanPlay", "", "n", ( r, a ) => CircuitChipValues.Bool( r.Sounds.CanTake ) );
	}

	/// <summary>
	/// Whether <paramref name="path"/> is an acceptable sound path: a relative ".sound" path of
	/// letters, digits, '_', '-', '.' and '/', without "..".
	/// </summary>
	public static bool IsPath( string path )
	{
		if ( string.IsNullOrEmpty( path ) || path.Length > MaxPathLength || path.Contains( ".." ) || path.StartsWith( "/" ) ) return false;
		if ( !path.EndsWith( ".sound", StringComparison.OrdinalIgnoreCase ) ) return false;

		foreach ( var c in path )
		{
			if ( !char.IsLetterOrDigit( c ) && c != '_' && c != '-' && c != '.' && c != '/' ) return false;
		}

		return true;
	}

	static object Play( CircuitChipRuntime runtime, string path, double volume )
	{
		if ( !IsPath( path ) || !double.IsFinite( volume ) || !runtime.Sounds.CanTake ) return 0.0;

		// The owner's sound rate is shared with their sound emitters, and the server has a total.
		if ( !CircuitLimits.CheckSound( runtime.Chip, Time.NowDouble ) ) return 0.0;

		runtime.Sounds.Take();
		runtime.Chip.PlaySound( path, runtime.Chip.WorldPosition, (float)Math.Clamp( volume, 0, 1 ) );
		return 1.0;
	}
}
