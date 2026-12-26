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
	/// A fading door attaches to the existing prop and returns only an undo marker.
	/// Other components are made just off the surface, welded to the object they were placed on
	/// or frozen when that is null or the world. The object starts
	/// disabled and not networked: the tool sets its owner, then spawns it.
	/// </summary>
	public static CircuitHostResult Spawn( CircuitSpawnRequest request )
	{
		if ( request?.Caller is null ) return CircuitHostResult.Refuse( "circuit.refuse.unavailable" );
		if ( request.Label is not null && request.Label.Length > 256 ) return CircuitHostResult.Refuse( "circuit.refuse.unknown_component" );

		var entry = CircuitCatalog.Find( request.Entry );
		var transform = request.Surface;
		var weldTo = request.WeldTo;
		if ( entry is null ) return CircuitHostResult.Refuse( "circuit.refuse.unknown_component" );
		if ( !CircuitPlacement.IsFinite( transform.Position ) || !CircuitPlacement.IsFinite( transform.Rotation ) )
			return CircuitHostResult.Refuse( "circuit.refuse.no_surface" );

		if ( entry.Id == "control.fading_door" ) return CircuitDoorAttach.Attach( request );
		if ( entry.IsExtension && CircuitExtensions.BodyOf( entry.Id ) is { } make ) return SpawnBody( request, entry, make );

		var look = CircuitLooks.Find( entry.Id, request.District );
		var model = look?.Model();
		if ( model is null || model.IsError || !CircuitPlacer.AttachmentsReady( entry.Id ) )
			return CircuitHostResult.Refuse( "circuit.refuse.model_missing" );
		var placed = CircuitTvSize.Place( transform, look, request.TvScale );
		if ( !CircuitPlacement.IsFinite( placed.Position ) || !CircuitPlacement.IsFinite( placed.Scale ) )
			return CircuitHostResult.Refuse( "circuit.refuse.no_surface" );

		var go = new GameObject( false, CircuitOwners.HierarchyName( request.Caller, "circuit_" + entry.Id.Replace( '.', '_' ) ) );
		go.WorldTransform = placed;
		go.Tags.Add( "removable" );

		var renderer = go.AddComponent<ModelRenderer>();
		renderer.Model = model;
		renderer.Tint = look.Tint;
		var collider = go.AddComponent<BoxCollider>();
		collider.Scale = model.Bounds.Size;
		collider.Center = model.Bounds.Center;
		CircuitField.Fit( look, renderer, collider );
		var body = go.AddComponent<Rigidbody>();

		var component = entry.IsExtension ? CreateExtension( entry, go ) : entry.Create( go );
		if ( !component.IsValid() || component.GameObject != go )
		{
			// Only retire our inactive candidate, never a foreign factory result.
			if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
			return CircuitHostResult.Refuse( "circuit.refuse.unknown_component" );
		}
		if ( !entry.IsExtension ) component.CatalogId = entry.Id;
		component.WireLabel = request.Label;
		if ( component is CircuitDigitalScreen grid ) grid.Width = 17.2f;

		// Extension creation can change the selected support. Check it immediately before welding.
		if ( weldTo is not null && (!weldTo.IsValid() || weldTo.IsDestroyed ||
			(!ToolMode.IsWorldObject( weldTo ) && !CircuitServerAdapter.CanBuild( request.Caller, weldTo ))) )
		{
			go.Destroy();
			return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );
		}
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

	// An extension with its own object keeps its colliders and physics. Circuit only poses,
	// owns and welds or freezes it.
	static CircuitHostResult SpawnBody( CircuitSpawnRequest request, CircuitCatalogEntry entry, System.Func<GameObject> make )
	{
		GameObject go = null;
		try { go = make(); }
		catch ( Exception e ) { Log.Warning( $"Circuit body for {entry.Id} failed: {e.Message}" ); }
		if ( !go.IsValid() ) return CircuitHostResult.Refuse( "circuit.refuse.model_missing" );
		if ( go.Enabled || go.Root != go )
		{
			go.Destroy();
			return CircuitHostResult.Refuse( "circuit.refuse.unknown_component" );
		}
		go.WorldTransform = CircuitExtensions.BodyPose( request.Surface );
		go.Tags.Add( "removable" );

		var component = CreateExtension( entry, go );
		if ( !component.IsValid() || component.GameObject != go )
		{
			// A part that refused has told the player why: an empty reason sends nothing more.
			var told = go.IsValid() && !go.IsDestroyed && go.Tags.Has( CircuitExtensions.RefusedTag );
			if ( go.IsValid() && !go.IsDestroyed ) go.Destroy();
			return CircuitHostResult.Refuse( told ? "" : "circuit.refuse.unknown_component" );
		}
		component.WireLabel = request.Label;

		var weldTo = request.WeldTo;
		if ( weldTo is not null && (!weldTo.IsValid() || weldTo.IsDestroyed ||
			(!ToolMode.IsWorldObject( weldTo ) && !CircuitServerAdapter.CanBuild( request.Caller, weldTo ))) )
		{
			go.Destroy();
			return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );
		}
		if ( weldTo.IsValid() && !ToolMode.IsWorldObject( weldTo ) )
		{
			var joint = go.AddComponent<FixedJoint>();
			joint.Attachment = Joint.AttachmentMode.LocalFrames;
			joint.LocalFrame1 = new Transform();
			joint.LocalFrame2 = Joint.GetBodyLocalFrame( weldTo, go.WorldTransform );
			joint.AngularFrequency = 0;
			joint.LinearFrequency = 0;
			joint.Body = weldTo;
			joint.EnableCollision = false;
		}
		else if ( go.GetComponent<Rigidbody>( true ) is { } rigid )
		{
			rigid.MotionEnabled = false;
		}

		return CircuitHostResult.Done( go );
	}

	static CircuitComponent CreateExtension( CircuitCatalogEntry entry, GameObject go )
	{
		try
		{
			var part = entry.Create( go );
			if ( !go.IsValid() || go.IsDestroyed || go.Enabled || go.Root != go ||
				!part.IsValid() || part.GameObject != go || !part.Enabled ||
				go.Components.GetAll<CircuitComponent>( FindMode.EverythingInSelf ).Count() != 1 ) return null;
			part.CatalogId = entry.Id;
			if ( part.Ports is null || go.IsDestroyed || !CircuitCatalog.Allowed( part ) || !part.BindFreshExtension( entry ) ) return null;
			return part;
		}
		catch { return null; }
	}
}
