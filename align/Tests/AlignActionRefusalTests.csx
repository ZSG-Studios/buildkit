/// <summary>
/// The host refuses actions on things Align mustn't move, moves that go too far, and broken requests.
/// </summary>
public static class AlignActionRefusalTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var policy = AlignServerHost.Policy();
		var maxMove = policy.MaxMoveDistance;
		try
		{
			var act = AlignHost.Hooks().Act;
			var set = new AlignConstructSet();
			var nudge = new AlignActionRequest { Mode = AlignActionMode.NudgeMove, Constructs = set, NudgeStep = 1f };

			check.Equal( "align.refuse.no_target", act( Connection.Local, nudge ).Reason, "no target" );

			var world = scene.World();
			nudge.Target = world;
			check.Equal( "align.refuse.world", act( Connection.Local, nudge ).Reason, "the map can't be moved" );

			var player = scene.Box( Vector3.Zero );
			player.Tags.Add( "player" );
			nudge.Target = player;
			check.Equal( "align.refuse.player", act( Connection.Local, nudge ).Reason, "players can't be moved" );

			var box = scene.Box( new Vector3( 0, 0, 100 ) );
			nudge.Target = box;
			check.Equal( "align.refuse.unavailable", act( null, nudge ).Reason, "no caller" );
			nudge.Constructs = null;
			check.Equal( "align.refuse.unavailable", act( Connection.Local, nudge ).Reason, "no set" );
			nudge.Constructs = set;

			policy.MaxMoveDistance = 10f;
			nudge.NudgeStep = 50f;
			check.Equal( "align.refuse.too_far", act( Connection.Local, nudge ).Reason, "a move over the policy's distance" );
			check.Near( new Vector3( 0, 0, 100 ), box.WorldPosition, 0.0001f, "a refused action doesn't move anything" );

			nudge.NudgeStep = 5f;
			check.Equal( null, act( Connection.Local, nudge ).Reason, "a move within it" );

			var markers = Game.ActiveScene.GetAll<AlignUndoMarker>().Count();
			nudge.NudgeStep = 50f;
			act( Connection.Local, nudge );
			check.Equal( markers, Game.ActiveScene.GetAll<AlignUndoMarker>().Count(), "a refused action makes no undo marker" );

			// A child collider moves its whole networked object (here, itself when not networked).
			check.Equal( box, AlignMover.MovableRoot( box ), "an unnetworked object moves itself" );
			check.Equal( null, AlignMover.MovableRoot( null ), "nothing for nothing" );
		}
		finally
		{
			policy.MaxMoveDistance = maxMove;
			scene.Clean();
		}

		return check.Result();
	}
}
