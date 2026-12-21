/// <summary>One guarded quarter-turn around the narrow face's vertical edge.
/// The conservative swept box includes both endpoints and the arc between.</summary>
public sealed class CircuitDoorMotionHost
{
	public Transform Pose { get; set; }

	static bool Finite( Vector3 v ) => float.IsFinite( v.x ) && float.IsFinite( v.y ) && float.IsFinite( v.z );

	public static CircuitDoorMotionHost Swing( GameObject root, Connection caller, int direction )
	{
		if ( !Networking.IsHost || caller is null || (direction != 1 && direction != -1) ) return null;
		var model = CircuitDoorApi.Body( root );
		if ( model is null || !CircuitSystem.QueryFor( caller.Id ) ) return null;
		var scale = root.WorldScale;
		if ( !Finite( scale ) || scale.x <= 0 || scale.y <= 0 || scale.z <= 0 ) return null;
		var min = model.Bounds.Mins;
		var max = model.Bounds.Maxs;
		var rigid = root.GetComponent<Rigidbody>( true );
		if ( rigid.IsValid() && rigid.Joints.Any() ) return null;
		var count = 0;
		foreach ( var joint in root.Components.GetAll<Joint>( FindMode.Enabled | FindMode.InSelf | FindMode.InDescendants ) )
			if ( joint.Active ) return null;
		foreach ( var collider in root.Components.GetAll<Collider>( FindMode.Enabled | FindMode.InSelf | FindMode.InDescendants ) )
		{
			if ( ++count > 16 || collider.GameObject != root || collider.Joints.Any() ) return null;
			if ( collider.IsTrigger ) continue;
			var shape = collider.LocalBounds;
			min = new Vector3( MathF.Min( min.x, shape.Mins.x ), MathF.Min( min.y, shape.Mins.y ), MathF.Min( min.z, shape.Mins.z ) );
			max = new Vector3( MathF.Max( max.x, shape.Maxs.x ), MathF.Max( max.y, shape.Maxs.y ), MathF.Max( max.z, shape.Maxs.z ) );
		}
		var size = (max - min) * scale;
		var center = root.WorldTransform.PointToWorld( (min + max) * 0.5f );
		if ( !Finite( center ) || !Finite( size ) || size.x <= 0 || size.y <= 0 || size.z <= 0 ||
			size.x > 512 || size.y > 512 || size.z > 512 ) return null;
		var width = MathF.Max( size.x, size.y );
		var half = MathF.Min( size.x, size.y ) * 0.5f;
		var frame = root.WorldRotation;
		if ( size.x > size.y ) frame = frame * Rotation.FromYaw( 90f );
		var hinge = center - frame * new Vector3( 0, width * 0.5f, 0 );
		// Across the sweep each radial axis ranges from -half to the
		// far corner's radius. A positive local yaw swings toward -X.
		var radius = MathF.Sqrt( width * width + half * half );
		var mid = (radius - half) * 0.5f;
		var origin = hinge + frame * new Vector3( -direction * mid, mid, 0 );
		var extent = new Vector3( radius + half, radius + half, size.z );
		var hit = root.Scene.Trace.Box( extent, origin, origin + frame.Forward * 0.01f )
			.Rotated( frame ).IgnoreGameObjectHierarchy( root ).Run();
		if ( hit.Hit || hit.StartedSolid ) return null;
		var rotation = root.WorldRotation * Rotation.FromYaw( direction * 90f );
		var pivot = root.WorldRotation.Inverse * (hinge - root.WorldPosition);
		return new CircuitDoorMotionHost { Pose = new Transform( hinge - rotation * pivot, rotation, scale ) };
	}
}
