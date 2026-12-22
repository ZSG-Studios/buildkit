/// <summary>Receives a microphone reference only. Playback remains a request for local consent.</summary>
[Title( "#circuit.component.voice_speaker" ), Icon( "speaker" )]
public sealed class CircuitVoiceSpeaker : CircuitComponent
{
	int held;
	CircuitMicrophone bound;
	Connection sessionOwner;

	[Sync( SyncFlags.FromHost )] public bool Playing { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Ready { get; set; }
	public override bool Thinks => true;

	public CircuitMicrophone Source
	{
		get
		{
			var target = Input( "Source" )?.Entity;
			if ( !Active || !target.IsValid() || target.IsDestroyed || !target.Active || target.Scene != Scene ) return null;
			var owner = Owner;
			if ( owner is null || owner.Id == Guid.Empty || Connection.Find( owner.Id ) != owner ) return null;
			var mic = target.GetComponent<CircuitMicrophone>();
			return mic.IsValid() && mic.Active && mic.Owner == owner ? mic : null;
		}
	}

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Source", CircuitType.Entity );
		ports.Input( "Play", CircuitType.Bool );
		ports.Input( "Stop", CircuitType.Bool );
		ports.Input( "Clear", CircuitType.Bool );
		ports.Output( "Playing", CircuitType.Bool );
		ports.Output( "Ready", CircuitType.Bool );
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost || !Active ) return;
		var source = Source;
		if ( bound is not null && (bound != source || !bound.IsValid() || sessionOwner != Owner) ) Forget();
		var high = (Bool( "Play" ) ? 1 : 0) | (Bool( "Stop" ) ? 2 : 0) | (Bool( "Clear" ) ? 4 : 0);
		var rise = high & ~held;
		held = high;
		if ( rise == 0 ) return;
		string request;
		if ( (rise & 4) != 0 ) request = "Clear";
		else if ( (high & 4) != 0 ) return;
		else if ( (rise & 2) != 0 ) request = "Stop";
		else if ( (high & 2) != 0 || !source.IsValid() ) return;
		else request = "Play";
		CircuitVoice.Hooks().Request?.Invoke( this, request );
	}

	void Bind( CircuitMicrophone source )
	{
		bound = source;
		sessionOwner = source.IsValid() ? Owner : null;
		CircuitHost.Hooks().Thinking?.Invoke( this, sessionOwner is not null );
	}

	public void Report( bool playing, bool ready )
	{
		if ( !Networking.IsHost ) return;
		var source = playing || ready ? Source : null;
		Bind( source );
		Playing = source.IsValid() && playing;
		Ready = source.IsValid() && ready;
		Set( "Playing", Playing );
		Set( "Ready", Ready );
	}

	void Forget()
	{
		CircuitVoice.Hooks().Forget?.Invoke( this );
		Report( false, false );
	}

	protected override void Think( float delta )
	{
		if ( !bound.IsValid() || sessionOwner != Owner || bound != Source ) Forget();
	}

	protected override void OnEnabled()
	{
		if ( Networking.IsHost ) Report( false, false );
		base.OnEnabled();
		if ( Networking.IsHost ) CircuitHost.Hooks().Thinking?.Invoke( this, bound.IsValid() );
	}

	protected override void OnDisabled()
	{
		if ( Networking.IsHost ) Forget();
		base.OnDisabled();
	}
}
