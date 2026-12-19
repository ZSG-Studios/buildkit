/// <summary>
/// The host refuses picks it can't trust: no target, players, out of reach, points off the object,
/// broken numbers, a full list and a missing caller.
/// </summary>
public static class AlignPickRefusalTests
{
	public static string Run()
	{
		var check = new AlignCheck();
		var scene = new AlignTestScene();
		var policy = AlignServerHost.Policy();
		var maxConstructs = policy.MaxConstructs;
		try
		{
			var box = scene.Box( new Vector3( 0, 300, 0 ) );
			var bounds = box.GetBounds();
			var set = new AlignConstructSet();
			var pick = AlignHost.Hooks().Pick;

			check.Equal( "align.refuse.no_target", AlignTestScene.Pick( set, AlignPickMode.HitPosition, null, Vector3.Zero, Vector3.Up ), "no target" );
			check.Equal( "align.refuse.unavailable", pick( null, AlignTestScene.Click( set, AlignPickMode.HitPosition, box, bounds.Center, Vector3.Up ) ), "no caller" );
			check.Equal( "align.refuse.unavailable", pick( Connection.Local, AlignTestScene.Click( null, AlignPickMode.HitPosition, box, bounds.Center, Vector3.Up ) ), "no set" );

			var far = AlignTestScene.Click( set, AlignPickMode.HitPosition, box, bounds.Center, Vector3.Up );
			far.Eye = bounds.Center + Vector3.Forward * (policy.MaxReach + 10);
			check.Equal( "align.refuse.too_far", pick( Connection.Local, far ), "out of reach" );

			var outside = bounds.Center + Vector3.Up * (bounds.Size.z + policy.BoundsSlack + 50);
			check.Equal( "align.refuse.bad_point", AlignTestScene.Pick( set, AlignPickMode.HitPosition, box, outside, Vector3.Up ), "point far off the object" );

			var broken = AlignTestScene.Click( set, AlignPickMode.HitPosition, box, bounds.Center, Vector3.Up );
			broken.LocalHit = new Transform( new Vector3( float.NaN, 0, 0 ) );
			check.Equal( "align.refuse.bad_point", pick( Connection.Local, broken ), "NaN point" );

			var player = scene.Box( new Vector3( 0, -300, 0 ) );
			player.Tags.Add( "player" );
			check.Equal( "align.refuse.player", AlignTestScene.Pick( set, AlignPickMode.HitPosition, player, player.WorldPosition, Vector3.Up ), "players can't be picked" );
			check.Equal( 0, set.Count, "nothing was added by refused picks" );

			policy.MaxConstructs = 2;
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.HitPosition, box, bounds.Center, Vector3.Up ), "first fits" );
			check.Equal( null, AlignTestScene.Pick( set, AlignPickMode.HitPosition, box, bounds.Center, Vector3.Up ), "second fits" );
			check.Equal( "align.refuse.full", AlignTestScene.Pick( set, AlignPickMode.HitPosition, box, bounds.Center, Vector3.Up ), "third is over the limit" );
			check.Equal( "align.refuse.full", AlignTestScene.Pick( set, AlignPickMode.Midpoint, box, bounds.Center, Vector3.Up ), "multi-click picks are refused too" );
			check.Equal( 2, set.Count, "limit held" );

			// A MaxConstructs above what the owner's copy can show stops at the codec's MaxItems.
			policy.MaxConstructs = 100000;
			var full = new AlignConstructSet();
			for ( int i = 0; i < AlignConstructCodec.MaxItems; i++ )
				AlignTestScene.Add( full, AlignConstructKind.Point, bounds.Center, Vector3.Zero );
			check.Equal( "align.refuse.full", AlignTestScene.Pick( full, AlignPickMode.HitPosition, box, bounds.Center, Vector3.Up ), "no pick past the codec cap" );
			check.Equal( AlignConstructCodec.MaxItems, full.Count, "codec cap held" );
		}
		finally
		{
			policy.MaxConstructs = maxConstructs;
			scene.Clean();
		}

		return check.Result();
	}
}
