/// <summary>
/// The placement math puts copy n exactly where the layout says, in prop and world space.
/// </summary>
public static class StackPlacementTests
{
	public static string Run()
	{
		var check = new StackCheck();
		var bounds = new BBox( new Vector3( -10, -20, 0 ), new Vector3( 10, 20, 30 ) );
		var origin = new Vector3( 100, 200, 300 );
		var source = new Transform( origin, Rotation.Identity );

		check.Near( Vector3.Up, StackPlacement.Axis( StackDirection.Up ), 0.001f, "up axis" );
		check.Near( Vector3.Down, StackPlacement.Axis( StackDirection.Down ), 0.001f, "down axis" );
		check.Near( Vector3.Forward, StackPlacement.Axis( StackDirection.Front ), 0.001f, "front axis" );
		check.Near( Vector3.Backward, StackPlacement.Axis( StackDirection.Back ), 0.001f, "back axis" );
		check.Near( Vector3.Left, StackPlacement.Axis( StackDirection.Left ), 0.001f, "left axis" );
		check.Near( Vector3.Right, StackPlacement.Axis( StackDirection.Right ), 0.001f, "right axis" );

		var up = new StackLayout { Direction = StackDirection.Up };
		check.Near( origin + new Vector3( 0, 0, 30 ), StackPlacement.Place( up, source, bounds, 1 ).Position, 0.01f, "up 1 moves by the height" );
		check.Near( origin + new Vector3( 0, 0, 90 ), StackPlacement.Place( up, source, bounds, 3 ).Position, 0.01f, "up 3 moves by three heights" );
		check.Near( origin, StackPlacement.Place( up, source, bounds, 0 ).Position, 0.01f, "copy 0 is the source" );

		check.Near( origin + new Vector3( 0, 0, -30 ), StackPlacement.Place( new StackLayout { Direction = StackDirection.Down }, source, bounds, 1 ).Position, 0.01f, "down" );
		check.Near( origin + new Vector3( 40, 0, 0 ), StackPlacement.Place( new StackLayout { Direction = StackDirection.Front }, source, bounds, 2 ).Position, 0.01f, "front uses the length" );
		check.Near( origin + new Vector3( -20, 0, 0 ), StackPlacement.Place( new StackLayout { Direction = StackDirection.Back }, source, bounds, 1 ).Position, 0.01f, "back" );
		check.Near( origin + new Vector3( 0, 40, 0 ), StackPlacement.Place( new StackLayout { Direction = StackDirection.Left }, source, bounds, 1 ).Position, 0.01f, "left uses the width" );
		check.Near( origin + new Vector3( 0, -40, 0 ), StackPlacement.Place( new StackLayout { Direction = StackDirection.Right }, source, bounds, 1 ).Position, 0.01f, "right" );

		var offset = new StackLayout { Direction = StackDirection.Up, Offset = new Vector3( 1, 2, 3 ) };
		check.Near( origin + new Vector3( 2, 4, 66 ), StackPlacement.Place( offset, source, bounds, 2 ).Position, 0.01f, "offset adds per step" );

		var all = StackPlacement.PlaceAll( up, source, bounds, 5 );
		check.Equal( 5, all.Count, "PlaceAll gives one transform per copy" );
		for ( int i = 0; i < all.Count; i++ )
			check.Near( StackPlacement.Place( up, source, bounds, i + 1 ).Position, all[i].Position, 0.01f, $"PlaceAll[{i}] matches Place" );
		check.Equal( 0, StackPlacement.PlaceAll( up, source, bounds, 0 ).Count, "no copies for count 0" );
		check.Equal( 0, StackPlacement.PlaceAll( null, source, bounds, 3 ).Count, "no copies without a layout" );

		// A prop turned 90 degrees: prop space follows it, world space doesn't.
		var yawed = new Transform( origin, Rotation.FromYaw( 90 ) );
		var front = new StackLayout { Direction = StackDirection.Front, Space = StackSpace.Prop };
		check.Near( origin + new Vector3( 0, 20, 0 ), StackPlacement.Place( front, yawed, bounds, 1 ).Position, 0.01f, "prop space front follows the yaw" );
		var worldFront = new StackLayout { Direction = StackDirection.Front, Space = StackSpace.World };
		check.Near( origin + new Vector3( 40, 0, 0 ), StackPlacement.Place( worldFront, yawed, bounds, 1 ).Position, 0.01f, "world front uses the turned width" );
		check.Near( 40f, StackPlacement.Extent( StackSpace.World, Vector3.Forward, Rotation.FromYaw( 90 ), Vector3.One, bounds ), 0.01f, "world extent of a turned box" );
		var worldOffset = new StackLayout { Direction = StackDirection.Up, Space = StackSpace.World, Offset = new Vector3( 5, 0, 0 ) };
		check.Near( origin + new Vector3( 5, 0, 30 ), StackPlacement.Place( worldOffset, yawed, bounds, 1 ).Position, 0.01f, "world offset stays on world axes" );

		// Scale stretches the step.
		var scaled = new Transform( origin, Rotation.Identity, new Vector3( 1, 1, 2 ) );
		var scaledCopy = StackPlacement.Place( up, scaled, bounds, 1 );
		check.Near( origin + new Vector3( 0, 0, 60 ), scaledCopy.Position, 0.01f, "scale stretches the step" );
		check.Near( new Vector3( 1, 1, 2 ), scaledCopy.Scale, 0.001f, "copies keep the scale" );

		// The rotation turns copies about their bounds centre, all the same without per-item.
		var turned = new StackLayout { Direction = StackDirection.Up, Rotation = new Angles( 0, 90, 0 ) };
		var centre = bounds.Center;
		for ( int i = 1; i <= 3; i++ )
		{
			var t = StackPlacement.Place( turned, source, bounds, i );
			check.Near( origin + centre + new Vector3( 0, 0, 30 * i ), t.PointToWorld( centre ), 0.01f, $"turned copy {i} keeps its centre on the line" );
			check.Near( 0f, Rotation.FromYaw( 90 ).Distance( t.Rotation ), 0.01f, $"turned copy {i} has the same turn" );
		}

		// Per-item rotation builds up.
		var perItem = new StackLayout { Direction = StackDirection.Up, Rotation = new Angles( 0, 30, 0 ), RotatePerItem = true };
		check.Near( 0f, Rotation.FromYaw( 90 ).Distance( StackPlacement.Place( perItem, source, bounds, 3 ).Rotation ), 0.01f, "per-item turn builds up" );
		check.Near( origin + centre + new Vector3( 0, 0, 90 ), StackPlacement.Place( perItem, source, bounds, 3 ).PointToWorld( centre ), 0.01f, "a yaw about up keeps an up stack straight" );

		// Per-item yaw while stacking forward in prop space makes an arc: half a step in each frame.
		var arc = new StackLayout { Direction = StackDirection.Front, Rotation = new Angles( 0, 90, 0 ), RotatePerItem = true };
		var arcCentre = StackPlacement.Place( arc, source, bounds, 1 ).PointToWorld( centre );
		check.Near( origin + centre + new Vector3( 10, 10, 0 ), arcCentre, 0.01f, "arc copy 1 centre" );
		var arc2 = StackPlacement.Place( arc, source, bounds, 2 ).PointToWorld( centre );
		check.Near( origin + centre + new Vector3( 0, 20, 0 ), arc2, 0.01f, "arc copy 2 centre" );

		// World space per-item marches along the world axis while turning.
		var worldSpin = new StackLayout { Direction = StackDirection.Up, Space = StackSpace.World, Rotation = new Angles( 0, 45, 0 ), RotatePerItem = true };
		var spin2 = StackPlacement.Place( worldSpin, source, bounds, 2 );
		check.Near( origin + centre + new Vector3( 0, 0, 60 ), spin2.PointToWorld( centre ), 0.01f, "world spin stays on the world axis" );
		check.Near( 0f, Rotation.FromYaw( 90 ).Distance( spin2.Rotation ), 0.01f, "world spin builds up" );

		check.True( StackPlacement.InWorld( new Transform( origin ) ), "near origin is in the world" );
		check.True( !StackPlacement.InWorld( new Transform( new Vector3( 0, 0, StackPlacement.WorldLimit * 2 ) ) ), "far away is outside" );
		check.True( !StackPlacement.InWorld( new Transform( new Vector3( float.NaN, 0, 0 ) ) ), "NaN is outside" );

		return check.Result();
	}
}
