/// <summary>Predicted player movement needs the same pairs on the host and clients.</summary>
public static class SafeguardCollisionRules
{
	public static void Ensure( Scene scene )
	{
		var tags = SafeguardGhostSettings.Current();
		if ( !tags.CollisionEnabled ) return;
		var world = scene.PhysicsWorld;
		if ( world == null || !world.IsValid || world.CollisionRules == null ) return;
		var ignore = Sandbox.Physics.CollisionRules.Result.Ignore;
		var trigger = Sandbox.Physics.CollisionRules.Result.Trigger;
		if ( world.GetCollisionRule( tags.Player, tags.Ghost ) == ignore &&
			world.GetCollisionRule( tags.Controller, tags.Ghost ) == ignore &&
			world.GetCollisionRule( tags.Player, tags.Pickup ) == trigger &&
			world.GetCollisionRule( tags.Controller, tags.Pickup ) == trigger &&
			world.GetCollisionRule( tags.Pickup, tags.Pickup ) == ignore &&
			world.GetCollisionRule( tags.Fixture, tags.Ghost ) == ignore &&
			world.GetCollisionRule( tags.Fixture, tags.FixturePass ) == ignore ) return;

		var rules = world.CollisionRules;
		var next = new Sandbox.Physics.CollisionRules
		{
			Defaults = new Dictionary<string, Sandbox.Physics.CollisionRules.Result>( rules.Defaults ?? new() ),
			Pairs = new Dictionary<Sandbox.Physics.CollisionRules.Pair, Sandbox.Physics.CollisionRules.Result>( rules.Pairs ?? new() )
		};
		next.Pairs[new Sandbox.Physics.CollisionRules.Pair( tags.Player, tags.Ghost )] = ignore;
		next.Pairs[new Sandbox.Physics.CollisionRules.Pair( tags.Controller, tags.Ghost )] = ignore;
		next.Pairs[new Sandbox.Physics.CollisionRules.Pair( tags.Player, tags.Pickup )] = trigger;
		next.Pairs[new Sandbox.Physics.CollisionRules.Pair( tags.Controller, tags.Pickup )] = trigger;
		next.Pairs[new Sandbox.Physics.CollisionRules.Pair( tags.Pickup, tags.Pickup )] = ignore;
		next.Pairs[new Sandbox.Physics.CollisionRules.Pair( tags.Fixture, tags.Ghost )] = ignore;
		next.Pairs[new Sandbox.Physics.CollisionRules.Pair( tags.Fixture, tags.FixturePass )] = ignore;
		world.CollisionRules = next;
	}
}
