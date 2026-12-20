/// <summary>
/// The rig's own cleanup leaves nothing behind for the next test: after an Align move makes an undo
/// marker, <see cref="BuildkitRig.Clean"/> removes the marker, Align's hidden undo root and every
/// index entry; and simulated owners, keyed objects, queued removal roots and driven clocks are all
/// cleared in every addon, so a test that forgets its seam can't skew the ones after it.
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

			// Leave every seam dirty on purpose: BuildkitRig.Clean has to empty all of them.
			BuildkitRig.Simulate( 3 );
			BuildkitRig.Assign( prop, BuildkitRig.Owner( 0 ) );
			CircuitClock.State().Override = () => 1000.0;

			check.True( CircuitOwners.State().Simulated.Count > 0 && BlueprintOwners.State().Simulated.Count > 0 && StackOwners.State().Simulated.Count > 0 && AlignOwners.State().Simulated.Count > 0, "the owners are simulated in all four seams" );
			check.True( CircuitOwners.State().Keys.Count > 0, "the root is keyed" );
			check.True( CircuitClock.State().Override is not null, "the clock is driven" );

			rig.Clean();
			cleaned = true;

			check.True( !root.IsValid() || root.IsDestroyed, "the index's undo root is removed by Clean" );
			check.Equal( 0, AlignServerHost.Undo().Count, "no undo marker stays listed after Clean" );
			check.Equal( 0, AlignServerHost.Undo().Owners, "no player keeps markers after Clean" );
			check.Equal( 0, AlignServerHost.Undo().QueueLength, "the server-wide queue is empty after Clean" );
			check.Equal( 0, UndoRoots( scene ), "no hidden undo root is left at the top of the scene after Clean" );
			SeamsEmpty( check );
		}
		finally
		{
			if ( !cleaned ) rig.Clean();
		}

		return check.Result();
	}

	// After Clean, every addon's Owners seam is empty and no clock is still driven: the state the
	// other tests must find (BuildkitRig.Clean is always called from a finally block).
	static void SeamsEmpty( BuildkitCheck check )
	{
		check.Equal( 0, CircuitOwners.State().Simulated.Count, "no simulated owner stays in Circuit's seam" );
		check.Equal( 0, CircuitOwners.State().Keys.Count, "no keyed root stays in Circuit's seam" );
		check.Equal( 0, BlueprintOwners.State().Simulated.Count, "no simulated owner stays in Blueprint's seam" );
		check.Equal( 0, StackOwners.State().Simulated.Count, "no simulated owner stays in Stack's seam" );
		check.Equal( 0, AlignOwners.State().Simulated.Count, "no simulated owner stays in Align's seam" );
		check.Equal( 0, CircuitRemoval.Queue().PendingCount, "nothing pends in Circuit's removal queue" );
		check.Equal( 0, BlueprintRemoval.Queue().PendingCount, "nothing pends in Blueprint's removal queue" );
		check.Equal( 0, StackRemoval.Queue().PendingCount, "nothing pends in Stack's removal queue" );
		check.True( CircuitClock.State().Override is null, "Circuit's clock is not driven" );
		check.True( BlueprintClock.State().Override is null, "Blueprint's clock is not driven" );
		check.True( StackClock.State().Override is null, "Stack's clock is not driven" );
		check.True( AlignClock.State().Override is null, "Align's clock is not driven" );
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
