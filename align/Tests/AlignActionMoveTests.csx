/// <summary>
/// Move point to point and align line to line through the host hook, with slots and refusals.
/// </summary>
public static class AlignActionMoveTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var box = scene.Box( new Vector3( 0, 0, 0 ) );
			var set = new AlignConstructSet();
			var act = AlignHost.Hooks().Act;

			var request = new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = box, Constructs = set };
			check.Equal( "align.refuse.need_points", act( Connection.Local, request ).Reason, "needs two points" );

			// A point on the box and a point in the world: the box moves so they meet.
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, box, new Vector3( 10, 0, 0 ), Vector3.Zero ) );
			check.Equal( "align.refuse.need_points", act( Connection.Local, request ).Reason, "one point isn't enough" );
			AlignTestScene.Add( set, AlignConstructKind.Point, new Vector3( 50, 60, 70 ), Vector3.Zero );

			var result = act( Connection.Local, request );
			check.Equal( null, result.Reason, "move allowed" );
			check.Near( new Vector3( 40, 60, 70 ), box.WorldPosition, 0.01f, "box moved so its point is on the target" );
			check.Near( new Vector3( 50, 60, 70 ), set.Items[0].WorldOrigin(), 0.01f, "the source point came along" );
			check.True( result.UndoMarker.IsValid(), "an undo marker was made" );
			check.Equal( "#align.undo.move", result.UndoName, "undo title" );
			check.Equal( box, result.Moved, "the box was moved" );

			// Explicit slots: move from slot 2 to slot 3.
			AlignTestScene.Add( set, AlignConstructKind.Point, new Vector3( 50, 60, 170 ), Vector3.Zero );
			request.SourceSlot = 2;
			request.TargetSlot = 3;
			check.Equal( null, act( Connection.Local, request ).Reason, "slot move allowed" );
			check.Near( new Vector3( 40, 60, 170 ), box.WorldPosition, 0.01f, "moved by slot 3 minus slot 2" );
			request.TargetSlot = 2;
			check.Equal( "align.refuse.need_points", act( Connection.Local, request ).Reason, "source and target can't be the same slot" );

			// Slot 1 lost its anchor. Compacting first would silently move 3 -> 4 instead of 2 -> 3.
			var stale = new AlignConstructSet();
			var probe = scene.Box( Vector3.Zero );
			var move = new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = probe,
				Constructs = stale, SourceSlot = 2, TargetSlot = 3 };
			for ( var pass = 0; pass < 3; pass++ )
			{
				stale.Clear();
				stale.Add( new AlignConstruct { Kind = AlignConstructKind.Point, Anchored = true } );
				AlignTestScene.Add( stale, AlignConstructKind.Point, Vector3.Right * 10f, Vector3.Zero );
				AlignTestScene.Add( stale, AlignConstructKind.Point, Vector3.Right * 25f, Vector3.Zero );
				AlignTestScene.Add( stale, AlignConstructKind.Point, Vector3.Right * 80f, Vector3.Zero );
				if ( pass == 1 ) move.SourceSlot = 1;
				if ( pass == 2 ) move.SourceSlot = move.TargetSlot = 0;
				var before = probe.WorldPosition;
				var moved = act( Connection.Local, move );
				check.Equal( 3, stale.Count, "compact after resolving, including on refusal" );
				if ( pass == 1 )
				{
					check.Equal( "align.refuse.need_points", moved.Reason, "dead explicit source refuses" );
					check.Near( before, probe.WorldPosition, 0.001f, "no motion on stale source" );
					check.True( !moved.UndoMarker.IsValid(), "no undo on stale source" );
					continue;
				}
				check.Equal( null, moved.Reason, "live explicit or automatic pair accepted" );
				check.Near( before + Vector3.Right * 15f, probe.WorldPosition, 0.001f,
					pass == 0 ? "original slots 2 and 3 survive pruning" : "auto skips dead slot" );
			}

			// Align lines: a line on the box along its forward, onto a world line pointing up.
			var lineBox = scene.Box( new Vector3( 300, 0, 0 ) );
			var lines = new AlignConstructSet();
			lines.Add( AlignConstruct.Create( AlignConstructKind.Line, AlignPickMode.LineHitNormal, lineBox, new Vector3( 300, 0, 0 ), Vector3.Forward ) );
			var alignRequest = new AlignActionRequest { Mode = AlignActionMode.AlignLines, Target = lineBox, Constructs = lines, MoveOntoLine = true };
			check.Equal( "align.refuse.need_lines", act( Connection.Local, alignRequest ).Reason, "needs two lines" );
			AlignTestScene.Add( lines, AlignConstructKind.Line, new Vector3( 300, 100, 0 ), Vector3.Up );

			var aligned = act( Connection.Local, alignRequest );
			check.Equal( null, aligned.Reason, "align allowed" );
			check.Near( new Vector3( 300, 100, 0 ), lineBox.WorldPosition, 0.01f, "moved onto the target line" );
			check.Near( Vector3.Up, lineBox.WorldRotation.Forward, 0.001f, "box forward now points up" );
			check.Equal( "#align.undo.align", aligned.UndoName, "undo title" );

			alignRequest.ReverseLine = true;
			alignRequest.MoveOntoLine = false;
			act( Connection.Local, alignRequest );
			check.Near( Vector3.Down, lineBox.WorldRotation.Forward, 0.001f, "reversed: forward points down" );
			check.Near( new Vector3( 300, 100, 0 ), lineBox.WorldPosition, 0.01f, "not moved when the lines already touch" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
