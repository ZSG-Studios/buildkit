/// <summary>
/// Physics: sets its own mass in kilograms to the Mass input, or to its Mass setting while the
/// input is 0, within the policy's MinMass…MaxMass. Welded on, it makes the contraption heavier.
/// Mass is also a Sandbox signal input.
/// </summary>
[Title( "#circuit.component.weight" ), Icon( "fitness_center" )]
public sealed class CircuitWeight : CircuitComponent
{
	float mass = 50;

	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();


	/// <summary>
	/// Its mass while the Mass input is 0, in kilograms.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.mass" ), Range( 0.1f, 50000 )]
	public float BaseMass
	{
		get => mass;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			mass = Clean( value, 0.1f, 50000, 50 );
			Refresh();
		}
	}

	/// <summary>
	/// The mass to have, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Mass { get => (float)Number( "Mass" ); set => Receive( "Mass", value ); }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Setting( "Mass", CircuitType.Number );
		ports.Input( "On", CircuitType.Bool );
		ports.Output( "Mass", CircuitType.Number );
		ports.Output( "Active", CircuitType.Bool );
	}

	/// <summary>
	/// The mass it should have now, within the policy's limits. Switched off it weighs the least allowed.
	/// </summary>
	public float Wanted()
	{
		var limits = CircuitHost.Limits();
		if ( IsWired( "On" ) && !power.Read( Bool( "On" ), ToggleOn ) ) return limits.MinMass;
		var wanted = Number( "Mass" ) > 0 ? (float)Number( "Mass" ) : BaseMass;
		return Math.Clamp( float.IsFinite( wanted ) ? wanted : BaseMass, limits.MinMass, limits.MaxMass );
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		var wanted = Wanted();
		var body = GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelf );
		if ( body is not null ) body.MassOverride = wanted;
		Set( "Mass", (double)wanted );
		Set( "Active", !IsWired( "On" ) || power.Read( Bool( "On" ), ToggleOn ) );
	}
}
