/// <summary>
/// Out = In moved from the range InMin…InMax onto OutMin…OutMax. Either range may run backwards.
/// Clamp keeps Out inside its range. In and Out are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.gate.remap" ), Icon( "linear_scale" )]
public sealed class CircuitRemapGate : CircuitComponent
{
	/// <summary>The farthest from 0 that either range may reach.</summary>
	public const float Most = 1000000;

	float inMin;
	float inMax = 100;
	float outMin;
	float outMax = 1;
	bool clamp = true;

	/// <summary>
	/// The In that gives OutMin.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.in_min" )]
	public float InMin
	{
		get => inMin;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; inMin = Clean( value, -Most, Most, 0 ); Refresh(); }
	}

	/// <summary>
	/// The In that gives OutMax.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.in_max" )]
	public float InMax
	{
		get => inMax;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; inMax = Clean( value, -Most, Most, 100 ); Refresh(); }
	}

	/// <summary>
	/// What comes out at InMin.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.out_min" )]
	public float OutMin
	{
		get => outMin;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; outMin = Clean( value, -Most, Most, 0 ); Refresh(); }
	}

	/// <summary>
	/// What comes out at InMax.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.out_max" )]
	public float OutMax
	{
		get => outMax;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; outMax = Clean( value, -Most, Most, 1 ); Refresh(); }
	}

	/// <summary>
	/// Keeps Out between OutMin and OutMax.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.clamp" )]
	public bool Clamp
	{
		get => clamp;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; clamp = value; Refresh(); }
	}

	/// <summary>
	/// The number to move, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float In { get => (float)Number( "In" ); set => Receive( "In", value ); }

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out { get; set; } = new();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "In", CircuitType.Number );
		ports.Setting( "InMin", CircuitType.Number );
		ports.Setting( "InMax", CircuitType.Number );
		ports.Setting( "OutMin", CircuitType.Number );
		ports.Setting( "OutMax", CircuitType.Number );
		ports.Setting( "Clamp", CircuitType.Bool );
		ports.Output( "Out", CircuitType.Number, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	protected override void Evaluate()
	{
		var from = SettingNumber( "InMin", (double)InMin );
		var to = SettingNumber( "InMax", (double)InMax );
		var low = SettingNumber( "OutMin", (double)OutMin );
		var high = SettingNumber( "OutMax", (double)OutMax );
		var value = Number( "In" );

		// A range without width is a step: OutMin below it, OutMax from there on.
		var part = from == to ? (value < from ? 0.0 : 1.0) : (value - from) / (to - from);
		if ( SettingBool( "Clamp", Clamp ) ) part = Math.Clamp( part, 0.0, 1.0 );
		// Both ends come out exactly, without a rounding error.
		Set( "Out", part == 1 ? high : low + (high - low) * part );
	}
}
