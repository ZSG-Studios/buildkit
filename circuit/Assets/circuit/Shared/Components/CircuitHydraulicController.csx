/// <summary>
/// Physics: sets the length of each selected Sandbox hydraulic, muscle or winch on the prop it's welded to
/// (and on its own object) to the Length input, in units, kept between each one's own minimum and
/// maximum. It only drives once Length has been wired, so placing it doesn't collapse anything.
/// Length is also a Sandbox signal input; Count is how many it drives.
/// </summary>
[Title( "#circuit.component.hydraulic" ), Icon( "unfold_more" )]
public sealed class CircuitHydraulicController : CircuitComponent
{
	bool driven;
	float checkTargets;
	readonly double setupUntil = Time.NowDouble + 1;
	public override bool Thinks => true;
	protected override void Think( float delta )
	{
		checkTargets += delta;
		if ( checkTargets < 0.2f ) return;
		checkTargets = 0;
		if ( !Selected || Linked.Count > CircuitMechanism.Limit ) { RunEvaluate(); return; }
		for ( int i = 0; i < Linked.Count; i++ )
			if ( !Eligible( Linked[i] ) || Linked.IndexOf( Linked[i] ) != i ) { RunEvaluate(); return; }
	}
	[Property, Hide] public bool Selected { get; set; }
	[Property, Hide] public List<LengthConstraintEntity> Linked { get; set; } = new();

	bool AllowedEnd( GameObject end )
	{
		// A stock attachment may carry its own Ownable, distinct from the prop it drives.
		return CircuitMechanism.Allowed( this, end ) && (end == end.Root || CircuitMechanism.Allowed( this, end.Root ));
	}

	public bool Eligible( LengthConstraintEntity item )
	{
		if ( !item.IsValid() || item.Scene != Scene || item.Animated || !AllowedEnd( item.GameObject )
			|| !float.IsFinite( item.MinLength ) || !float.IsFinite( item.MaxLength ) || item.MinLength > item.MaxLength ) return false;

		var joint = item.Joint;
		// An inactive, unbound length setting has no live endpoints. Recheck on activation.
		if ( joint is null ) return !item.Enabled;
		return joint.IsValid() && joint.Active && !joint.IsBroken && joint.Scene == Scene
			&& AllowedEnd( joint.GameObject ) && AllowedEnd( joint.Body )
			&& (joint.AnchorBody is null || AllowedEnd( joint.AnchorBody ))
			&& (joint.Object1 is null || AllowedEnd( joint.Object1 ))
			&& (joint.Object2 is null || AllowedEnd( joint.Object2 ));
	}

	public bool Toggle( LengthConstraintEntity item )
	{
		if ( !Networking.IsHost || !Eligible( item ) ) return false;
		for ( int i = Linked.Count - 1; i >= 0; i-- ) if ( !Eligible( Linked[i] ) ) Linked.RemoveAt( i );
		if ( !Linked.Remove( item ) )
		{
			if ( Linked.Count >= CircuitMechanism.Limit ) return false;
			Linked.Add( item );
		}
		Selected = true;
		RunEvaluate();
		return true;
	}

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

	/// <summary>Says what is missing before it can move.</summary>
	public override string Describe() =>
		(Targets().Count == 0 ? "No hydraulic linked: use Link mechanisms in the spawn tool | " : "") + (!Driving ? "Wire Length to drive | " : "") + base.Describe();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Length", CircuitType.Number );
		ports.Output( "Count", CircuitType.Number );
	}

	/// <summary>
	/// Discover once during setup. An empty explicit selection stays empty.
	/// </summary>
	public List<LengthConstraintEntity> Targets()
	{
		if ( !Networking.IsHost ) return Linked.ToList();
		if ( Linked.Count > 0 ) Selected = true;
		if ( Selected )
		{
			var previous = Linked.Count;
			for ( int i = 0; i < Linked.Count; )
			{
				var item = Linked[i];
				if ( i >= CircuitMechanism.Limit || !Eligible( item ) || Linked.IndexOf( item ) != i ) Linked.RemoveAt( i );
				else i++;
			}
			if ( previous != Linked.Count ) CircuitMechanism.Refresh( this );
			return Linked.ToList();
		}
		if ( Time.NowDouble > setupUntil ) { Selected = true; return Linked.ToList(); }
		var found = new List<LengthConstraintEntity>();
		var roots = new List<GameObject> { GameObject.Root };
		var welded = CircuitPhysics.Welded( this );
		if ( welded.IsValid() && !roots.Contains( welded.Root ) ) roots.Add( welded.Root );

		foreach ( var root in roots )
			found.AddRange( root.Components.GetAll<LengthConstraintEntity>( FindMode.EverythingInSelfAndDescendants ) );

		for ( int i = found.Count - 1; i >= 0; i-- ) if ( !Eligible( found[i] ) ) found.RemoveAt( i );
		if ( found.Count > 0 ) Selected = true;
		if ( found.Count == 1 ) Linked.Add( found[0] );
		if ( Selected ) CircuitMechanism.Refresh( this );
		return Linked.ToList();
	}

	/// <summary>
	/// The 0–1 setting a hydraulic needs to be <paramref name="units"/> long.
	/// </summary>
	public static float Fraction( LengthConstraintEntity hydraulic, double units )
	{
		var span = hydraulic.MaxLength - hydraulic.MinLength;
		if ( !double.IsFinite( units ) || !float.IsFinite( span ) || span <= 0 ) return 0;

		return (float)Math.Clamp( (units - hydraulic.MinLength) / span, 0, 1 );
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		var targets = Targets();
		Set( "Count", (double)targets.Count );
		if ( !Driving ) return;

		var units = Number( "Length" );
		foreach ( var hydraulic in targets ) hydraulic.Length = Fraction( hydraulic, units );
	}
}
