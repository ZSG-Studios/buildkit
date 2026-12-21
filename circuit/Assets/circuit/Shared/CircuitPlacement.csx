/// <summary>Validate placement coordinates before building a preview or placing a part.</summary>
public static class CircuitPlacement
{
	/// <summary>Keep wall lettering upright. On a floor or ceiling the player's right
	/// sets the reading direction, even when looking straight down or up.</summary>
	public static ToolMode.SelectionPoint Face( ToolMode.SelectionPoint point, Rotation eye )
	{
		if ( !point.IsValid() || !IsFinite( eye ) ) return point;
		var normal = point.WorldTransform().Rotation.Forward;
		if ( !IsFinite( normal ) || Math.Abs( normal.z ) < 0.707107f ) return point;
		var up = Vector3.Cross( normal, eye.Right );
		if ( up.Length < 0.01f ) return point;
		var local = point.LocalTransform;
		local.Rotation = point.GameObject.WorldRotation.Inverse * Rotation.LookAt( normal, up.Normal );
		point.LocalTransform = local;
		return point;
	}

	/// <summary>
	/// Whether every axis of <paramref name="v"/> is a real number.
	/// </summary>
	public static bool IsFinite( Vector3 v ) => float.IsFinite( v.x ) && float.IsFinite( v.y ) && float.IsFinite( v.z );

	/// <summary>
	/// Whether every part of <paramref name="r"/> is a real number.
	/// </summary>
	public static bool IsFinite( Rotation r ) => float.IsFinite( r.x ) && float.IsFinite( r.y ) && float.IsFinite( r.z ) && float.IsFinite( r.w );
}
