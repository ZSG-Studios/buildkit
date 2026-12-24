using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>Make a model from triangles. It exists on this machine only, so build it on every client that needs it.</summary>
public static class ProceduralModels
{
	public static Model Create( Vector3[] vertices, int[] indices, Material material = null, bool collision = true )
	{
		MeshCheck.Require( vertices, indices );

		// Each vertex gets the average normal of the triangles that use it.
		var normals = new Vector3[vertices.Length];
		for ( var i = 0; i < indices.Length; i += 3 )
		{
			var a = vertices[indices[i]];
			var normal = Vector3.Cross( vertices[indices[i + 1]] - a, vertices[indices[i + 2]] - a );
			for ( var j = 0; j < 3; j++ ) normals[indices[i + j]] += normal;
		}

		var built = new System.Collections.Generic.List<Vertex>( vertices.Length );
		for ( var i = 0; i < vertices.Length; i++ )
		{
			var normal = normals[i].Normal;
			var tangent = Vector3.Cross( normal, System.MathF.Abs( normal.z ) < 0.9f ? Vector3.Up : Vector3.Forward ).Normal;
			built.Add( new Vertex( vertices[i], normal, tangent, new Vector4( vertices[i].x / 64f, vertices[i].y / 64f, 0, 0 ) ) );
		}

		var mesh = new Mesh( material ?? Material.Load( "materials/default.vmat" ) );
		mesh.CreateVertexBuffer<Vertex>( built.Count, built );
		mesh.CreateIndexBuffer( indices.Length, indices.ToList() );
		mesh.Bounds = BBox.FromPoints( vertices );

		var builder = new ModelBuilder().AddMesh( mesh );
		if ( collision ) builder.AddCollisionMesh( vertices.ToList(), indices.ToList() );
		return builder.Create();
	}
}
