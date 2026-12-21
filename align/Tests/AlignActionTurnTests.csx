/// <summary>
/// Rotate around a line and mirror across a plane through the host hook.
/// </summary>
public static class AlignActionTurnTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var act = AlignHost.Hooks().Act;
			var box = scene.Box( new Vector3( 10, 0, 0 ) );
			var set = new AlignConstructSet();

			var rotate = new AlignActionRequest { Mode = AlignActionMode.RotateAroundLine, Target = box, Constructs = set, RotateAngle = 90f };
			check.Equal( "align.refuse.need_line", act( Connection.Local, rotate ).Reason, "needs a line" );

			AlignTestScene.Add( set, AlignConstructKind.Line, Vector3.Zero, Vector3.Up );
			var rotated = act( Connection.Local, rotate );
			check.Equal( null, rotated.Reason, "rotate allowed" );
			check.Near( new Vector3( 0, 10, 0 ), box.WorldPosition, 0.01f, "box swung around the line" );
			check.Near( Vector3.Left, box.WorldRotation.Forward, 0.001f, "and turned with it" );
			check.Equal( "#align.undo.rotate", rotated.UndoName, "undo title" );

			rotate.RotateAngle = 10000f;
			act( Connection.Local, rotate );
			check.Near( new Vector3( 0, -10, 0 ), box.WorldPosition, 0.01f, "a huge angle is clamped to a half-turn about the line" );
			check.Near( Vector3.Right, box.WorldRotation.Forward, 0.001f, "the half-turn also reverses facing" );

			var mirrorBox = scene.Box( new Vector3( 40, 5, 0 ), Rotation.FromYaw( 30 ) );
			var planes = new AlignConstructSet();
			var mirror = new AlignActionRequest { Mode = AlignActionMode.Mirror, Target = mirrorBox, Constructs = planes };
			check.Equal( "align.refuse.need_plane", act( Connection.Local, mirror ).Reason, "needs a plane" );

			AlignTestScene.Add( planes, AlignConstructKind.Plane, new Vector3( 20, 0, 0 ), Vector3.Forward );
			var before = mirrorBox.WorldTransform;
			var mirrored = act( Connection.Local, mirror );
			check.Equal( null, mirrored.Reason, "mirror allowed" );
			check.Near( new Vector3( 0, 5, 0 ), mirrorBox.WorldPosition, 0.01f, "reflected across x = 20" );
			check.Near( AlignMath.ReflectVector( before.Rotation.Forward, Vector3.Forward ), mirrorBox.WorldRotation.Forward, 0.001f, "forward reflected" );
			check.Equal( "#align.undo.mirror", mirrored.UndoName, "undo title" );

			act( Connection.Local, mirror );
			AlignTestAsserts.Same( check, before, mirrorBox.WorldTransform, "mirroring twice puts it back" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
