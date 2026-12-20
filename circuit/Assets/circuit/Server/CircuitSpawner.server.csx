//
// Host only. Makes the objects Circuit's spawning tools place.
//

/// <summary>
/// Makes catalogue components on the host: a part carrying the component, its own shape, size and
/// colour from <see cref="CircuitLooks"/> (so the look rides the object's saved, networked state),
/// welded to the prop it was placed on, or frozen in place on the world.
/// </summary>
public static class CircuitSpawner
{
	/// <summary>
	/// The model every Circuit component uses (see <see cref="CircuitPlacement"/>).
	/// </summary>
	public const string ModelPath = CircuitPlacement.ModelPath;

	/// <summary>
	/// How big the box is, as a fraction of the model.
	/// </summary>
	public const float Scale = CircuitPlacement.Scale;

	/// <summary>
	/// Makes the requested component just off the surface, welded to the object it was placed on
	/// or frozen when that is null or the world. The object starts
	/// disabled and not networked: the tool sets its owner, then spawns it.
	/// </summary>
	public static CircuitHostResult Spawn( CircuitSpawnRequest request )
	{
		if ( request?.Caller is null ) return CircuitHostResult.Refuse( "circuit.refuse.unavailable" );

		var entry = CircuitCatalog.Find( request.Entry );
		var transform = request.Surface;
		var weldTo = request.WeldTo;
		if ( entry is null ) return CircuitHostResult.Refuse( "circuit.refuse.unknown_component" );
		if ( !CircuitPlacement.IsFinite( transform.Position ) || !CircuitPlacement.IsFinite( transform.Rotation ) )
			return CircuitHostResult.Refuse( "circuit.refuse.no_surface" );

		var look = CircuitLooks.Find( entry.Id );
		var model = look is not null ? look.Model() : CircuitPlacement.BoxModel();
		var placed = look is not null ? CircuitLooks.Place( transform, look ) : CircuitPlacement.Place( transform, model );

		var go = new GameObject( false, CircuitOwners.HierarchyName( request.Caller, "circuit_" + entry.Id.Replace( '.', '_' ) ) );
		go.WorldTransform = placed;
		go.Tags.Add( "removable" );

		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = model;
		if ( look is not null ) renderer.Tint = look.Tint;
		var collider = go.AddComponent<BoxCollider>();
		collider.Scale = model?.Bounds.Size ?? new Vector3( 50 );
		collider.Center = model?.Bounds.Center ?? Vector3.Zero;
		var body = go.AddComponent<Rigidbody>();

		var component = entry.Create( go );
		component.CatalogId = entry.Id;

		if ( weldTo.IsValid() && !ToolMode.IsWorldObject( weldTo ) )
		{
			var joint = go.AddComponent<FixedJoint>();
			joint.Attachment = Joint.AttachmentMode.LocalFrames;
			joint.LocalFrame1 = new Transform();
			joint.LocalFrame2 = Joint.GetBodyLocalFrame( weldTo, placed );
			joint.AngularFrequency = 0;
			joint.LinearFrequency = 0;
			joint.Body = weldTo;
			joint.EnableCollision = false;
		}
		else
		{
			body.MotionEnabled = false;
		}

		return CircuitHostResult.Done( go );
	}
}
