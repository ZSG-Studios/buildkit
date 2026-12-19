/// <summary>
/// Undo markers stay bounded and cheap with many players: each player keeps at most MaxUndoMarkers,
/// the server at most MaxUndoMarkersTotal (oldest first, whoever made it, so players building in turn
/// share it evenly), every marker hangs under one hidden root with one undo listener, an undo is
/// answered by lookup, and pruning departed players touches only their markers. Also times a move
/// with 2048 markers listed against one scan of the scene (what every move used to do).
/// </summary>
public static class AlignUndoScaleTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var policy = AlignServerHost.Policy();
		var index = AlignServerHost.Undo();
		var perPlayer = policy.MaxUndoMarkers;
		var total = policy.MaxUndoMarkersTotal;
		try
		{
			index.Clear();
			var box = scene.Box( new Vector3( 0, 0, 900 ) );
			var here = box.WorldTransform;

			// Per player: the oldest of that player's go, nobody else's.
			policy.MaxUndoMarkers = 8;
			policy.MaxUndoMarkersTotal = 0;
			var a = Guid.NewGuid();
			var b = Guid.NewGuid();
			var made = new List<AlignUndoMarker>();
			for ( int i = 0; i < 20; i++ ) made.Add( AlignMover.Move( a, box, here ) );
			for ( int i = 0; i < 3; i++ ) AlignMover.Move( b, box, here );
			check.Equal( 8, index.CountOf( a ), "a player keeps MaxUndoMarkers" );
			check.Equal( 3, index.CountOf( b ), "another player's markers are untouched" );
			check.Equal( 11, index.Count, "the server lists both" );
			check.True( !made[11].IsValid() || made[11].GameObject.IsDestroyed, "the player's oldest went" );
			check.True( made[12].IsValid() && !made[12].GameObject.IsDestroyed, "the newest eight stay" );
			policy.MaxUndoMarkers = 0;
			AlignMover.Move( b, box, here );
			check.Equal( 1, index.CountOf( b ), "a limit of 0 still keeps the newest marker, so the action can be undone" );

			// Server-wide: 64 players taking turns, 640 moves, a total of 200.
			index.Clear();
			policy.MaxUndoMarkers = 128;
			policy.MaxUndoMarkersTotal = 200;
			var owners = new List<Guid>();
			for ( int i = 0; i < 64; i++ ) owners.Add( Guid.NewGuid() );
			made.Clear();
			for ( int round = 0; round < 10; round++ )
			{
				foreach ( var owner in owners ) made.Add( AlignMover.Move( owner, box, here ) );
			}

			check.Equal( 200, index.Count, "the server keeps MaxUndoMarkersTotal" );
			check.Equal( 200, Game.ActiveScene.GetAll<AlignUndoMarker>().Count( x => x.IsValid() && !x.GameObject.IsDestroyed ), "and no more live in the scene" );
			check.True( !made[439].IsValid() || made[439].GameObject.IsDestroyed, "the server's oldest went first" );
			check.True( index.Oldest() == made[440], "the oldest left is the 200th newest" );
			check.True( index.QueueLength <= index.Count * 2 + AlignUndoIndex.CompactSlack, "the server queue holds few dead entries" );
			check.True( owners.All( x => index.CountOf( x ) == 3 || index.CountOf( x ) == 4 ), "players taking turns share the total evenly" );

			// One root, one listener, no marker at the scene's top level.
			var root = index.Root( Game.ActiveScene );
			check.True( made.Skip( 440 ).All( x => x.GameObject.Parent == root ), "every marker hangs under the root" );
			check.Equal( 0, Game.ActiveScene.Children.Count( x => x.GetComponent<AlignUndoMarker>() is not null ), "no marker is at the scene's top level" );
			check.True( index.Root( Game.ActiveScene ) == root, "the root is reused" );
			check.Equal( 1, Game.ActiveScene.GetAll<AlignUndoListener>().Count(), "one undo listener for every marker" );
			check.True( root.Flags.HasFlag( GameObjectFlags.NotSaved ) && root.Flags.HasFlag( GameObjectFlags.NotNetworked ), "the root isn't saved or networked" );

			// An undo of a 500-object entry is a lookup per object.
			var big = new List<GameObject>();
			for ( int i = 0; i < 500; i++ ) big.Add( box );
			check.Equal( 0, index.Undone( new UndoEvent { Objects = big } ), "an undo of other objects restores nothing" );
			big.Add( made[639].GameObject );
			check.Equal( 1, index.Undone( new UndoEvent { Objects = big } ), "only the removed marker restores" );
			check.True( made[639].Restored && !made[638].Restored, "and it is the right one" );
			check.Equal( 0, index.Undone( null ), "no event restores nothing" );

			// Pruning walks the players with markers: the 32 who left lose theirs, the rest keep them.
			var connected = new HashSet<Guid>( owners.Take( 32 ) );
			var leaving = owners.Skip( 32 ).Sum( x => index.CountOf( x ) );
			var staying = owners.Take( 32 ).Sum( x => index.CountOf( x ) );
			check.Equal( leaving, AlignMover.PruneDeparted( Game.ActiveScene, connected ), "every departed player's marker goes" );
			check.Equal( staying, index.Count, "the connected players' markers stay" );
			check.Equal( 32, index.Owners, "and only they are listed" );

			// A root already in the scene (left when scripts reloaded) is adopted, not doubled.
			index.Clear();
			var stray = new GameObject( true, "align undo" );
			stray.Tags.Add( "align_undo" );
			stray.AddComponent<AlignUndoListener>();
			check.True( index.Root( Game.ActiveScene ) == stray, "a root left in the scene is adopted" );

			// Markers removed out of order (undone) don't pile up as dead queue entries.
			index.Clear();
			policy.MaxUndoMarkersTotal = 0;
			var undoer = Guid.NewGuid();
			AlignMover.Move( undoer, box, here );
			for ( int i = 0; i < 500; i++ ) AlignMover.Move( undoer, box, here ).GameObject.DestroyImmediate();
			check.Equal( 1, index.CountOf( undoer ), "only the marker never undone is listed" );
			check.True( index.QueueLengthOf( undoer ) <= 2 + AlignUndoIndex.CompactSlack, $"the player's queue stays short ({index.QueueLengthOf( undoer )})" );
			check.True( index.QueueLength <= 2 + AlignUndoIndex.CompactSlack, $"and so does the server's ({index.QueueLength})" );

			// Timing: 2048 markers (64 players x 32), then 64 more moves, each trimming one.
			index.Clear();
			policy.MaxUndoMarkers = 32;
			policy.MaxUndoMarkersTotal = 4096;
			foreach ( var owner in owners )
			{
				for ( int i = 0; i < 32; i++ ) AlignMover.Move( owner, box, here );
			}

			check.Equal( 2048, index.Count, "2048 markers listed" );
			var moves = System.Diagnostics.Stopwatch.StartNew();
			foreach ( var owner in owners ) AlignMover.Move( owner, box, here );
			moves.Stop();
			var scan = System.Diagnostics.Stopwatch.StartNew();
			var counted = Game.ActiveScene.GetAll<AlignUndoMarker>().Count( x => x.IsValid() && x.OwnerId == owners[0] );
			scan.Stop();
			check.Equal( 2048, index.Count, "each move trimmed its player's oldest" );
			check.True( counted >= 32, "the scan saw the player's markers" );

			var perMove = moves.Elapsed.TotalMilliseconds / 64.0;
			check.True( perMove < 5.0, $"a move with 2048 markers listed takes under 5 ms (took {perMove:0.###} ms)" );
			Log.Info( $"align: move with 2048 markers listed {perMove:0.####} ms; one scene scan of the markers {scan.Elapsed.TotalMilliseconds:0.####} ms" );
		}
		finally
		{
			policy.MaxUndoMarkers = perPlayer;
			policy.MaxUndoMarkersTotal = total;
			scene.Clean();
		}

		return check.Result();
	}
}
