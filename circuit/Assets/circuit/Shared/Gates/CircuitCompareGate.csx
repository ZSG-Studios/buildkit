/// <summary>
/// A gate that compares two numbers: A, B → Out (on or off). Each gate overrides <see cref="Compare"/>.
/// A, B and Out are also Sandbox signal ports.
/// </summary>
[Hide]
public class CircuitCompareGate : CircuitComponent
{
	/// <summary>
	/// Input A, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float A
	{
		get => (float)Number( "A" );
		set
		{
			var first = typedA.Fed();
			Receive( "A", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// Input B, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float B
	{
		get => (float)Number( "B" );
		set
		{
			var first = typedB.Fed();
			Receive( "B", value );
			if ( first ) Refresh();
		}
	}

	/// <summary>
	/// The result, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Out { get; set; } = new();

	readonly CircuitTypedInput typedA = new();

	/// <summary>A while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.a" )]
	public string AValue { get => typedA.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedA.Type( this, "A", value ) ) Refresh(); } }

	readonly CircuitTypedInput typedB = new();

	/// <summary>B while nothing is wired into it.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.b" )]
	public string BValue { get => typedB.Text; set { if ( !MayEditSettings( Rpc.Caller ) ) return; if ( typedB.Type( this, "B", value ) ) Refresh(); } }

	protected override void DefinePorts( CircuitPorts ports )
	{
		if ( AnyKind )
		{
			ports.Any( "A", true );
			ports.Any( "B", true );
		}
		else
		{
			ports.Input( "A", CircuitType.Number );
			ports.Input( "B", CircuitType.Number );
		}
		ports.Output( "Out", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		if ( id == "Out" ) return Out;
		return null;
	}

	/// <summary>Whether A and B keep the kind wired into them.</summary>
	protected virtual bool AnyKind => false;

	protected override void Evaluate()
	{
		typedA.Apply( this, "A" );
		typedB.Apply( this, "B" );
		Set( "Out", AnyKind ? Matches( Input( "A" ), Input( "B" ) ) : Compare( Number( "A" ), Number( "B" ) ) );
	}

	/// <summary>The answer for an any-kind gate.</summary>
	protected virtual bool Matches( CircuitValue a, CircuitValue b ) => false;

	/// <summary>
	/// The same kind compares as that kind. A number and on/off compare as numbers, and so does text
	/// that reads as one. Anything else differs.
	/// </summary>
	public static bool Alike( CircuitValue a, CircuitValue b )
	{
		if ( a is null || b is null ) return false;
		if ( a.Type == b.Type ) return a.Same( b );
		return Numeric( a, out var x ) && Numeric( b, out var y ) && x == y;
	}

	static bool Numeric( CircuitValue value, out double number )
	{
		number = value.Number;
		if ( value.Type == CircuitType.Number || value.Type == CircuitType.Bool ) return true;
		return value.Type == CircuitType.String && double.TryParse( value.Text,
			System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number );
	}

	/// <summary>
	/// Whether <paramref name="a"/> and <paramref name="b"/> pass the comparison.
	/// </summary>
	protected virtual bool Compare( double a, double b ) => false;
}
