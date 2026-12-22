/// <summary>Shared contact planes for tool ghosts, local hardware and the physical keypad.</summary>
public static class CircuitDoorMount
{
	public static string Title( string hardware )
	{
		if ( hardware == "key" || hardware == "keypad" || hardware == "smart" )
			return "#circuit.door." + hardware;
		return "";
	}

	static Transform Missing() => new Transform( Vector3.Zero, Rotation.Identity, Vector3.Zero );

	public static Transform Pose( GameObject root, string hardware ) => Mount( root, hardware, false );

	public static Transform BackPose( GameObject root, string hardware ) => Mount( root, hardware, true );

	static Transform Mount( GameObject root, string hardware, bool back )
	{
		if ( !root.IsValid() || root.IsDestroyed ) return Missing();
		var door = root.GetComponent<Sandbox.Mapping.Door>( true );
		if ( door.IsValid() ) return NativePose( door, hardware, back );
		var block = root.GetComponent<BuilderProp>( true );
		var renderer = block.IsValid() && block.Renderer.IsValid() ? block.Renderer : root.GetComponent<ModelRenderer>( true );
		var model = renderer.IsValid() ? renderer.Model : null;
		if ( model is not null && !model.IsError )
			return Fit( renderer.WorldTransform, model.Bounds.Center, model.Bounds.Size, hardware, back, model );
		var prop = root.GetComponent<Prop>( true );
		if ( prop.IsValid() && prop.Model is not null && !prop.Model.IsError )
			return Fit( root.WorldTransform, prop.Model.Bounds.Center, prop.Model.Bounds.Size, hardware, back, prop.Model );
		var box = root.GetComponent<BoxCollider>( true );
		if ( box.IsValid() ) return Fit( box.WorldTransform, box.Center, box.Scale, hardware, back );
		var collider = root.GetComponent<Collider>( true );
		if ( !collider.IsValid() || collider.IsTrigger ) return Missing();
		var shape = collider.LocalBounds;
		return Fit( collider.WorldTransform, shape.Center, shape.Size, hardware, back );
	}

	// Hammer leaves can have separate moving panels and trim. Compare face
	// areas in world units, never the bounds of the map or a neighbouring door.
	static Transform NativePose( Sandbox.Mapping.Door door, string hardware, bool back )
	{
		var leaf = door.GameObject;
		if ( !door.Active || !door.IsUsable || (door.LinkedDoor is not null && CircuitNativeDoor.Partner( leaf ) is null) ) return Missing();
		var hinge = leaf.WorldPosition;
		var rotating = door.Mode == Sandbox.Mapping.Door.DoorMode.Rotating;
		if ( rotating && door.Pivot is not null )
		{
			if ( !door.Pivot.IsValid() || door.Pivot.IsDestroyed || door.Pivot.Scene != leaf.Scene ) return Missing();
			hinge = door.Pivot.WorldPosition;
		}
		if ( !CircuitPlacement.IsFinite( hinge ) ) return Missing();

		var best = Missing();
		var area = 0f;
		foreach ( var part in leaf.GetComponentsInChildren<Component>( true, true ) )
		{
			if ( !part.Active || part.GameObject.IsDestroyed ) continue;
			Model panel = null;
			Vector3 centre;
			Vector3 bounds;
			if ( part is ModelRenderer renderer && renderer.Model is not null && !renderer.Model.IsError )
			{
				panel = renderer.Model;
				centre = panel.Bounds.Center;
				bounds = renderer.Model.Bounds.Size;
			}
			else if ( part is BoxCollider box && !box.IsTrigger )
			{
				centre = box.Center;
				bounds = box.Scale;
			}
			else if ( part is Collider collider && !collider.IsTrigger )
			{
				var shape = collider.LocalBounds;
				centre = shape.Center;
				bounds = shape.Size;
			}
			else continue;
			var pose = part.WorldTransform;
			var size = bounds * pose.Scale;
			var face = Math.Max( size.x, size.y ) * size.z;
			if ( face <= area || !float.IsFinite( face ) || CircuitNativeDoor.Resolve( part.GameObject ) != leaf ) continue;
			var candidate = Fit( pose, centre, bounds, hardware, back, rotating, hinge, panel );
			if ( candidate.Scale.x <= 0 ) continue;
			best = candidate;
			area = face;
		}
		return best;
	}

	static Transform Fit( Transform pose, Vector3 centre, Vector3 bounds, string hardware, bool back, Model panel = null )
		=> Fit( pose, centre, bounds, hardware, back, false, Vector3.Zero, panel );

	static Transform Fit( Transform pose, Vector3 centre, Vector3 bounds, string hardware, bool back, bool rotating, Vector3 hinge, Model panel )
	{
		var size = bounds * pose.Scale;
		var pivot = pose.PointToWorld( centre );
		if ( !CircuitPlacement.IsFinite( pivot ) || !CircuitPlacement.IsFinite( size ) ||
			size.x <= 0 || size.y <= 0 || size.z <= 0 ) return Missing();

		// Match the motion host's hinge at -Y in the leaf frame. The lever
		// extends inwards from the rose, with the reader directly above it.
		var frame = pose.Rotation;
		if ( size.x > size.y ) frame = frame * Rotation.FromYaw( 90f );
		var half = Math.Max( size.x, size.y ) * 0.5f;
		var depth = Math.Min( size.x, size.y ) * 0.5f;
		var top = hardware == "keypad" ? 8.55f : hardware == "smart" ? 8f : hardware == "key" ? 6.3f : 3f;
		const float gap = 0.6f;
		var scale = hardware == "handle" ? 1f : 0.9f;
		var width = hardware == "keypad" ? 2.38f : hardware == "smart" ? 2.3f : 1.8f;
		var across = scale;
		var opposite = rotating && Vector3.Dot( hinge - pivot, -frame.Right ) > 0.01f;
		var inset = hardware == "handle" ? 8f : gap + width * scale;
		if ( hardware != "handle" && panel is not null )
		{
			// Centre the plate on the flat stile, allowing clearance on both sides.
			var path = panel.Name;
			var woodA = path == "models/sbox/doors/door_a/door_a.vmdl";
			var woodB = path == "models/sbox/doors/door_b/door_b.vmdl" || path == "models/sbox/doors/door_b/door_b2.vmdl";
			var trim = woodA ? (opposite ? 3.25f : 3.98f) : woodB ? (opposite ? 4.75f : 5.25f) : 0f;
			if ( trim > 0 )
			{
				inset = trim * pose.Scale.y * 0.5f;
				// The narrow A stile leaves .19 per edge at usable keypad width.
				var clearance = opposite && woodA ? .19f : .37f;
				across = Math.Min( scale, (inset - clearance) / width );
				if ( across < .6f ) return Missing();
				depth = (back ? centre.x : 3f - centre.x) * pose.Scale.x;
			}
		}
		var rise = Math.Min( 42f, size.z - top * scale );
		// On the ribbed metal leaf the flat panel starts inside the side rail
		// and ends just below the crossbar. Both offsets are in model space.
		if ( panel?.Name == "models/sbox/doors/door_metal_a/door_metal_a.vmdl" && hardware != "handle" )
		{
			inset += 1.35f * pose.Scale.y;
			rise = 51.7f * pose.Scale.z - gap - top * scale;
			// The rear panel sits at X .3518, inside the projecting ribs.
			depth = (back ? centre.x - .3518f : 2.65f - centre.x) * pose.Scale.x;
		}
		if ( hardware != "handle" && (half * 2 < inset + 4.8f * across || rise < 1.8f * scale) ) return Missing();
		var lateral = Math.Max( 0f, half - inset );
		// Native rotating leaves can hinge at either edge. Keep the same
		// visible face and move the entire fitting opposite the pivot.
		if ( opposite ) lateral = -lateral;
		var contact = pivot + frame * new Vector3( back ? -depth : depth, lateral, rise - size.z * 0.5f );
		// Turn at the spindle so both plates stay on the same stile.
		if ( back ) frame = frame * Rotation.FromYaw( 180f );
		return CircuitPlacement.IsFinite( contact ) ? new Transform( contact, frame, new Vector3( scale, across, scale ) ) : Missing();
	}

	public static int Parts( string hardware )
	{
		if ( hardware == "keypad" ) return 2;
		if ( hardware == "key" || hardware == "smart" ) return 1;
		// Existing handle-only doors can still render after a save is restored.
		return hardware == "handle" ? 1 : 0;
	}

	public static bool Reverse( GameObject root, Transform pose )
	{
		var door = root.GetComponent<Sandbox.Mapping.Door>( true );
		if ( !door.IsValid() || door.Mode != Sandbox.Mapping.Door.DoorMode.Rotating ) return false;
		var hinge = door.Pivot.IsValid() ? door.Pivot.WorldPosition : root.WorldPosition;
		return Vector3.Dot( hinge - pose.Position, -pose.Rotation.Right ) > 0.01f;
	}

	public static Model ModelFor( string hardware, int district = 0, bool reverse = false )
	{
		if ( Parts( hardware ) == 0 || !CircuitDistrict.Valid( district ) ) return null;
		return CircuitLooks.Model( CircuitDistrict.Path( CircuitField.Root + "door_" + hardware + (reverse && hardware != "handle" ? "_reverse" : "") + ".vmdl", district ) );
	}

	public static bool Available( string hardware, int district = 0 )
	{
		if ( ModelFor( hardware, district ) is null || ModelFor( hardware, district, true ) is null ) return false;
		return hardware != "keypad" || (CircuitField.Available( "key_idle" ) &&
			CircuitField.Available( "key" ) && CircuitField.Available( "key_wide" ));
	}

	public static Model PartModel( string hardware, int index, int district = 0, bool reverse = false )
	{
		if ( index < 0 || index >= Parts( hardware ) ) return null;
		if ( index == 0 ) return ModelFor( hardware, district, reverse );
		return CircuitLooks.Model( CircuitField.Root + "key_idle.vmdl" );
	}

	// The lever and reader share one casting. Only the keypad keys move separately.
	public static Transform KeypadBody( Transform pose, int district = 0 )
	{
		if ( !CircuitDistrict.Valid( district ) || pose.Scale.x <= 0 ) return Missing();
		return new Transform( pose.PointToWorld( new Vector3( 0.82f, 0, 5.15f ) ), pose.Rotation, pose.Scale * new Vector3( 1f, .68f, .68f ) );
	}

	public static Transform PartPose( Transform pose, string hardware, Model model, int index, int district = 0, bool reverse = false )
	{
		if ( pose.Scale.x <= 0 || model is null || model.IsError || model != PartModel( hardware, index, district, reverse ) ) return Missing();
		return index == 0 ? pose : KeypadBody( pose, district );
	}

	public static void Preview( GameObject root, string hardware, bool valid, int district = 0 )
	{
		var pose = Pose( root, hardware );
		if ( pose.Scale.x <= 0 || !Available( hardware, district ) ) return;
		var reverse = Reverse( root, pose );
		PreviewFace( root, hardware, valid, district, pose, reverse );
		PreviewFace( root, hardware, valid, district, BackPose( root, hardware ), !reverse );
	}

	static void PreviewFace( GameObject root, string hardware, bool valid, int district, Transform pose, bool reverse )
	{
		if ( pose.Scale.x <= 0 ) return;
		var overlay = root.Scene.DebugOverlay;
		var tint = CircuitLook.Ghost( valid );
		for ( var i = 0; i < Parts( hardware ); i++ )
		{
			var model = PartModel( hardware, i, district, reverse );
			if ( model is null || model.IsError ) continue;
			var placed = PartPose( pose, hardware, model, i, district, reverse );
			if ( placed.Scale.x > 0 ) overlay.Model( model, color: tint, transform: placed, castShadows: false );
		}
	}
}
