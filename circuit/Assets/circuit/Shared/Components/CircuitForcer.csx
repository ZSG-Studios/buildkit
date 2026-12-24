/// <summary>
/// Physics: pushes whatever its beam (straight out of its face) touches, every tick (within the
/// physics query budget; with Force 0 it doesn't trace and Hit reads off), along the beam: the push is an
/// acceleration of Force times Strength, in units per second squared (negative pulls). The
/// Length input overrides its beam length while above 0. The push stays within the policy's
/// MaxAcceleration and the beam within MaxRange. It leaves alone what its owner has no access to
/// (another player's props, another player). Force and Hit are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.component.forcer" ), Icon( "keyboard_double_arrow_right" )]
public sealed class CircuitForcer : CircuitComponent
{
	float length = 100;
	float strength = 1000;

	/// <summary>
	/// How far the beam reaches while the Length input is 0, in units.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.length" ), Range( 1, 4096 )]
	public float Length
	{
		get => length;
		set => length = Clean( value, 1, 4096, 100 );
	}

	/// <summary>
	/// How hard a Force of 1 pushes, in units per second squared. A button or switch sends 1, and
	/// gravity is 800.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.strength" ), Range( 1, 10000 )]
	public float Strength
	{
		get => strength;
		set => strength = Clean( value, 1, 10000, 1000 );
	}

	/// <summary>
	/// The push, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Force { get => (float)Number( "Force" ); set => Receive( "Force", value ); }

	/// <summary>
	/// Whether the beam touches something with physics, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Hit { get; set; } = new();

	/// <summary>
	/// The force applied last tick (zero when nothing was pushed). Host only.
	/// </summary>
	public Vector3 LastForce { get; set; }

	/// <summary>
	/// What it pushed last tick, or null. Host only.
	/// </summary>
	public GameObject LastTarget { get; set; }

	public override bool Thinks => true;

	/// <summary>
	/// How far the beam reaches now, within MaxRange.
	/// </summary>
	public float Reach => CircuitPhysics.Range( Number( "Length" ) > 0 ? (float)Number( "Length" ) : Length );

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Force", CircuitType.Number );
		ports.Input( "Length", CircuitType.Number );
		ports.Output( "Hit", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Hit" ? Hit : null;

	protected override void Think( float delta )
	{
		// Clear stale contact without spending a trace when switched off.
		if ( Force == 0 || !float.IsFinite( Force ) || Reach <= 0 || MayQuery() ) Push();
	}

	/// <summary>
	/// Traces the beam and pushes what it touches, for this tick. Host only.
	/// </summary>
	public void Push()
	{
		if ( !Networking.IsHost ) return;
		if ( Force == 0 || !float.IsFinite( Force ) || Reach <= 0 )
		{
			Set( "Hit", false );
			LastTarget = null;
			LastForce = Vector3.Zero;
			return;
		}
		var trace = CircuitPhysics.Beam( this, Reach );
		var body = trace.Hit && trace.GameObject.IsValid() ? trace.GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors ) : null;
		if ( body is not null && !CircuitMechanism.Allowed( this, body.GameObject ) ) body = null;

		Set( "Hit", body is not null );
		LastTarget = body?.GameObject;
		LastForce = body is null ? Vector3.Zero : CircuitPhysics.Push( body, WorldRotation.Forward * (float)Number( "Force" ) * Strength );
	}
}
