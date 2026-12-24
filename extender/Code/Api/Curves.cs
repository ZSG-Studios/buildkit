using Sandbox.Utility;

namespace Buildkit.Extender;

/// <summary>Noise and easing, which scripts cannot reach.</summary>
public static class Curves
{
	/// <summary>Smooth noise from 0 to 1.</summary>
	public static float Perlin( float x, float y = 0f, float z = 0f ) => Noise.Perlin( x, y, z );

	public static float Simplex( float x, float y = 0f, float z = 0f ) => Noise.Simplex( x, y, z );

	/// <summary>Layered noise. More octaves add finer detail.</summary>
	public static float Fractal( int octaves, float x, float y = 0f, float z = 0f ) => Noise.Fbm( System.Math.Clamp( octaves, 1, 8 ), x, y, z );

	/// <summary>Ease <paramref name="t"/> (0 to 1) by name, such as "ease-in" or "bounce-out". Unknown names are linear.</summary>
	public static float Ease( string name, float t ) => Easing.TryGetFunction( name, out var ease ) ? ease( t ) : t;
}
