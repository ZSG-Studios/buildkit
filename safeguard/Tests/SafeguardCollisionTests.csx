/// <summary>The collision spam guard with its own count, a host's count and its off switch. Needs a solo host in Play.
/// Real engine delivery of the collisions is an in-game check.</summary>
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

			void Hit()
			{
				for ( var i = 0; i < 10; i++ )
				{
					spam.Collided( victim );
					hit.Collided( spammer );
				}
				spamBody.Velocity = new Vector3( 100, 0, 0 );
			}

			Hit();
			guards.SpamGuard( both, rules, 1 );
			check.True( !rules.CollisionSpam && spamBody.MotionEnabled && victimBody.MotionEnabled, "Off by default" );

			rules.CollisionSpam = true;
			Hit();
			guards.SpamGuard( both, rules, 1 );
			check.True( !spamBody.MotionEnabled, "Offender frozen" );
			check.True( victimBody.MotionEnabled, "What it hit is left alone" );
			check.Equal( 0, spam.Own + hit.Own, "Window cleared" );

			rules.CollisionSpam = false;
			for ( var i = 0; i < 10; i++ ) hit.RecordCollision();
			guards.SpamGuard( both, rules, 1 );
			check.True( !victimBody.MotionEnabled, "A host game's count still applies" );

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
