/// <summary>
/// Time: Out follows In at Speed per second: a number, a position, or an angle by the shortest way round. An object
/// or player is followed as a position. On and off run between 1 and 0. A new kind of value starts where it is, and
/// for an object that is gone or out of sight Out ends at its last known place. Arrived is on once Out has caught up.
/// </summary>
[Title( "#circuit.gate.smooth" ), Icon( "moving" )]
public sealed class CircuitSmoothGate : CircuitComponent
{
	/// <summary>The fastest Speed.</summary>
	public const float Most = 100000;

	float speed = 1;
	CircuitType kind = CircuitType.Number;
	double number;
	double numberGoal;
	Vector3 place;
	Vector3 placeGoal;
	Angles angle;
	Angles angleGoal;
	GameObject followed;
	double waited;
	bool arrived = true;

	/// <summary>
	/// How far Out may move in a second: units, or degrees for an angle. 0 holds it still.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.speed" )]
	public float Speed
	{
		get => speed;
		set { if ( MayEditSettings( Rpc.Caller ) ) speed = Clean( value, 0, Most, 1 ); }
	}

	/// <summary>
	/// The number to follow, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float In { get => (float)Number( "In" ); set => Receive( "In", value ); }

	/// <summary>
	/// The smoothed value as a number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Any( "In", true );
		ports.Setting( "Speed", CircuitType.Number );
		ports.Any( "Out", false, native: true );
		ports.Output( "Arrived", CircuitType.Bool );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		followed = null;
		var value = Input( "In" ).First();
		if ( value is not null )
		{
			switch ( value.Type )
			{
				case CircuitType.Number:
				case CircuitType.Bool:
				case CircuitType.String: AimAt( value.To( CircuitType.Number ).Number ); break;
				case CircuitType.Vector: AimAt( value.Vector ); break;
				case CircuitType.Angle: AimAt( value.Angle ); break;
				// Where it is may cost a physics query, which only Think may spend.
				case CircuitType.Entity:
					followed = value.Entity;
					waited = CircuitPlace.Interval;
					break;
			}
		}
		Set( "Arrived", arrived );
	}

	void AimAt( double goal )
	{
		if ( kind != CircuitType.Number )
		{
			kind = CircuitType.Number;
			number = goal;
			Set( "Out", number );
		}
		numberGoal = goal;
		arrived = number == goal;
	}

	void AimAt( Vector3 goal )
	{
		if ( kind != CircuitType.Vector )
		{
			kind = CircuitType.Vector;
			place = goal;
			Set( "Out", CircuitValue.Of( place ) );
		}
		placeGoal = goal;
		arrived = place == goal;
	}

	void AimAt( Angles goal )
	{
		if ( kind != CircuitType.Angle )
		{
			kind = CircuitType.Angle;
			angle = goal;
			Set( "Out", CircuitValue.Of( angle ) );
		}
		angleGoal = goal;
		arrived = angle == goal;
	}

	protected override void Think( float delta )
	{
		if ( !float.IsFinite( delta ) || delta <= 0 ) return;

		if ( followed is not null )
		{
			waited += delta;
			if ( waited + 0.0001 >= CircuitPlace.Interval )
			{
				waited = 0;
				if ( CircuitPlace.Known( this, "In", followed ) == true ) AimAt( followed.WorldPosition );
			}
		}

		if ( !arrived ) Move( Math.Clamp( SettingNumber( "Speed", (double)Speed ), 0, Most ) * delta );
		Set( "Arrived", arrived );
	}

	void Move( double step )
	{
		if ( step <= 0 ) return;

		if ( kind == CircuitType.Number )
		{
			var left = numberGoal - number;
			arrived = Math.Abs( left ) <= step;
			number = arrived ? numberGoal : number + (left > 0 ? step : -step);
			Set( "Out", number );
		}
		else if ( kind == CircuitType.Vector )
		{
			var left = placeGoal - place;
			arrived = left.Length <= step;
			place = arrived ? placeGoal : place + left.Normal * (float)step;
			Set( "Out", CircuitValue.Of( place ) );
		}
		else
		{
			var turn = (float)step;
			var pitch = Turn( angle.pitch, angleGoal.pitch, turn );
			var yaw = Turn( angle.yaw, angleGoal.yaw, turn );
			var roll = Turn( angle.roll, angleGoal.roll, turn );
			angle = new Angles( pitch, yaw, roll );
			arrived = pitch == angleGoal.pitch && yaw == angleGoal.yaw && roll == angleGoal.roll;
			Set( "Out", CircuitValue.Of( angle ) );
		}
	}

	// One axis on its way to the goal, by the shorter side, ending on the goal exactly.
	static float Turn( float from, float to, float step )
	{
		var left = (to - from) % 360;
		if ( left > 180 ) left -= 360;
		else if ( left < -180 ) left += 360;
		if ( MathF.Abs( left ) <= step ) return to;

		var next = from + (left > 0 ? step : -step);
		return next > 180 ? next - 360 : next < -180 ? next + 360 : next;
	}
}
