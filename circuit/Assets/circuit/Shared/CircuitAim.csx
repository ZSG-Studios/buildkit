/// <summary>
/// The nearest part a player sees under an aim. A part's collider is a box round its whole model, so a
/// Lamp or Thruster on a door has empty corners that would catch an aim meant for what shows behind them.
/// </summary>
public static class CircuitAim
{
	// Each part model's triangles, three corners each. Empty when they can't be read: it then fills its box.
	static readonly Dictionary<Model, Vector3[]> shapes = new();

	/// <summary>Runs <paramref name="trace"/> and passes through the empty corners of Circuit parts.</summary>
	public static SceneTraceResult Run( SceneTrace trace )
	{
		var first = trace.Run();
		if ( !Empty( first ) ) return first;

		foreach ( var hit in trace.RunAll().OrderBy( x => x.Distance ) )
			if ( hit.Hit && !Empty( hit ) ) return hit;
		return first;
	}

	/// <summary>Whether <paramref name="hit"/> is on a part's box where the ray misses its model.</summary>
	public static bool Empty( SceneTraceResult hit )
	{
		if ( !hit.Hit || hit.StartedSolid || hit.Collider is not BoxCollider box ) return false;

		var part = box.GameObject.GetComponent<CircuitComponent>();
		// These two show a separate moving piece that the model doesn't include.
		if ( !part.IsValid() || part.CatalogId == "display.camera" || part.CatalogId == "physics.servo" ) return false;

		var renderer = box.GameObject.GetComponent<ModelRenderer>();
		var model = renderer.IsValid() ? renderer.Model : null;
		// Only a box made from the model's own bounds: a button, a keypad or a door's prop has its own.
		if ( model is null || model.IsError || !box.Scale.AlmostEqual( model.Bounds.Size, 0.01f ) ||
			!box.Center.AlmostEqual( model.Bounds.Center, 0.01f ) ) return false;

		var shape = Shape( model );
		if ( shape.Length == 0 ) return false;
		var pose = box.GameObject.WorldTransform;
		var from = pose.PointToLocal( hit.StartPosition );
		return !Crosses( shape, from, pose.PointToLocal( hit.HitPosition ) - from );
	}

	static Vector3[] Shape( Model model )
	{
		if ( shapes.TryGetValue( model, out var known ) ) return known;

		var vertices = model.GetVertices();
		var indices = model.GetIndices();
		if ( vertices is null || indices is null ) return shapes[model] = Array.Empty<Vector3>();
		// A plain loop: scripts cannot resolve Select on an array of indices.
		var shape = new Vector3[indices.Length];
		for ( var i = 0; i < indices.Length; i++ )
		{
			if ( indices[i] >= vertices.Length ) return shapes[model] = Array.Empty<Vector3>();
			shape[i] = vertices[(int)indices[i]].Position;
		}
		return shapes[model] = shape;
	}

	// Whether the ray crosses any triangle, from either side.
	static bool Crosses( Vector3[] shape, Vector3 from, Vector3 along )
	{
		for ( var i = 0; i + 2 < shape.Length; i += 3 )
		{
			var a = shape[i];
			var one = shape[i + 1] - a;
			var two = shape[i + 2] - a;
			var side = Vector3.Cross( along, two );
			var scale = Vector3.Dot( one, side );
			if ( scale == 0f ) continue;
			var offset = from - a;
			var u = Vector3.Dot( offset, side ) / scale;
			if ( u < 0f || u > 1f ) continue;
			var turn = Vector3.Cross( offset, one );
			var v = Vector3.Dot( along, turn ) / scale;
			if ( v >= 0f && u + v <= 1f && Vector3.Dot( two, turn ) / scale >= 0f ) return true;
		}
		return false;
	}
}
