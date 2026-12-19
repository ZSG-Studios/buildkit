/// <summary>
/// Physics: sets the length of every Sandbox hydraulic, muscle or winch on the prop it's welded to
/// (and on its own object) to the Length input, in units, kept between each one's own minimum and
/// maximum. It only drives once Length has been wired, so placing it doesn't collapse anything.
/// Length is also a Sandbox signal input; Count is how many it drives.
/// </summary>
[Title( "#circuit.component.hydraulic" ), Icon( "unfold_more" )]
public sealed class CircuitHydraulicController : CircuitComponent
{
	bool driven;

	/// <summary>
	/// The length to hold, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public float Length
	{
		get => (float)Number( "Length" );
		set
		{
			driven = true;
			Receive( "Length", value );
		}
	}

	/// <summary>
	/// Whether it drives its hydraulics: once Length has a wire or a stock signal has set it.
	/// </summary>
	public bool Driving => driven || WireInto( "Length" ) is not null;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Length", CircuitType.Number );
		ports.Output( "Count", CircuitType.Number );
	}

	/// <summary>
	/// The hydraulics it drives: those under its own root and under the root of the prop it's welded to.
	/// </summary>
	public List<LengthConstraintEntity> Targets()
	{
		var found = new List<LengthConstraintEntity>();
		var roots = new List<GameObject> { GameObject.Root };
		var welded = CircuitPhysics.Welded( this );
		if ( welded.IsValid() && !roots.Contains( welded.Root ) ) roots.Add( welded.Root );

		foreach ( var root in roots )
			found.AddRange( root.Components.GetAll<LengthConstraintEntity>( FindMode.EverythingInSelfAndDescendants ) );

		return found;
	}

	/// <summary>
	/// The 0–1 setting a hydraulic needs to be <paramref name="units"/> long.
	/// </summary>
	public static float Fraction( LengthConstraintEntity hydraulic, double units )
	{
		var span = hydraulic.MaxLength - hydraulic.MinLength;
		if ( !double.IsFinite( units ) || span <= 0 ) return 0;

		return (float)Math.Clamp( (units - hydraulic.MinLength) / span, 0, 1 );
	}

	protected override void Evaluate()
	{
		var targets = Targets();
		Set( "Count", (double)targets.Count );
		if ( !Driving ) return;

		var units = Number( "Length" );
		foreach ( var hydraulic in targets ) hydraulic.Length = Fraction( hydraulic, units );
	}
}
