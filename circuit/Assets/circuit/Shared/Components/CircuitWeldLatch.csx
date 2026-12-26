/// <summary>
/// Physics: joins the prop it's welded to (or itself) to whatever prop its short beam (straight out
/// of its face, up to its Range) touches. While Weld is on the two are welded; while NoCollide is
/// on they pass through each other. Turning an input off undoes it. The joins are rebuilt from the
/// inputs, so they aren't saved or duplicated themselves. It only joins props its owner has
/// access to. Weld and NoCollide are also Sandbox signal ports.
/// </summary>
[Title( "#circuit.component.latch" ), Icon( "link" )]
public sealed class CircuitWeldLatch : CircuitComponent
{
	/// <summary>
	/// The longest beam allowed.
	/// </summary>
	public const float MaxReach = 256;

	float range = 32;

	bool ownToggleOn;
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }

	readonly CircuitSwitch power = new();


	/// <summary>
	/// How far its beam reaches, in units (1–256).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.range" ), Range( 1, 256 )]
	public float Range
	{
		get => range;
		set { if ( MayEditSettings( Rpc.Caller ) ) range = Clean( value, 1, MaxReach, 32 ); }
	}

	/// <summary>
	/// Welds while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Weld { get => Bool( "Weld" ); set => Receive( "Weld", value ); }

	/// <summary>
	/// Stops collisions while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool NoCollide { get => Bool( "NoCollide" ); set => Receive( "NoCollide", value ); }

	/// <summary>
	/// Whether it's welding something now, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Welded { get; set; } = new();

	/// <summary>
	/// The object holding the weld it made, or null. Host only.
	/// </summary>
	public GameObject WeldJoint { get; set; }

	/// <summary>
	/// The object holding the no-collide it made, or null. Host only.
	/// </summary>
	public GameObject FilterJoint { get; set; }

	/// <summary>Says what it waits for while nothing drives it.</summary>
	public override string Describe() =>
		(WireInto( "On" ) is null && WireInto( "Weld" ) is null && WireInto( "NoCollide" ) is null && !Input( "Weld" ).IsOn && !Input( "NoCollide" ).IsOn ? "Wire On to weld | " : "") + base.Describe();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Weld", CircuitType.Bool );
		ports.Input( "NoCollide", CircuitType.Bool );
		ports.Input( "On", CircuitType.Bool );
		ports.Setting( "Range", CircuitType.Number );
		ports.Output( "Welded", CircuitType.Bool, native: true );
		ports.Output( "NoCollided", CircuitType.Bool );
		ports.Output( "Target", CircuitType.Entity );
		ports.Output( "Active", CircuitType.Bool );
	}

	// On is Weld's everyday name; either one welds.
	bool Welding()
	{
		var on = power.Read( Bool( "On" ), ToggleOn );
		return Bool( "Weld" ) || on;
	}

	public override bool Thinks => true;

	protected override SignalOutput NativeOutput( string id ) => id == "Welded" ? Welded : null;

	/// <summary>
	/// Keeps trying while an input is on but nothing was in reach, and notices a join that broke.
	/// </summary>
	protected override void Think( float delta )
	{
		var waiting = (Welding() && !WeldJoint.IsValid()) || (Bool( "NoCollide" ) && !FilterJoint.IsValid());
		var broken = Output( "Welded" ).IsOn != WeldJoint.IsValid() || Output( "NoCollided" ).IsOn != FilterJoint.IsValid();
		if ( waiting || broken || WeldJoint.IsValid() || FilterJoint.IsValid() ) Evaluate();
	}

	/// <summary>
	/// The prop its beam touches now that its owner may join to, or null.
	/// </summary>
	public GameObject Find()
	{
		var reach = CircuitPhysics.Range( Clean( SettingNumber( "Range", Range ), 1, MaxReach, 32 ) );
		if ( reach <= 0 || !CircuitMechanism.Allowed( this, Anchor() ) ) return null;
		var trace = CircuitPhysics.Beam( this, reach );
		var hit = trace.Hit ? trace.GameObject : null;
		if ( !hit.IsValid() || ToolMode.IsWorldObject( hit ) ) return null;

		var body = hit.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors );
		if ( !body.IsValid() || !Allowed( body.GameObject ) ) return null;

		return body.GameObject;
	}

	/// <summary>
	/// What it joins from: the prop it's welded to, else itself.
	/// </summary>
	public GameObject Anchor() => CircuitPhysics.Welded( this ) ?? GameObject;

	bool Allowed( GameObject target )
	{
		return target.IsValid() && target.Root != Anchor().Root && !ToolMode.IsWorldObject( target )
			&& target.Components.Get<Rigidbody>( FindMode.EverythingInSelf ).IsValid()
			&& CircuitMechanism.Allowed( this, target );
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		var anchor = Anchor();
		var weld = Welding();
		var noCollide = Bool( "NoCollide" );
		var allowed = (weld || noCollide) && CircuitMechanism.Allowed( this, anchor );
		if ( WeldJoint.IsValid() )
		{
			var joint = WeldJoint.Components.Get<FixedJoint>( FindMode.EverythingInSelf );
			if ( !weld || !allowed || WeldJoint.Parent != anchor || !joint.IsValid() || joint.IsBroken || !Allowed( joint.Body ) )
				WeldJoint = CircuitPhysics.Drop( WeldJoint );
		}
		if ( FilterJoint.IsValid() )
		{
			var filter = FilterJoint.Components.Get<PhysicsFilter>( FindMode.EverythingInSelf );
			if ( !noCollide || !allowed || FilterJoint.Parent != anchor || !filter.IsValid() || !Allowed( filter.Body ) )
				FilterJoint = CircuitPhysics.Drop( FilterJoint );
		}

		if ( allowed && ((weld && !WeldJoint.IsValid()) || (noCollide && !FilterJoint.IsValid())) )
		{
			// Both controls refer to the same pair, even if the beam has moved since engagement.
			var target = Joined();
			if ( !target.IsValid() && MayQuery() ) target = Find();
			if ( target.IsValid() )
			{
				if ( weld && !WeldJoint.IsValid() )
				{
					WeldJoint = CircuitPhysics.Join( anchor, target, true );
					// The independent filter alone controls collision suppression.
					WeldJoint.Components.Get<FixedJoint>().EnableCollision = true;
				}
				if ( noCollide && !FilterJoint.IsValid() ) FilterJoint = CircuitPhysics.Join( anchor, target, false );
			}
		}

		Set( "Welded", WeldJoint.IsValid() );
		Set( "NoCollided", FilterJoint.IsValid() );
		Set( "Target", CircuitValue.Of( Joined() ) );
		Set( "Active", WeldJoint.IsValid() || FilterJoint.IsValid() );
	}

	public GameObject Joined()
	{
		var weld = WeldJoint.IsValid() ? WeldJoint.Components.Get<FixedJoint>( FindMode.EverythingInSelf )?.Body : null;
		return weld ?? (FilterJoint.IsValid() ? FilterJoint.Components.Get<PhysicsFilter>( FindMode.EverythingInSelf )?.Body : null);
	}

	protected override void OnDisabled()
	{
		if ( Networking.IsHost )
		{
			WeldJoint = CircuitPhysics.Drop( WeldJoint );
			FilterJoint = CircuitPhysics.Drop( FilterJoint );
		}
		base.OnDisabled();
	}

	protected override void OnDestroy()
	{
		CircuitPhysics.Drop( WeldJoint );
		CircuitPhysics.Drop( FilterJoint );
		base.OnDestroy();
	}
}
