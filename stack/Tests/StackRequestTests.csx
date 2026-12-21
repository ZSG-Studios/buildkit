/// <summary>
/// StackRequest.From clamps every untrusted value into range.
/// </summary>
public static class StackRequestTests
{
	public static string Run()
	{
		var check = new StackCheck();

		var ok = StackRequest.From( 5, (int)StackDirection.Left, (int)StackSpace.World, new Vector3( 1, 2, 3 ), new Angles( 10, 20, 30 ), true,
			true, (int)StackWeld.Chain, true, true, false, true );
		check.Equal( 5, ok.Count, "count kept" );
		check.Equal( StackDirection.Left, ok.Layout.Direction, "direction kept" );
		check.Equal( StackSpace.World, ok.Layout.Space, "space kept" );
		check.Near( new Vector3( 1, 2, 3 ), ok.Layout.Offset, 0.001f, "offset kept" );
		check.Near( 20f, ok.Layout.Rotation.yaw, 0.001f, "rotation kept" );
		check.True( ok.Layout.RotatePerItem, "per item kept" );
		check.True( ok.Freeze, "freeze kept" );
		check.Equal( StackWeld.Chain, ok.Weld, "weld kept" );
		check.True( ok.NoCollide, "no-collide kept" );
		check.True( ok.CopyMaterial, "copy material kept" );
		check.True( !ok.CopyColour, "copy colour kept" );
		check.True( ok.CopyPhysics, "copy physics kept" );

		var bad = StackRequest.From( -4, 99, 7, new Vector3( float.NaN, 1e9f, -1e9f ), new Angles( float.PositiveInfinity, 1000, -1000 ), false,
			false, -1, false, false, false, false );
		check.Equal( 1, bad.Count, "count at least 1" );
		check.Equal( StackDirection.Up, bad.Layout.Direction, "unknown direction becomes up" );
		check.Equal( StackSpace.Prop, bad.Layout.Space, "unknown space becomes prop" );
		check.Near( 0f, bad.Layout.Offset.x, 0.001f, "NaN offset becomes 0" );
		check.Near( 512f, bad.Layout.Offset.y, 0.001f, "huge offset clamped" );
		check.Near( -512f, bad.Layout.Offset.z, 0.001f, "huge negative offset clamped" );
		var wide = StackRequest.From( 1, 0, 0, new Vector3( -512.125f, 64.125f, 511.875f ), Angles.Zero,
			false, false, 0, false, false, false, false );
		check.Near( new Vector3( -512f, 64.125f, 511.875f ), wide.Layout.Offset, 0.001f, "host clamps each axis independently beyond slider travel" );
		check.Near( 0f, bad.Layout.Rotation.pitch, 0.001f, "infinite angle becomes 0" );
		check.Near( 180f, bad.Layout.Rotation.yaw, 0.001f, "big angle clamped" );
		check.Near( -180f, bad.Layout.Rotation.roll, 0.001f, "big negative angle clamped" );
		check.Equal( StackWeld.None, bad.Weld, "unknown weld becomes none" );
		check.Equal( StackWeld.None, StackRequest.From( 1, 0, 0, Vector3.Zero, Angles.Zero, false, false, 3, false, false, false, false ).Weld, "weld past the end becomes none" );

		check.Equal( 10, StackRequest.From( int.MaxValue, 0, 0, Vector3.Zero, Angles.Zero, false, false, 0, false, false, false, false ).Count, "count capped" );

		return check.Result();
	}
}
