/// <summary>
/// The rig's own cleanup leaves no Align state behind: after an Align move makes an undo marker,
/// <see cref="BuildkitRig.Clean"/> removes the marker, Align's hidden undo root and every index entry,
/// so the next test starts from a clean Align state.
/// </summary>
public static class BuildkitRigTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 9 );
		var scene = Game.ActiveScene;
		var cleaned = false;
		try
		{
			var prop = rig.Prop( Vector3.Zero, "bk_rig_prop" );
			var set = new AlignConstructSet();
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, prop, prop.WorldPosition, Vector3.Zero ) );
			set.Add( AlignConstruct.Create( AlignConstructKind.Point, AlignPickMode.HitPosition, null, prop.WorldPosition + Vector3.Up * 20f, Vector3.Zero ) );
			var moved = AlignHost.Hooks().Act( Connection.Local, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = prop, Constructs = set } );
			check.Equal( null, moved.Reason, "the move is allowed" );
			check.True( AlignServerHost.Undo().Count > 0, "the move lists an undo marker" );
			var root = AlignServerHost.Undo().Root( scene );
			check.True( root.IsValid() && root.Tags.Has( "align_undo" ), "the hidden undo root is there" );

			rig.Clean();
			cleaned = true;

			check.True( !root.IsValid() || root.IsDestroyed, "the index's undo root is removed by Clean" );
			check.Equal( 0, AlignServerHost.Undo().Count, "no undo marker stays listed after Clean" );
			check.Equal( 0, AlignServerHost.Undo().Owners, "no player keeps markers after Clean" );
			check.Equal( 0, AlignServerHost.Undo().QueueLength, "the server-wide queue is empty after Clean" );
			check.Equal( 0, UndoRoots( scene ), "no hidden undo root is left at the top of the scene after Clean" );
		}
		finally
		{
			if ( !cleaned ) rig.Clean();
		}

		return check.Result();
	}

	static int UndoRoots( Scene scene )
	{
		if ( scene is null ) return 0;

		var count = 0;
		foreach ( var child in scene.Children )
		{
			if ( child.IsValid() && !child.IsDestroyed && child.Tags.Has( "align_undo" ) ) count++;
		}

		return count;
	}
}
