/// <summary>
/// Sensor: reads the object wired into it: where it is, how fast it moves, its health and its owner.
/// A hidden player's place and speed stay zero unless the server allows hidden players.
/// </summary>
[Title( "#circuit.component.object_info" ), Icon( "info" )]
public sealed class CircuitObjectInfo : CircuitComponent
{
	double readAt = double.NegativeInfinity;
	double placedAt;
	GameObject subject;
	Vector3 last;
	bool placed;

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Object", CircuitType.Entity );
		ports.Output( "Found", CircuitType.Bool );
		ports.Output( "Position", CircuitType.Vector );
		ports.Output( "Speed", CircuitType.Number );
		ports.Output( "Health", CircuitType.Number );
		ports.Output( "Owner", CircuitType.Entity );
	}

	protected override void Evaluate()
	{
		if ( Networking.IsHost && Input( "Object" ).Entity != subject ) Read();
	}

	protected override void Think( float delta )
	{
		var now = Time.NowDouble;
		if ( !RateDue( readAt, now, 10 ) ) return;
		Read();
	}

	/// <summary>Reads the object now. Host only.</summary>
	public void Read()
	{
		var now = Time.NowDouble;
		readAt = now;
		var target = Input( "Object" ).Entity;
		if ( !target.IsValid() || target.IsDestroyed ) target = null;
		if ( target != subject )
		{
			subject = target;
			placed = false;
			Set( "Position", Vector3.Zero );
			Set( "Speed", 0.0 );
		}

		var player = CircuitSensorRead.PlayerOf( target );
		var owner = player.IsValid() ? player.GameObject : OwnerOf( target );
		Set( "Owner", CircuitValue.Of( owner ) );
		Set( "Health", (double)CircuitSensorRead.Health( target ) );
		Set( "Found", target is not null );
		if ( target is null ) return;

		if ( player.IsValid() )
		{
			var seen = CircuitSensorRead.Sees( this, player.GameObject );
			if ( seen is null ) return;
			if ( !seen.Value )
			{
				placed = false;
				Set( "Position", Vector3.Zero );
				Set( "Speed", 0.0 );
				return;
			}
		}

		var position = target.WorldPosition;
		if ( placed && now > placedAt ) Set( "Speed", Math.Round( position.Distance( last ) / (now - placedAt), 1 ) );
		last = position;
		placedAt = now;
		placed = true;
		Set( "Position", position );
	}

	static GameObject OwnerOf( GameObject target )
	{
		var owner = target.IsValid() ? target.Components.Get<Ownable>( FindMode.EverythingInSelfAndAncestors )?.Owner : null;
		return owner is null ? null : Player.FindForConnection( owner )?.GameObject;
	}
}
