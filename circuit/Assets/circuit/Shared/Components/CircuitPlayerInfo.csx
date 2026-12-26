/// <summary>
/// Sensor: reads the player wired into it: name, SteamID as text, health, and where they are and look.
/// Position and Aim of a hidden player stay zero unless the server allows hidden players.
/// </summary>
[Title( "#circuit.component.player_info" ), Icon( "badge" )]
public sealed class CircuitPlayerInfo : CircuitComponent
{
	double readAt = double.NegativeInfinity;
	GameObject subject;

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Player", CircuitType.Entity );
		ports.Output( "Found", CircuitType.Bool );
		ports.Output( "Name", CircuitType.String );
		ports.Output( "SteamID", CircuitType.String );
		ports.Output( "Health", CircuitType.Number );
		ports.Output( "Position", CircuitType.Vector );
		ports.Output( "Aim", CircuitType.Angle );
	}

	protected override void Evaluate()
	{
		if ( Networking.IsHost ) Read();
	}

	protected override void Think( float delta )
	{
		var now = Time.NowDouble;
		if ( !RateDue( readAt, now, 10 ) ) return;
		Read();
	}

	/// <summary>Reads the player now. Host only.</summary>
	public void Read()
	{
		readAt = Time.NowDouble;
		var player = CircuitSensorRead.PlayerOf( Input( "Player" ).Entity );
		var owner = player.IsValid() ? player.Network.Owner : null;
		var body = owner is null ? null : player.GameObject;

		// Never carry one player's place over to the next.
		if ( body != subject )
		{
			subject = body;
			Set( "Position", Vector3.Zero );
			Set( "Aim", Angles.Zero );
		}

		Set( "Name", owner?.DisplayName ?? "" );
		Set( "SteamID", owner is null ? "" : owner.SteamId.ToString() );
		Set( "Health", owner is null ? 0.0 : (double)player.Health );
		Set( "Found", owner is not null );
		if ( owner is null ) return;

		var seen = CircuitSensorRead.Sees( this, body );
		if ( seen is null ) return;
		Set( "Position", seen.Value ? body.WorldPosition : Vector3.Zero );
		Set( "Aim", seen.Value ? player.EyeTransform.Rotation.Angles() : Angles.Zero );
	}
}
