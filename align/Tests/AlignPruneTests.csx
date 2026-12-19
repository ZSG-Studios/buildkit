/// <summary>
/// The host forgets players who left: their request times and their undo markers (their undo history
/// left with them). Connected players and markers with no owner are kept.
/// </summary>
public static class AlignPruneTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		try
		{
			var me = Connection.Local.Id;
			var gone = Guid.NewGuid();
			var connected = new HashSet<Guid> { me };

			// The rate window.
			var limit = new AlignRateLimit();
			limit.TryUse( me, 5f, 10 );
			limit.TryUse( gone, 5f, 10 );
			check.Equal( 2, limit.Players, "two players on record" );
			check.Equal( 1, limit.Prune( connected ), "the departed player is forgotten" );
			check.Equal( 1, limit.Count( me ), "the connected one is kept" );
			check.Equal( 1, limit.Players, "and is the only one left" );
			check.Equal( 0, limit.Count( gone ), "nothing left of the departed one" );

			// Through the host: Connection.All holds the local player.
			AlignServerHost.Rate().TryUse( gone, Time.Now, 10 );
			check.Equal( 1, AlignServerHost.PruneDeparted(), "the host forgets departed players" );
			check.Equal( 0, AlignServerHost.Rate().Count( gone ), "their times are gone" );

			// Undo markers.
			var box = scene.Box( new Vector3( 0, 0, 600 ) );
			var mine = AlignMover.Move( Connection.Local, box, box.WorldTransform );
			var theirs = AlignMover.Move( Connection.Local, box, box.WorldTransform );
			theirs.OwnerId = gone;
			var nobody = AlignMover.Move( null, box, box.WorldTransform );
			check.Equal( 1, AlignMover.PruneDeparted( Game.ActiveScene, connected ), "the departed player's marker is removed" );
			check.True( theirs.GameObject.IsDestroyed || !theirs.IsValid(), "it is the departed one" );
			check.True( mine.IsValid() && !mine.GameObject.IsDestroyed, "the connected player's marker stays" );
			check.True( nobody.IsValid() && !nobody.GameObject.IsDestroyed, "a marker with no owner stays" );
		}
		finally
		{
			scene.Clean();
		}

		return check.Result();
	}
}
