//
// Host only. Makes the objects Circuit's spawning tools place.
//

/// <summary>
/// Makes catalogue components on the host: a small chip-sized box carrying the component,
/// welded to the prop it was placed on, or frozen in place on the world.
/// </summary>
public static class CircuitSpawner
{
	/// <summary>
	/// The model every Circuit component uses until Phase 5 brings its own art.
	/// </summary>
	public const string ModelPath = "models/dev/box.vmdl";

	/// <summary>
	/// How big the box is, as a fraction of the model.
	/// </summary>
	public const float Scale = 0.2f;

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
		if ( !IsFinite( transform.Position ) ) return CircuitHostResult.Refuse( "circuit.refuse.no_target" );

		var model = Model.Load( ModelPath );
		var half = (model?.Bounds.Size.x ?? 50) * Scale * 0.5f;
		var placed = new Transform( transform.Position + transform.Rotation.Forward * half, transform.Rotation, Scale );

		var go = new GameObject( false, "circuit_" + entry.Id.Replace( '.', '_' ) );
		go.WorldTransform = placed;
		go.Tags.Add( "removable" );

		go.AddComponent<ModelRenderer>().Model = model;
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

	static bool IsFinite( Vector3 v ) => float.IsFinite( v.x ) && float.IsFinite( v.y ) && float.IsFinite( v.z );
}
