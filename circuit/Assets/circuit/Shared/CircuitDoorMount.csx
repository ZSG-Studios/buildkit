/// <summary>One contact plane for tool ghosts, local hardware and the physical keypad.</summary>
public static class CircuitDoorMount
{
	public static string Title( string hardware )
	{
		if ( hardware == "handle" || hardware == "key" || hardware == "keypad" || hardware == "smart" )
			return "#circuit.door." + hardware;
		return "#circuit.door.bare";
	}

	static Transform Missing() => new Transform( Vector3.Zero, Rotation.Identity, Vector3.Zero );

	public static Transform Pose( GameObject root, float height, float offset, int side, string hardware = null )
	{
		if ( !root.IsValid() || root.IsDestroyed || !float.IsFinite( height ) || !float.IsFinite( offset ) ) return Missing();
		var block = root.GetComponent<BuilderProp>( true );
		var renderer = block.IsValid() && block.Renderer.IsValid() ? block.Renderer : root.GetComponent<ModelRenderer>( true );
		var model = renderer.IsValid() ? renderer.Model : null;
		if ( model is not null && !model.IsError )
			return Fit( renderer.WorldTransform, model.Bounds.Center, model.Bounds.Size, height, offset, side, hardware );
		var prop = root.GetComponent<Prop>( true );
		if ( prop.IsValid() && prop.Model is not null && !prop.Model.IsError )
			return Fit( root.WorldTransform, prop.Model.Bounds.Center, prop.Model.Bounds.Size, height, offset, side, hardware );
		var box = root.GetComponent<BoxCollider>( true );
		if ( box.IsValid() ) return Fit( box.WorldTransform, box.Center, box.Scale, height, offset, side, hardware );
		var collider = root.GetComponent<Collider>( true );
		if ( !collider.IsValid() || collider.IsTrigger ) return Missing();
		var shape = collider.LocalBounds;
		return Fit( collider.WorldTransform, shape.Center, shape.Size, height, offset, side, hardware );
	}

	static Transform Fit( Transform pose, Vector3 centre, Vector3 bounds, float height, float offset, int side, string hardware )
	{
		var size = bounds * pose.Scale;
		var pivot = pose.PointToWorld( centre );
		if ( !CircuitPlacement.IsFinite( pivot ) || !CircuitPlacement.IsFinite( size ) ||
			size.x <= 0 || size.y <= 0 || size.z <= 0 ) return Missing();

		// The thinnest scaled axis is the surface normal. A Build Tool block can have
		// any local axis pointing up. Keep the labels upright, even on inverted slabs.
		var x = pose.Rotation.Forward;
		var y = -pose.Rotation.Right;
		var z = pose.Rotation.Up;
		var normal = x;
		var a = y;
		var b = z;
		var depth = size.x;
		var across = size.y;
		var tall = size.z;
		if ( size.y < size.x && size.y <= size.z )
		{
			normal = y;
			a = x;
			depth = size.y;
			across = size.x;
		}
		else if ( size.z < size.x && size.z < size.y )
		{
			normal = z;
			b = x;
			depth = size.z;
			tall = size.x;
		}
		if ( Math.Abs( a.z ) > Math.Abs( b.z ) )
		{
			b = a;
			var swap = tall;
			tall = across;
			across = swap;
		}
		var up = b.z < 0 ? -b : b;
		var lateral = Vector3.Cross( up, normal );
		// Prefer the edge opposite a hinge pivot. Reversing the selected face
		// changes only the normal, never the position along the door.
		var latch = Vector3.Dot( pivot - pose.Position, lateral ) < -0.01f ? -1f : 1f;
		var span = Math.Max( 0f, across * 0.5f - (hardware == "keypad" ? 3.5f : 7f) );
		var rise = Math.Max( 0f, tall * 0.5f - (hardware == "keypad" ? 5f : 10f) );
		var sideways = Math.Clamp( latch * Math.Max( 0f, span - 1f ) + offset, -span, span );
		var vertical = Math.Clamp( Math.Min( 0f, 38f - tall * 0.5f ) + height, -rise, rise );
		if ( side < 0 ) normal = -normal;
		var contact = pivot + normal * (depth * 0.5f) + lateral * sideways + up * vertical;
		if ( !CircuitPlacement.IsFinite( contact ) ) return Missing();
		return new Transform( contact, Rotation.LookAt( normal, up ) );
	}

	public static int Parts( string hardware )
	{
		if ( hardware == "keypad" ) return 2;
		return hardware == "handle" || hardware == "key" || hardware == "smart" ? 1 : 0;
	}

	public static Model ModelFor( string hardware, int district = 0 )
	{
		if ( hardware == "keypad" ) return CircuitLooks.Find( "input.keypad", district )?.Model();
		if ( Parts( hardware ) != 1 ) return null;
		return CircuitLooks.Model( CircuitDistrict.Path( CircuitField.Root + "door_" + hardware + ".vmdl", district ) );
	}

	public static bool Available( string hardware, int district = 0 )
	{
		if ( hardware == "bare" ) return true;
		if ( ModelFor( hardware, district ) is null ) return false;
		return hardware != "keypad" || (CircuitField.Available( "key_idle" ) &&
			CircuitField.Available( "key" ) && CircuitField.Available( "key_wide" ));
	}

	public static Model PartModel( string hardware, int index, int district = 0 )
	{
		if ( index == 0 ) return ModelFor( hardware, district );
		if ( hardware == "keypad" && index == 1 ) return CircuitLooks.Model( CircuitField.Root + "key_idle.vmdl" );
		return null;
	}

	public static Transform KeypadBody( Transform pose, int district = 0 )
	{
		var look = CircuitLooks.Find( "input.keypad", district );
		return look is null || pose.Scale.x <= 0 ? Missing() : CircuitField.Place( pose, look );
	}

	// Authored fittings share a rear pivot. Both keypad meshes share the standalone pad's pivot.
	public static Transform PartPose( Transform pose, string hardware, Model model, int index, int district = 0 )
	{
		if ( model is null || model.IsError || model != PartModel( hardware, index, district ) ) return Missing();
		return hardware == "keypad" ? KeypadBody( pose, district ) : pose;
	}

	public static void Preview( GameObject root, string hardware, float height, float offset, int side, bool valid, int district = 0 )
	{
		var pose = Pose( root, height, offset, side, hardware );
		if ( pose.Scale.x <= 0 || !Available( hardware, district ) ) return;
		var overlay = root.Scene.DebugOverlay;
		var tint = CircuitLook.Ghost( valid );
		if ( hardware == "bare" )
		{
			var renderer = root.GetComponent<ModelRenderer>( true );
			if ( renderer.IsValid() && renderer.Model is not null && !renderer.Model.IsError )
				overlay.Model( renderer.Model, color: tint, transform: renderer.WorldTransform, castShadows: false );
			return;
		}
		for ( var i = 0; i < Parts( hardware ); i++ )
		{
			var model = PartModel( hardware, i, district );
			if ( model is null || model.IsError ) continue;
			var placed = PartPose( pose, hardware, model, i, district );
			if ( placed.Scale.x > 0 ) overlay.Model( model, color: tint, transform: placed, castShadows: false );
		}
	}
}
