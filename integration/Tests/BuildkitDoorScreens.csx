/// <summary>
/// One game's side of item 105's two-player door scene: what it shows and how its own player walks.
/// Run by BuildkitDoorTwoPlayer.ps1; not a Test.ps1 suite.
/// </summary>
public static class BuildkitDoorScreens
{
	/// <summary>Each door's state and tags, and where the things on it are, as this game has them.</summary>
	public static string Read()
	{
		var scene = Game.ActiveScene;
		var lines = new List<string>();
		foreach ( var door in scene.GetAllComponents<CircuitFadingDoor>() )
			lines.Add( $"door {door.WorldPosition.y:0} open={door.IsOpen} through={door.GameObject.Tags.Has( "noclip" )}" );
		foreach ( var part in scene.GetAllComponents<CircuitComponent>().Where( x => x is CircuitButton or CircuitKeypad ) )
			lines.Add( $"{(part is CircuitKeypad ? "keypad" : "button")} {part.WorldPosition.x:0.00},{part.WorldPosition.y:0.00},{part.WorldPosition.z:0.00} through={part.GameObject.Tags.Has( "noclip" )}" );
		foreach ( var sign in scene.GetAllComponents<SignScreen>() )
			lines.Add( $"sign {sign.WorldPosition.x:0.00},{sign.WorldPosition.y:0.00},{sign.WorldPosition.z:0.00}" );
		lines.Sort( StringComparer.Ordinal );
		return string.Join( "\n", lines );
	}

	/// <summary>Puts this game's player somewhere, looking at a point.</summary>
	public static string Stand( float x, float y, float z, float lookX, float lookY, float lookZ )
	{
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() ) return "no local player";
		player.WorldPosition = new Vector3( x, y, z );
		var controller = player.GetComponent<PlayerController>();
		if ( controller.IsValid() ) controller.EyeAngles = Rotation.LookAt( (new Vector3( lookX, lookY, lookZ ) - player.EyeTransform.Position).Normal ).Angles();
		return "";
	}

	/// <summary>Walks by the controller's own movement until <see cref="Halt"/>.</summary>
	public static string Stride( float dx, float dy )
	{
		var controller = Player.FindLocalPlayer()?.GetComponent<PlayerController>();
		if ( !controller.IsValid() ) return "no controller";
		controller.UseInputControls = false;
		controller.WishVelocity = new Vector3( dx, dy, 0 ) * 120f;
		return "";
	}

	/// <summary>Stops and says where the player got to, "x y".</summary>
	public static string Halt()
	{
		var player = Player.FindLocalPlayer();
		var controller = player?.GetComponent<PlayerController>();
		if ( !controller.IsValid() ) return "0 0";
		controller.WishVelocity = Vector3.Zero;
		controller.UseInputControls = true;
		return player.WorldPosition.x.ToString( "0", System.Globalization.CultureInfo.InvariantCulture ) + " " + player.WorldPosition.y.ToString( "0", System.Globalization.CultureInfo.InvariantCulture );
	}
}
