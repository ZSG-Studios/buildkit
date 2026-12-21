/// <summary>Run against the single Play listener without changing scene-wide settings.</summary>
public static class SafeguardPhysicsTests
{
	public static string Run()
	{
		var check = new SafeguardCheck();
		var scene = Game.ActiveScene;
		var guard = SafeguardHost.For( scene );
		if ( !guard.IsValid() ) return "Requires solo host";
		var safety = guard.Physics;
		var tags = SafeguardGhostSettings.Current();
		var prop = scene.CreateObject( true );
		var drop = scene.CreateObject( true );
		try
		{
			var body = prop.AddComponent<Rigidbody>();
			var child = scene.CreateObject( true );
			child.Parent = prop;
			child.AddComponent<BoxCollider>();
			check.True( safety.Track( prop ) && safety.Track( child ), "Track from either hierarchy level" );
			check.Equal( 1, prop.Components.GetAll<SafeguardPropSafety>().Count(), "One collision listener per root" );
			SafeguardPhysics.Freeze( prop );
			check.True( !body.MotionEnabled, "Guard freeze" );
			check.True( safety.Protect( prop ) && prop.Tags.Has( tags.Fixture ) &&
				child.Tags.Has( tags.Fixture ) && child.Tags.Has( "physgun_disabled" ), "Fixture protects collider" );
			check.True( !safety.Track( prop ) && !safety.RegisterPickup( prop, "drop", null, null ), "Fixture excluded" );
			drop.AddComponent<Rigidbody>();
			check.True( safety.RegisterPickup( drop, "drop", null, null ) && drop.Tags.Has( tags.Pickup ) &&
				!safety.Track( drop ) && !safety.Protect( drop ), "Pickup is separate" );
			check.True( SafeguardPhysics.GhostTag() == tags.Ghost && SafeguardPhysics.VehicleGhostTag() == tags.FixturePass,
				"Shared tags" );
		}
		finally
		{
			prop.Destroy();
			drop.Destroy();
		}
		return check.Result();
	}
}
