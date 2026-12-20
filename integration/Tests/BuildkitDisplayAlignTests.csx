/// <summary>
/// Align moves and turns a wired text monitor. Check the face axes used by CircuitLookPanels,
/// both endpoints and fresh values after each action and each player undo.
/// </summary>
public static class BuildkitDisplayAlignTests
{
	static void Pose( BuildkitCheck check, Transform expected, Transform actual, string stage )
	{
		check.Near( expected.Position, actual.Position, 0.01f, $"{stage} position" );
		check.Near( expected.Rotation.Forward, actual.Rotation.Forward, 0.001f, $"{stage} forward" );
		check.Near( expected.Rotation.Up, actual.Rotation.Up, 0.001f, $"{stage} up" );
		check.Near( expected.Scale, actual.Scale, 0.001f, $"{stage} scale" );
	}

	public static string Run()
	{
		var check = new BuildkitCheck();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "local player available for Align undo" );
		if ( !player.IsValid() ) return check.Result();

		var rig = new BuildkitRig( -8 );
		var holder = new GameObject( player.GameObject, true, "bk_display_align_tool" );
		try
		{
			var tool = holder.AddComponent<AlignTool>( false );
			var source = rig.Circuit( "gate.add", Vector3.Zero, "bk_display_source" );
			var screen = (CircuitTextScreen)rig.Circuit( "display.text_screen", new Vector3( 120, 0, 0 ), "bk_display_monitor" );
			var target = screen.GameObject;
			var fixedSource = source.GameObject.WorldTransform;
			var start = target.WorldTransform;
			var link = rig.Wire( source, "Out", screen, "Value" );
			check.Equal( null, link, "wire the monitor's numeric input" );
			if ( link is not null ) return check.Result();
			var wire = screen.WireInto( "Value" );

			void Verify( Transform expected, int value, string stage )
			{
				check.True( source.IsValid() && screen.IsValid(), $"{stage} endpoints survive" );
				if ( !source.IsValid() || !screen.IsValid() ) return;
				Pose( check, fixedSource, source.GameObject.WorldTransform, $"{stage} source" );
				Pose( check, expected, target.WorldTransform, $"{stage} monitor" );
				check.True( wire is not null && wire.IsLive && wire.Source == source && screen.WireInto( "Value" ) == wire, $"{stage} original wire" );
				BuildkitRig.Feed( source, "A", CircuitValue.Of( (double)value ) );
				// Showing includes updates waiting for the next screen send window.
				check.Equal( value.ToString(), screen.Showing, $"{stage} fresh monitor value" );
			}

			Verify( start, 11, "initial" );
			var moved = new Transform( start.Position + new Vector3( 0, 160, 32 ), start.Rotation, start.Scale );
			var set = tool.Constructs;
			set.Clear();
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, target, start.Position, Vector3.Zero ) );
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, moved.Position, Vector3.Zero ) );
			var move = new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = target, Constructs = set };
			var reason = tool.RunAction( rig.Caller, move );
			check.Equal( null, reason, "move monitor" );
			if ( reason is not null ) return check.Result();
			Verify( moved, 22, "moved" );

			set.Clear();
			set.Add( AlignConstruct.Create( AlignConstructKind.Line, AlignPickMode.HitPosition, null, moved.Position, Vector3.Up ) );
			var turn = new AlignActionRequest { Mode = AlignActionMode.RotateAroundLine, Target = target, Constructs = set, RotateAngle = 90f };
			reason = tool.RunAction( rig.Caller, turn );
			check.Equal( null, reason, "rotate monitor" );
			if ( reason is null )
			{
				var turned = new Transform( moved.Position, Rotation.FromYaw( 90f ) * moved.Rotation, moved.Scale );
				Verify( turned, 33, "turned" );
				Player.RunUndo( rig.Caller );
				Verify( moved, 44, "turn undone" );
			}

			Player.RunUndo( rig.Caller );
			Verify( start, 55, "move undone" );
		}
		finally
		{
			holder.DestroyImmediate();
			rig.Clean();
		}

		return check.Result();
	}
}
