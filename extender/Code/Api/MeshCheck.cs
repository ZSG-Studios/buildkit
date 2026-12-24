using System;

namespace Buildkit.Extender;

/// <summary>Limits on mesh data before it reaches the engine.</summary>
internal static class MeshCheck
{
	public const int MaxVertices = 65536;
	public const int MaxIndices = MaxVertices * 3;

	public static void Require( Vector3[] vertices, int[] indices )
	{
		if ( vertices is null || indices is null ) throw new ArgumentException( "A mesh needs vertices and indices." );
		if ( vertices.Length is < 3 or > MaxVertices ) throw new ArgumentException( $"A mesh takes 3 to {MaxVertices} vertices." );
		if ( indices.Length is < 3 or > MaxIndices || indices.Length % 3 != 0 )
			throw new ArgumentException( $"Indices come in threes, up to {MaxIndices}." );

		foreach ( var index in indices )
		{
			if ( index < 0 || index >= vertices.Length ) throw new ArgumentException( $"Index {index} has no vertex." );
		}

		foreach ( var v in vertices )
		{
			if ( !float.IsFinite( v.x ) || !float.IsFinite( v.y ) || !float.IsFinite( v.z ) )
				throw new ArgumentException( "A vertex is not a number." );
		}
	}
}
