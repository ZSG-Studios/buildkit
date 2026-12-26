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

	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();


	/// <summary>
	/// How far the beam reaches while the Length input is 0, in units.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.length" ), Range( 1, 4096 )]
	public float Length
	{
		get => length;
		set { if ( MayEditSettings( Rpc.Caller ) ) length = Clean( value, 1, 4096, 100 ); }
	}

	/// <summary>
	/// How hard a Force of 1 pushes, in units per second squared. A button or switch sends 1, and
	/// gravity is 800.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.strength" ), Range( 1, 10000 )]
	public float Strength
	{
		get => strength;
		set { if ( MayEditSettings( Rpc.Caller ) ) strength = Clean( value, 1, 10000, 1000 ); }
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
		ports.Setting( "Length", CircuitType.Number );
		ports.Input( "On", CircuitType.Bool );
		ports.Input( "Reverse", CircuitType.Bool );
		ports.Setting( "Strength", CircuitType.Number );
		ports.Output( "Hit", CircuitType.Bool, native: true );
		ports.Output( "Active", CircuitType.Bool );
		ports.Input( "Filter", CircuitType.Entity );
	}

	/// <summary>
	/// The Force it works with now: the Force input, or 1 for a wired On with no Force wired. Off
	/// while a wired On is off; Reverse turns a push into a pull.
	/// </summary>
	public double Wanted()
	{
		var force = Number( "Force" );
		if ( IsWired( "On" ) )
		{
			if ( !power.Read( Bool( "On" ), ToggleOn ) ) return 0;
			if ( !IsWired( "Force" ) && force == 0 ) force = 1;
		}

		if ( !double.IsFinite( force ) ) return 0;
		return Bool( "Reverse" ) ? -force : force;
	}

	float Power() => Clean( SettingNumber( "Strength", Strength ), 0, 10000, 1000 );

	protected override void Evaluate() => Wanted();

	protected override SignalOutput NativeOutput( string id ) => id == "Hit" ? Hit : null;

	protected override void Think( float delta )
	{
		// Clear stale contact without spending a trace when switched off.
		if ( Wanted() == 0 || Reach <= 0 || MayQuery() ) Push();
	}

	/// <summary>
	/// Traces the beam and pushes what it touches, for this tick. Host only.
	/// </summary>
	public void Push()
	{
		if ( !Networking.IsHost ) return;
		var wanted = Wanted();
		Set( "Active", wanted != 0 && Reach > 0 );
		if ( wanted == 0 || Reach <= 0 )
		{
			Set( "Hit", false );
			LastTarget = null;
			LastForce = Vector3.Zero;
			return;
		}
		var trace = CircuitPhysics.Beam( this, Reach );
		var body = trace.Hit && trace.GameObject.IsValid() ? trace.GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors ) : null;
		if ( body is not null && (!CircuitMechanism.Allowed( this, body.GameObject )
			|| !FilterAllows( "Filter", CircuitPhysics.Whose( body.GameObject ) )) ) body = null;

		Set( "Hit", body is not null );
		LastTarget = body?.GameObject;
		LastForce = body is null ? Vector3.Zero : CircuitPhysics.Push( body, WorldRotation.Forward * (float)wanted * Power() );
	}
}
