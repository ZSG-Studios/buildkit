/// <summary>The host selects a camera of the Screen's owner. Every player near the Screen renders its view.</summary>
[Title( "#circuit.component.monitor" ), Icon( "monitor" )]
public sealed class CircuitMonitor : CircuitComponent
{
	[SignalInput]
	public bool Off { get => Bool( "Off" ); set => Receive( "Off", value ); }

	[Sync( SyncFlags.FromHost )]
	public Guid FeedId { get; set; }

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Camera", CircuitType.Entity );
		ports.Input( "Off", CircuitType.Bool );
	}

	// Resolve on both sides so a deleted, disabled or transferred object can't keep displaying.
	CircuitFeedCamera Source( GameObject target )
	{
		var owner = Owner;
		if ( owner is null || owner.Id == Guid.Empty ) return null;
		if ( !target.IsValid() || target.IsDestroyed || target.Scene != GameObject.Scene || !target.Active ) return null;
		var source = target.GetComponent<CircuitFeedCamera>();
		if ( !source.IsValid() || !source.Enabled || !source.Broadcasting || source.Owner?.Id != owner.Id ) return null;
		return source;
	}

	// A camera can change owner or become inactive without changing the wired Entity.
	// Recheck that input even when the current binding is empty so access can recover.
	double nextFeedCheck;

	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		nextFeedCheck = Time.NowDouble + 0.1;
		var target = Active && !Off ? Input( "Camera" )?.Entity : null;
		var source = target.IsValid() ? Source( target ) : null;
		var id = source.IsValid() ? source.GameObject.Id : Guid.Empty;
		if ( FeedId != id ) FeedId = id;
	}

	/// <summary>The camera this Screen shows to a connected player, whoever owns it, or null.</summary>
	public CircuitFeedCamera ViewFor( Connection viewer )
	{
		if ( FeedId == Guid.Empty || !Active || viewer is null || viewer.Id == Guid.Empty ) return null;
		return Source( CircuitWireRegistry.Find( FeedId ) );
	}

	protected override void OnUpdate()
	{
		if ( Networking.IsHost && Time.NowDouble >= nextFeedCheck ) Evaluate();
		CircuitMonitorView.Update( this );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();
		CircuitFeedViewer.Republish();
	}

	protected override void OnDisabled()
	{
		CircuitMonitorView.Release( this );
		nextFeedCheck = 0;
		if ( Networking.IsHost && FeedId != Guid.Empty ) FeedId = Guid.Empty;
		base.OnDisabled();
	}
}
