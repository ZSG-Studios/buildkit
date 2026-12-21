public static class CircuitWireOverlapTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var player = Player.FindLocalPlayer();
			var eye = player.EyeTransform;
			var ray = eye.ForwardRay;
			var tool = rig.Object( "wire_overlap" ).AddComponent<CircuitWireTool>( false );
			var front = rig.Spawn( "gate.add", ray.Project( 32 ) );
			var rear = rig.Spawn( "gate.negate", ray.Project( 48 ) );
			front.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 3, 3, 3 );
			rear.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 3, 3, 3 );
			tool.AimVisibleBody( player, ray );
			check.True( tool.Aimed == front, "nearest first" );
			tool.AimStack( player, ray, true );
			check.True( tool.Aimed == rear && !tool.Connecting, "middle selects without connecting" );
			tool.AimVisibleBody( player, ray );
			check.True( tool.Aimed == rear, "rear retained" );
			tool.AimStack( player, ray, true );
			check.True( tool.Aimed == front, "middle wraps" );
			var cards = new List<CircuitPortMarker>();
			CircuitPortPick.BuildCards( front, cards );
			var layout = new CircuitPortCardLayout();
			layout.Place( cards, CircuitWireDrawer.Center( front.GameObject ), 25f, eye.Position, Game.ActiveScene.Camera.WorldRotation.Up );
			var port = cards.First( x => x.Port.Id == "Out" );
			var aim = new Ray( eye.Position, (port.Position - eye.Position).Normal );
			var behind = rig.Spawn( "gate.negate", aim.Project( 48 ) );
			behind.GameObject.AddComponent<BoxCollider>().Scale = new Vector3( 3, 3, 3 );
			var trace = Game.ActiveScene.Trace.Ray( eye.Position, aim.Project( 64 ) ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
			check.True( trace.GameObject == behind.GameObject, "card ray intersects the second device" );
			tool.AimVisibleBody( player, aim );
			check.True( tool.Aimed == front && tool.AimedPort == port.Port, "visible card beats rear device" );
			tool.SelectPort( tool.Aimed, tool.AimedPort );
			check.True( tool.PendingPart == front, "wire starts on the card owner" );
			tool.AimStack( player, aim, true );
			check.True( tool.Aimed == behind && tool.PendingPart == front, "middle changes focus only" );
			var blocker = rig.Object( "overlap_wall", aim.Project( 16 ) );
			blocker.AddComponent<BoxCollider>().Scale = new Vector3( 5, 5, 5 );
			tool.AimStack( player, aim, true );
			check.True( tool.Aimed is null, "middle cannot pass through walls" );
			tool.CancelWire();
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
