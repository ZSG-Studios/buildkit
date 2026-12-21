public static class CircuitMechanismMagnetTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var at = new Vector3( 3300, 3300, 4200 );
			var magnet = (CircuitMagnet)rig.Spawn( "physics.magnet", at );
			Ownable.Set( magnet.GameObject, Connection.Local );
			magnet.GameObject.AddComponent<Rigidbody>().MotionEnabled = false;
			var baseBody = Load( rig, at, 6 );
			var boom = Load( rig, at, 12 );
			magnet.GameObject.AddComponent<FixedJoint>().Body = baseBody.GameObject;
			baseBody.GameObject.AddComponent<FixedJoint>().Body = boom.GameObject;
			var reverse = Load( rig, at, 18 );
			reverse.GameObject.AddComponent<FixedJoint>().Body = boom.GameObject;
			var protectedBody = Load( rig, at, 24 );
			protectedBody.GameObject.Tags.Add( "player" );
			var far = Load( rig, at, 60 );
			var middle = Load( rig, at, 42 );
			var near = Load( rig, at, 30 );
			rig.Feed( magnet, "On", true );
			magnet.RunThink( 0.02f );
			check.True( magnet.Holds( near ) && magnet.Output( "Count" ).Number == 1, "nearest free body outside assembly" );
			near.GameObject.Tags.Add( "player" );
			magnet.RunThink( 0.02f );
			check.True( !magnet.Holds( near ) && !magnet.Holds( protectedBody ), "revoked body released before next query" );
			rig.Feed( magnet, "On", false );
			magnet.RunThink( 0.02f );
			near.GameObject.Tags.Remove( "player" );
			magnet.Multiple = true;
			magnet.Limit = 2;
			rig.Feed( magnet, "On", true );
			magnet.RunThink( 0.02f );
			check.True( magnet.Holds( near ) && magnet.Holds( middle ) && !magnet.Holds( far ) && magnet.Output( "Count" ).Number == 2, "nearest two under cap" );
			middle.GameObject.DestroyImmediate();
			magnet.RunThink( 0.02f );
			check.True( magnet.Output( "Count" ).Number == 1 && magnet.Holds( near ), "deleted load forgotten" );
			magnet.Enabled = false;
			check.True( !magnet.Powered && !magnet.Holds( near ), "disable releases all" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}

	static Rigidbody Load( CircuitTestRig rig, Vector3 at, float distance )
	{
		var go = rig.Object( "pickup", at + Vector3.Forward * distance );
		go.AddComponent<BoxCollider>().Scale = Vector3.One * 3;
		return go.AddComponent<Rigidbody>();
	}
}
