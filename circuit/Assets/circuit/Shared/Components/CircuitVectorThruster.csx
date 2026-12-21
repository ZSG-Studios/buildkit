/// <summary>
/// Physics: pushes the prop it's welded to (or itself) every tick by the Force vector times
/// Multiplier (1 until wired), as an acceleration in units per second squared. Force is in its own directions
/// (forward, left, up) by default, or the world's. The push stays within the policy's MaxAcceleration.
/// Multiplier is also a Sandbox signal input.
/// </summary>
[Title( "#circuit.component.vector_thruster" ), Icon( "rocket_launch" )]
public sealed class CircuitVectorThruster : CircuitComponent
{
	bool relative = true;
	bool scaled;

	/// <summary>
	/// Whether Force is in its own directions rather than the world's.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => relative;
		set => relative = value;
	}

	/// <summary>
	/// Scales Force, as a stock Sandbox signal input. Until it's wired or set it counts as 1.
	/// </summary>
	[SignalInput]
	public float Multiplier
	{
		get => (float)Number( "Multiplier" );
		set
		{
			scaled = true;
			Receive( "Multiplier", value );
		}
	}

	/// <summary>
	/// What Force is multiplied by now: the Multiplier input once it's wired or set, else 1.
	/// </summary>
	public double Scale => scaled || WireInto( "Multiplier" ) is not null ? Number( "Multiplier" ) : 1;

	/// <summary>
	/// The force applied last tick. Host only.
	/// </summary>
	public Vector3 LastForce { get; set; }

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Force", CircuitType.Vector );
		ports.Input( "Multiplier", CircuitType.Number );
	}

	/// <summary>
	/// The acceleration it asks for now, in world directions, before the cap.
	/// </summary>
	public Vector3 Wanted()
	{
		var force = Vector( "Force" ) * (float)Scale;
		return Relative ? WorldRotation * force : force;
	}

	protected override void Think( float delta ) => Push();

	/// <summary>
	/// Pushes for this tick. Host only.
	/// </summary>
	public void Push()
	{
		if ( !Networking.IsHost ) return;
		var body = CircuitPhysics.Body( this );
		LastForce = body.IsValid() && CircuitMechanism.Allowed( this, body.GameObject )
			? CircuitPhysics.Push( body, Wanted() ) : Vector3.Zero;
	}
}
