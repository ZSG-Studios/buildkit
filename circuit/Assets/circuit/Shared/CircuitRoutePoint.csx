public static class CircuitWireEndpoint
{
	/// <summary>Use the current mesh, including generated pieces and models with an offset pivot.</summary>
	public static Vector3 Center( GameObject root )
	{
		if ( !root.IsValid() || root.IsDestroyed ) return Vector3.Zero;
		var block = root.GetComponent<BuilderProp>( true );
		var renderer = block.IsValid() && block.Renderer.IsValid()
			? block.Renderer : root.GetComponent<ModelRenderer>( true );
		var model = renderer.IsValid() ? renderer.Model : null;
		if ( model is not null && !model.IsError )
			return renderer.WorldTransform.PointToWorld( model.Bounds.Center );

		var prop = root.GetComponent<Prop>( true );
		model = prop.IsValid() ? prop.Model : null;
		if ( model is not null && !model.IsError ) return root.WorldTransform.PointToWorld( model.Bounds.Center );
		var box = root.GetComponent<BoxCollider>( true );
		return box.IsValid() ? box.WorldTransform.PointToWorld( box.Center ) : root.WorldPosition;
	}
}
