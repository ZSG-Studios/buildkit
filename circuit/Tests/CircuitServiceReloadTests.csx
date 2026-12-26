/// <summary>
/// The callbacks other addons ask are replaced by ones that let everybody through, as stale ones left by a script
/// reload might, and must be Circuit's own again after the runner's next publish.
/// </summary>
public static class CircuitServiceReloadTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var gate = (CircuitPlayerFilterGate)rig.Spawn( "gate.player_filter" );
			gate.Who = CircuitFilterRule.ListedPlayers;
			var player = Player.FindLocalPlayer();
			check.True( player.IsValid(), "a local player to ask about" );
			if ( !player.IsValid() ) return check.Result();
			var plain = rig.Object( "plain", new Vector3( 500, 0, 0 ) );

			System.Func<GameObject, GameObject, bool> anyone = ( filter, candidate ) => true;
			System.Func<GameObject, Connection, bool, int> turned = ( hit, caller, locked ) => 1;
			System.Func<GameObject, GameObject, bool, bool> open = ( root, actor, electronic ) => true;
			var services = Game.Scripting.Globals;
			services.Set( "buildkit.circuit.v1.filter", anyone );
			services.Set( "buildkit.circuit.v1.keys", turned );
			services.Set( "buildkit.circuit.v1.door.allowed", open );
			services.Set( "buildkit.circuit.v1.door.unlock", open );

			CircuitTickRunner.Ensure( gate.Scene ).PublishIfDue( Time.NowDouble + 2 );

			var passes = services.Get<System.Func<GameObject, GameObject, bool>>( "buildkit.circuit.v1.filter", null );
			var keys = services.Get<System.Func<GameObject, Connection, bool, int>>( "buildkit.circuit.v1.keys", null );
			var allowed = services.Get<System.Func<GameObject, GameObject, bool, bool>>( "buildkit.circuit.v1.door.allowed", null );
			var unlock = services.Get<System.Func<GameObject, GameObject, bool, bool>>( "buildkit.circuit.v1.door.unlock", null );

			check.True( !passes( gate.GameObject, player.GameObject ), "an empty list lets nobody through" );
			gate.Who = CircuitFilterRule.EveryoneExceptListed;
			check.True( passes( gate.GameObject, player.GameObject ), "and the filter still answers" );
			check.Equal( 0, keys( plain, Connection.Local, true ), "a plain object is no fitted lock" );
			check.True( !allowed( plain, player.GameObject, false ), "nor a door anyone is let through" );
			check.True( !unlock( plain, player.GameObject, false ), "or opens" );
		}
		finally
		{
			rig.Dispose();
		}
		return check.Result();
	}
}
