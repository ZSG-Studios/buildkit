/// <summary>
/// Time: turns on Out1, Out2 and so on, one at a time. Next goes one step on each time it turns on; while Run is on
/// it also goes on by itself every Seconds. It starts with everything off, and Reset puts it back there. After
/// the last step it begins again with Loop on; otherwise everything goes off and Done stays on until Reset.
/// </summary>
[Title( "#circuit.gate.sequencer" ), Icon( "view_week" )]
public sealed class CircuitSequencerGate : CircuitComponent
{
	/// <summary>The most steps.</summary>
	public const int MaxSteps = 8;

	/// <summary>The shortest time a step may take, one fixed tick at 50 ticks a second.</summary>
	public const float MinSeconds = 0.02f;

	static readonly string[] outs = { "Out1", "Out2", "Out3", "Out4", "Out5", "Out6", "Out7", "Out8" };

	int steps = 4;
	float seconds = 1;
	bool wasNext;
	int step;
	bool done;
	double waited;

	/// <summary>
	/// How many outputs take part (1…8).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.steps" ), Range( 1, 8 )]
	public int Steps
	{
		get => steps;
		set { if ( !MayEditSettings( Rpc.Caller ) ) return; steps = Math.Clamp( value, 1, MaxSteps ); Refresh(); }
	}

	/// <summary>
	/// How long each step takes while Run is on (0.02…3600).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.seconds" ), Range( 0.02f, 3600 )]
	public float Seconds
	{
		get => seconds;
		set { if ( MayEditSettings( Rpc.Caller ) ) seconds = Clean( value, MinSeconds, 3600, 1 ); }
	}

	bool ownLoop = true;
	/// <summary>
	/// Begin again after the last step.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.loop" )]
	public bool Loop { get => ownLoop; set { if ( MayEditSettings( Rpc.Caller ) ) ownLoop = value; } }

	/// <summary>
	/// Goes one step on when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Next { get => Bool( "Next" ); set => Receive( "Next", value ); }

	/// <summary>
	/// Goes on by itself while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Run { get => Bool( "Run" ); set => Receive( "Run", value ); }

	/// <summary>
	/// Turns everything off while on and starts over, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Reset { get => Bool( "Reset" ); set => Receive( "Reset", value ); }

	/// <summary>
	/// The step it is on, 0 when everything is off, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Step { get; set; } = new();

	/// <summary>Step 1, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out1 { get; set; } = new();

	/// <summary>Step 2, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out2 { get; set; } = new();

	/// <summary>Step 3, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out3 { get; set; } = new();

	/// <summary>Step 4, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out4 { get; set; } = new();

	/// <summary>Step 5, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out5 { get; set; } = new();

	/// <summary>Step 6, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out6 { get; set; } = new();

	/// <summary>Step 7, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out7 { get; set; } = new();

	/// <summary>Step 8, as a stock Sandbox signal output.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out8 { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Next", CircuitType.Bool );
		ports.Input( "Run", CircuitType.Bool );
		ports.Input( "Reset", CircuitType.Bool );
		ports.Setting( "Seconds", CircuitType.Number );
		ports.Setting( "Steps", CircuitType.Number );
		ports.Setting( "Loop", CircuitType.Bool );
		foreach ( var id in outs ) ports.Output( id, CircuitType.Bool, native: true );
		ports.Output( "Step", CircuitType.Number, native: true );
		ports.Output( "Done", CircuitType.Bool );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "Step": return Step;
			case "Out1": return Out1;
			case "Out2": return Out2;
			case "Out3": return Out3;
			case "Out4": return Out4;
			case "Out5": return Out5;
			case "Out6": return Out6;
			case "Out7": return Out7;
			case "Out8": return Out8;
			default: return null;
		}
	}

	int Last => (int)Math.Clamp( Math.Round( SettingNumber( "Steps", (double)Steps ), MidpointRounding.AwayFromZero ), 1, MaxSteps );

	protected override void Evaluate()
	{
		var next = Bool( "Next" );
		var rising = next && !wasNext;
		wasNext = next;

		if ( Bool( "Reset" ) )
		{
			step = 0;
			done = false;
			waited = 0;
		}
		// Running from the start shows the first step at once, not one interval later.
		else if ( rising || step == 0 && Bool( "Run" ) ) Advance();
		else if ( step > Last ) step = Last;
		Show();
	}

	protected override void Think( float delta )
	{
		if ( step == 0 || !Bool( "Run" ) || Bool( "Reset" ) || !float.IsFinite( delta ) || delta <= 0 ) return;

		var each = Math.Clamp( SettingNumber( "Seconds", (double)Seconds ), MinSeconds, 3600 );
		waited += delta;
		if ( waited < each - 0.0001 ) return;

		// What is left over counts for the next step, so many steps keep good time.
		var over = Math.Max( 0, waited - each ) % each;
		Advance();
		waited = over;
		Show();
	}

	void Advance()
	{
		if ( done ) return;
		waited = 0;
		if ( step < Last ) step++;
		else if ( SettingBool( "Loop", Loop ) ) step = 1;
		else
		{
			step = 0;
			done = true;
		}
	}

	// The old step goes off before the new one comes on.
	void Show()
	{
		for ( var i = 0; i < outs.Length; i++ )
			if ( i + 1 != step ) Set( outs[i], false );
		if ( step > 0 ) Set( outs[step - 1], true );
		Set( "Step", (double)step );
		Set( "Done", done );
	}
}
