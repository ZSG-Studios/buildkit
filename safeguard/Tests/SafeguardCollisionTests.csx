/// <summary>The collision spam guard with a host game's count. Needs a solo host in Play.</summary>
public static class SafeguardCollisionTests
{
	public static string Run()
	{
		var check = new SafeguardCheck();
		var scene = Game.ActiveScene;
		if ( !SafeguardHost.For( scene ).IsValid() ) return "Requires solo host";
		var guards = new SafeguardMotionGuards();
		var rules = new SafeguardPhysicsRules { CollisionSpamPerSecond = 5 };
		var spammer = scene.CreateObject( true );
		var victim = scene.CreateObject( true );
		try
		{
			var spamBody = spammer.AddComponent<Rigidbody>();
			var victimBody = victim.AddComponent<Rigidbody>();
			var spam = spammer.AddComponent<SafeguardPropSafety>();
			var hit = victim.AddComponent<SafeguardPropSafety>();
			var both = new List<SafeguardPropSafety> { hit, spam };

			spamBody.Velocity = new Vector3( 100, 0, 0 );
			for ( var i = 0; i < 10; i++ ) spam.RecordCollision();
			guards.SpamGuard( both, rules, 1 );
			check.True( !spamBody.MotionEnabled && victimBody.MotionEnabled, "Only the reported prop froze" );
			check.Equal( 0, spam.Collisions, "Window cleared" );
			Ownable.Set( spammer, Connection.Local );
			Ownable.Set( victim, Connection.Local );
			spamBody.MotionEnabled = victimBody.MotionEnabled = true;
			for ( var i = 0; i < 10; i++ )
			{
				spam.RecordCollision();
				hit.RecordCollision();
			}
			guards.SpamGuard( both, rules, 1 );
			check.True( !spamBody.MotionEnabled && !victimBody.MotionEnabled, "Both of one owner's props froze" );
			check.Equal( 1, guards.Told, "Their owner is told once" );
		}
		finally
		{
			spammer.Destroy();
			victim.Destroy();
		}
		return check.Result();
	}
}
