/// <summary>
/// AlignMath's grid snapping, offsets and nudges.
/// </summary>
public static class AlignMathGridTests
{
	public static string Run()
	{
		var check = new AlignCheck();

		check.Near( 16f, AlignMath.Snap( 13f, 8f ), 0.0001f, "13 snaps to 16 on an 8 grid" );
		check.Near( 8f, AlignMath.Snap( 11.9f, 8f ), 0.0001f, "11.9 snaps to 8" );
		check.Near( -8f, AlignMath.Snap( -9f, 8f ), 0.0001f, "negative values snap too" );
		check.Near( 13f, AlignMath.Snap( 13f, 0f ), 0.0001f, "zero step leaves it" );
		check.Near( new Vector3( 0.5f, 1f, -0.5f ), AlignMath.Snap( new Vector3( 0.6f, 0.9f, -0.4f ), 0.5f ), 0.0001f, "vector snap" );

		var angles = AlignMath.Snap( new Angles( 14, 52, -8 ), 15f );
		check.Near( 15f, angles.pitch, 0.0001f, "pitch snap" );
		check.Near( 45f, angles.yaw, 0.0001f, "yaw snap" );
		check.Near( -15f, angles.roll, 0.0001f, "roll snap" );

		var t = new Transform( new Vector3( 3, 13, -5 ), Rotation.From( 2, 47, 0 ), 1.5f );
		var snapped = AlignMath.SnapToGrid( t, 8f, 15f );
		check.Near( new Vector3( 0, 16, -8 ), snapped.Position, 0.0001f, "position on the grid" );
		AlignTestAsserts.Same( check, Rotation.From( 0, 45, 0 ), snapped.Rotation, "angles on 15 degree steps" );
		check.Near( 1.5f, snapped.Scale.x, 0.0001f, "scale kept" );
		AlignTestAsserts.Same( check, t.Rotation, AlignMath.SnapToGrid( t, 8f, 0f ).Rotation, "angle step 0 keeps the rotation" );

		// Offsets: a prop turned 90 degrees left.
		var prop = new Transform( new Vector3( 10, 0, 0 ), Rotation.FromYaw( 90 ) );
		var local = AlignMath.Offset( prop, new Vector3( 5, 0, 0 ), new Angles( 0, 90, 0 ), AlignSpace.Local );
		check.Near( new Vector3( 10, 5, 0 ), local.Position, 0.001f, "local offset follows the prop's forward" );
		check.Near( Vector3.Backward, local.Rotation.Forward, 0.001f, "local turn adds to the prop's yaw" );

		var world = AlignMath.Offset( prop, new Vector3( 5, 0, 0 ), new Angles( 0, 90, 0 ), AlignSpace.World );
		check.Near( new Vector3( 15, 0, 0 ), world.Position, 0.001f, "world offset follows world x" );
		check.Near( Vector3.Backward, world.Rotation.Forward, 0.001f, "world yaw turn" );

		var pitched = new Transform( Vector3.Zero, Rotation.FromPitch( 90 ) );
		var localRoll = AlignMath.Offset( pitched, Vector3.Zero, new Angles( 0, 0, 90 ), AlignSpace.Local );
		var worldRoll = AlignMath.Offset( pitched, Vector3.Zero, new Angles( 0, 0, 90 ), AlignSpace.World );
		check.Near( pitched.Rotation.Forward, localRoll.Rotation.Forward, 0.001f, "local roll keeps the prop's forward" );
		check.True( worldRoll.Rotation.Forward.Distance( pitched.Rotation.Forward ) > 0.5f || worldRoll.Rotation.Up.Distance( localRoll.Rotation.Up ) > 0.5f, "world roll differs from local roll" );

		// Axes and nudges.
		check.Near( Vector3.Left, AlignMath.Axis( AlignNudgeDirection.Forward, Rotation.FromYaw( 90 ) ), 0.001f, "forward axis of a turned prop" );
		check.Near( Vector3.Down, AlignMath.Axis( AlignNudgeDirection.Down, Rotation.Identity ), 0.001f, "world down" );
		check.Near( Vector3.Right, AlignMath.Axis( AlignNudgeDirection.Right, Rotation.Identity ), 0.001f, "world right" );
		check.Near( Vector3.Backward, AlignMath.Axis( AlignNudgeDirection.Back, Rotation.Identity ), 0.001f, "world back" );

		check.Near( new Vector3( 10, 2.5f, 0 ), AlignMath.NudgeMove( prop, AlignNudgeDirection.Forward, 2.5f, AlignSpace.Local ).Position, 0.001f, "local nudge move" );
		check.Near( new Vector3( 10, 0, 2.5f ), AlignMath.NudgeMove( prop, AlignNudgeDirection.Up, 2.5f, AlignSpace.World ).Position, 0.001f, "world nudge move" );

		var nudged = AlignMath.NudgeRotate( prop, AlignNudgeDirection.Up, 90f, AlignSpace.World );
		check.Near( prop.Position, nudged.Position, 0.001f, "nudge rotate turns in place" );
		check.Near( Vector3.Backward, nudged.Rotation.Forward, 0.001f, "nudge rotate around world up" );

		check.True( AlignMath.IsFinite( prop ), "a normal transform is finite" );
		check.True( !AlignMath.IsFinite( new Transform( new Vector3( float.NaN, 0, 0 ) ) ), "NaN isn't finite" );

		return check.Result();
	}
}
