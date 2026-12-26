/// <summary>
/// What one screen of item 103's two-player stage shows, from synced values only, so the host and
/// a guest must print the same lines. Run by BuildkitConnectTwoPlayer.ps1; not a Test.ps1 suite.
/// </summary>
public static class BuildkitConnectScreens
{
	public static string Read()
	{
		var scene = Game.ActiveScene;
		var lines = new List<string>();
		foreach ( var part in scene.GetAllComponents<CircuitComponent>() )
		{
			var state = part switch
			{
				CircuitScreen screen => $"Screen shows '{screen.Shown}'",
				CircuitLamp lamp => $"Lamp lit={lamp.Lit}",
				CircuitFadingDoor door => $"FadingDoor open={door.IsOpen}",
				CircuitButton button => $"Button on={button.IsOn}",
				CircuitVectorThruster => $"VectorThruster lifted={part.WorldPosition.z > 0 && part.WorldPosition.z - Floor( scene ) > 100}",
				_ => null
			};
			if ( state is not null ) lines.Add( $"{part.WorldPosition.x:0},{part.WorldPosition.y:0} {state}" );
		}

		foreach ( var sign in scene.GetAllComponents<SignScreen>() )
			lines.Add( $"SignScreen {sign.WorldPosition.x:0},{sign.WorldPosition.y:0} shows '{sign.ShowingText()}'" );

		lines.Sort( StringComparer.Ordinal );
		return string.Join( "\n", lines );
	}

	/// <summary>Whether the camera standing there looks at the host's player, by the view this game was sent.</summary>
	public static string LooksAtHost( float x, float y )
	{
		var scene = Game.ActiveScene;
		var camera = scene.GetAllComponents<CircuitFeedCamera>().OrderBy( c => c.WorldPosition.WithZ( 0 ).Distance( new Vector3( x, y, 0 ) ) ).FirstOrDefault();
		var host = scene.GetAllComponents<Player>().FirstOrDefault( p => p.Network.Owner is not null && p.Network.Owner.IsHost );
		if ( !camera.IsValid() || !host.IsValid() || !camera.HasPose ) return "no camera, no host or no view";
		var off = Vector3.GetAngle( camera.FeedPose.Rotation.Forward, host.WorldPosition - camera.FeedPose.Position );
		var moved = camera.FeedPose.Position.Distance( camera.WorldPosition );
		return off < 5 && moved < 10 ? "" : $"it looks {off:0} degrees past the host, from {moved:0} units away";
	}

	/// <summary>Moves this game's own player to a place and turns it towards another. For the guest.</summary>
	public static string Walk( float x, float y, float z, float lookX, float lookY, float lookZ )
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() ) return "no local player";
		var from = player.WorldPosition;
		player.WorldPosition = new Vector3( x, y, z );
		var controller = player.GetComponent<PlayerController>();
		if ( controller.IsValid() ) controller.EyeAngles = Rotation.LookAt( (new Vector3( lookX, lookY, lookZ ) - player.WorldPosition - Vector3.Up * (player.EyeTransform.Position.z - from.z)).Normal ).Angles();
		return "";
	}

	// The lowest circuit part is one of the standing ones.
	static float Floor( Scene scene ) =>
		scene.GetAllComponents<CircuitScreen>().Select( x => x.WorldPosition.z ).DefaultIfEmpty( 0 ).Min();
}
