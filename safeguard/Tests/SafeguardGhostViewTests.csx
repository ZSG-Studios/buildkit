/// <summary>Validate the local player's predicted collision rules and temporary renderer tint.</summary>
public static class SafeguardGhostViewTests
{
	public static string Run()
	{
		var check = new SafeguardCheck();
		var scene = Game.ActiveScene;
		var view = scene.GetAllComponents<SafeguardGhostView>().SingleOrDefault();
		if ( !view.IsValid() ) return "Expected one active ghost view at startup";
		var tags = SafeguardGhostSettings.Current();
		var world = scene.PhysicsWorld;
		var ignore = Sandbox.Physics.CollisionRules.Result.Ignore;
		var trigger = Sandbox.Physics.CollisionRules.Result.Trigger;
		check.True( world.GetCollisionRule( tags.Player, tags.Ghost ) == ignore &&
			world.GetCollisionRule( tags.Controller, tags.Ghost ) == ignore, "Both player bodies can pass" );
		check.True( world.GetCollisionRule( tags.Player, tags.Pickup ) == trigger &&
			world.GetCollisionRule( tags.Controller, tags.Pickup ) == trigger &&
			world.GetCollisionRule( tags.Pickup, tags.Pickup ) == ignore, "Pickups trigger without pushing" );
		check.True( world.GetCollisionRule( tags.Fixture, tags.Ghost ) == ignore &&
			world.GetCollisionRule( tags.Fixture, tags.FixturePass ) == ignore, "Fixture compatibility" );
		var root = scene.CreateObject( true );
		try
		{
			var go = scene.CreateObject( true );
			go.Parent = root;
			var renderer = go.AddComponent<ModelRenderer>();
			renderer.Model = Model.Load( "models/dev/box.vmdl" );
			if ( renderer.SceneObject == null ) return "Fixture needs a live model";
			renderer.Tint = Color.White.WithAlpha( 0.8f );
			root.Tags.Add( tags.Ghost );
			go.Tags.Add( tags.Ghost );
			view.RefreshTint();
			view.RefreshTint();
			check.Near( 0.8f * tags.Opacity, renderer.SceneObject.ColorTint.a, 0.001f, "Nested tags never compound opacity" );
			check.Near( 0.8f, renderer.Tint.a, 0.001f, "Authored tint unchanged" );
			renderer.Tint = Color.White.WithAlpha( 0.6f );
			view.RefreshTint();
			check.Near( 0.27f, renderer.SceneObject.ColorTint.a, 0.001f, "Live tint changes" );
			root.Tags.Remove( tags.Ghost );
			go.Tags.Remove( tags.Ghost );
			view.RefreshTint();
			check.Near( 0.6f, renderer.SceneObject.ColorTint.a, 0.001f, "Latest tint restored" );
		}
		finally
		{
			root.Destroy();
			view.RefreshTint();
		}
		return check.Result();
	}
}
