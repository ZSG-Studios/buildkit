/// <summary>Shared cap geometry. Use collider dimensions for both mounted field keys and the stock harness.</summary>
public static class CircuitKeypadLayout
{
	public const int Display = 14;
	/// <summary>How far the wall keypad's keys sit below the housing centre, leaving room for its name tag. Doors keep theirs centred.</summary>
	public const float Drop = 0.37f;
	/// <summary>The wall keypad's readout on the face from <see cref="Surface"/>.</summary>
	public static readonly Vector3 WallDisplay = new Vector3( 0.335f, 0, 0.342f );

	// Origin on the housing's +X face. Scale is cap depth, housing width and height.
	public static Transform Surface( GameObject pad )
	{
		if ( !pad.IsValid() ) return new Transform( Vector3.Zero, Rotation.Identity, Vector3.Zero );
		var box = pad.Components.Get<BoxCollider>( FindMode.EverythingInSelf );
		if ( !box.IsValid() ) return new Transform( Vector3.Zero, Rotation.Identity, Vector3.Zero );
		var pose = pad.WorldTransform;
		var size = box.Scale * pose.Scale;
		var front = pose.PointToWorld( box.Center ) + pose.Rotation.Forward * (size.x * 0.5f);
		if ( !CircuitPlacement.IsFinite( size ) || !CircuitPlacement.IsFinite( front ) ||
			size.x <= 0 || size.y <= 0 || size.z <= 0 ) return new Transform( Vector3.Zero, Rotation.Identity, Vector3.Zero );
		if ( CircuitField.Uses( pad, "keypad" ) )
		{
			var depth = 0.34f * pose.Scale.x;
			return new Transform( front - pose.Rotation.Forward * depth - pose.Rotation.Up * (Drop * pose.Scale.z), pose.Rotation, new Vector3( depth, size.y, size.z ) );
		}
		return new Transform( front, pose.Rotation, new Vector3( Math.Min( size.y, size.z ) * 0.022f, size.y, size.z ) );
	}

	// As seen looking at the +X face from outside, screen right points along local +Y.
	public static Vector3 Centre( int key, bool field = false )
	{
		if ( field )
		{
			if ( key == Display ) return new Vector3( 0.49f, 0, 0.368f );
			if ( key >= 12 ) return new Vector3( 1f, (key - 12.5f) * 3.03f / 7f, -0.3448f );
			var index = key == 0 ? 10 : key == 10 ? 9 : key == 11 ? 11 : key - 1;
			return new Vector3( 1f, (index % 3 - 1) * 2.02f / 7f, 0.2168f - (index / 3) * 0.1404f );
		}
		if ( key == Display ) return new Vector3( 1f, 0, 0.39f );
		if ( key >= 12 ) return new Vector3( 1f, key == 12 ? -0.23f : 0.23f, -0.39f );
		var cell = key == 0 ? 10 : key == 10 ? 9 : key == 11 ? 11 : key - 1;
		return new Vector3( 1f, (cell % 3 - 1) * 0.306f, 0.234f - (cell / 3) * 0.156f );
	}

	public static float Width( int key, bool field = false ) => field
		? (key == Display ? 3.74f : key >= 12 ? 2.81f : 1.8f) / 7f
		: key == Display ? 0.89f : key >= 12 ? 0.43f : 0.278f;
	public const float Height = 0.132f;

	public static int Pick( GameObject pad, Ray ray )
	{
		return PickFace( Surface( pad ), ray, CircuitField.Uses( pad, "keypad" ) );
	}

	public static int PickFace( Transform face, Ray ray, bool field = false )
		=> Math.Max( -1, PickSurface( face, ray, field ) );

	// A gap or display on this face keeps the pending entry, but cannot activate a key.
	// -2 misses the face, -1 is on the face between keys.
	public static int PickSurface( Transform face, Ray ray, bool field )
	{
		if ( face.Scale.x <= 0 || face.Scale.y <= 0 || face.Scale.z <= 0 ) return -2;
		var normal = face.Rotation.Forward;
		var approach = -Vector3.Dot( ray.Forward, normal );
		if ( approach <= 0.0001f ) return -2;
		var distance = (Vector3.Dot( ray.Position - face.Position, normal ) - face.Scale.x) / approach;
		if ( !float.IsFinite( distance ) || distance < 0 ) return -2;
		var offset = ray.Project( distance ) - face.Position;
		var horizontal = -Vector3.Dot( offset, face.Rotation.Right ) / face.Scale.y;
		var vertical = Vector3.Dot( offset, face.Rotation.Up ) / face.Scale.z;
		if ( Math.Abs( horizontal ) > 0.5f || Math.Abs( vertical ) > 0.5f ) return -2;
		for ( var key = 0; key < Display; key++ )
		{
			var centre = Centre( key, field );
			if ( Math.Abs( horizontal - centre.y ) <= Width( key, field ) * 0.5f &&
				Math.Abs( vertical - centre.z ) <= (field ? 0.1184f : Height) * 0.5f ) return key;
		}
		return -1;
	}
}
