//
// Host only. Chip library: entities.
//

/// <summary>
/// Entity functions: the chip itself (entity()) and its owner (owner()); any entity's position,
/// angles, velocity, mass, name, owner and direction vectors, converting between its local and
/// world space; and pushing physics objects (applyForce, applyOffsetForce, applyTorque). Reading
/// works on anything; pushing only on objects the chip's owner may change, with forces cut to
/// the policy's MaxAcceleration times the body's mass.
/// </summary>
public static class CircuitChipEntityLib
{
	/// <summary>
	/// Adds the entity functions to <paramref name="t"/>.
	/// </summary>
	public static void Register( CircuitChipFunctions t )
	{
		t.Fn( "entity", "", "e", ( r, a ) => r.Chip.GameObject );
		t.Fn( "owner", "", "e", ( r, a ) => CircuitChipSystem.PlayerObject( r.Owner ) );
		t.Fn( "noentity", "", "e", ( r, a ) => null );

		t.Method( "e", "isValid", "", "n", ( r, a ) => CircuitChipValues.Bool( E( a ).IsValid() ) );
		t.Method( "e", "pos", "", "v", ( r, a ) => E( a ).IsValid() ? E( a ).WorldPosition : Vector3.Zero );
		t.Method( "e", "ang", "", "a", ( r, a ) => E( a ).IsValid() ? E( a ).WorldRotation.Angles() : Angles.Zero );
		t.Method( "e", "forward", "", "v", ( r, a ) => E( a ).IsValid() ? E( a ).WorldRotation.Forward : Vector3.Zero );
		t.Method( "e", "right", "", "v", ( r, a ) => E( a ).IsValid() ? E( a ).WorldRotation.Right : Vector3.Zero );
		t.Method( "e", "up", "", "v", ( r, a ) => E( a ).IsValid() ? E( a ).WorldRotation.Up : Vector3.Zero );
		t.Method( "e", "vel", "", "v", ( r, a ) => Body( E( a ) )?.Velocity ?? Vector3.Zero );
		t.Method( "e", "angVel", "", "v", ( r, a ) => Body( E( a ) )?.AngularVelocity ?? Vector3.Zero );
		t.Method( "e", "mass", "", "n", ( r, a ) => (double)(Body( E( a ) )?.Mass ?? 0) );
		t.Method( "e", "name", "", "s", ( r, a ) => E( a ).IsValid() ? E( a ).Name : "" );
		t.Method( "e", "wireName", "", "s", ( r, a ) => WirePart( E( a ) )?.WireLabel ?? "" );
		t.Method( "e", "wireUUID", "", "s", ( r, a ) => WirePart( E( a ) )?.WireUUID ?? "" );
		t.Method( "e", "isPlayer", "", "n", ( r, a ) => CircuitChipValues.Bool( E( a ).IsValid() && E( a ).Components.Get<Player>() is not null ) );
		t.Method( "e", "owner", "", "e", ( r, a ) => E( a ).IsValid() ? CircuitChipSystem.PlayerObject( CircuitChipSystem.OwnerOf( E( a ) ) ) : null );
		t.Method( "e", "toWorld", "v", "v", ( r, a ) => E( a ).IsValid() ? E( a ).WorldTransform.PointToWorld( (Vector3)a[1] ) : Vector3.Zero );
		t.Method( "e", "toLocal", "v", "v", ( r, a ) => E( a ).IsValid() ? E( a ).WorldTransform.PointToLocal( (Vector3)a[1] ) : Vector3.Zero );
		t.Method( "e", "model", "", "s", ( r, a ) => E( a ).IsValid() ? E( a ).GetComponent<ModelRenderer>()?.Model?.ResourcePath ?? "" : "" );

		t.Method( "e", "applyForce", "v", "", ( r, a ) => Push( r, E( a ), (Vector3)a[1], Vector3.Zero, false, false ), 5 );
		t.Method( "e", "applyOffsetForce", "vv", "", ( r, a ) => Push( r, E( a ), (Vector3)a[1], (Vector3)a[2], true, false ), 5 );
		t.Method( "e", "applyTorque", "v", "", ( r, a ) => Push( r, E( a ), (Vector3)a[1], Vector3.Zero, false, true ), 5 );
	}

	static GameObject E( object[] a ) => a[0] as GameObject;

	static CircuitComponent WirePart( GameObject entity )
	{
		if ( !entity.IsValid() ) return null;
		var part = entity.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		return part.IsValid() ? part : null;
	}

	/// <summary>
	/// The physics body of <paramref name="entity"/> (its own or an ancestor's), or null.
	/// </summary>
	public static Rigidbody Body( GameObject entity )
	{
		if ( !entity.IsValid() ) return null;
		return entity.Components.Get<Rigidbody>( FindMode.Enabled | FindMode.InSelf | FindMode.InAncestors );
	}

	/// <summary>
	/// Whether vector <paramref name="v"/> has no NaN or infinite axis.
	/// </summary>
	public static bool IsFinite( Vector3 v ) => float.IsFinite( v.x ) && float.IsFinite( v.y ) && float.IsFinite( v.z );

	static object Push( CircuitChipRuntime runtime, GameObject entity, Vector3 force, Vector3 at, bool offset, bool torque )
	{
		var body = Body( entity );
		if ( body is null || !IsFinite( force ) || (offset && !IsFinite( at )) ) return null;
		if ( !CircuitChipSystem.MayChange( runtime, body.GameObject ) ) return null;

		var limit = runtime.Policy.MaxAcceleration * Math.Max( body.Mass, 0.001f );
		if ( force.Length > limit ) force = force.Normal * limit;
		runtime.LastForce = force;
		// A far point would turn a small force into an enormous torque.
		if ( offset ) at = body.GameObject.GetBounds().ClosestPoint( at );

		if ( torque ) body.ApplyTorque( force );
		else if ( offset ) body.ApplyForceAt( at, force );
		else body.ApplyForce( force );

		return null;
	}
}
