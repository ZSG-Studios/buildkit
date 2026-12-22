/// <summary>Wire requests a local decision. Only the host can report a session or a matched index.</summary>
[Title( "#circuit.component.microphone" ), Icon( "mic" )]
public sealed class CircuitMicrophone : CircuitComponent
{
	string commands = "";
	int held;
	float remaining;
	Connection sessionOwner;
	bool listeningApproved;

	[Property, ClientEditable, Title( "#circuit.setting.commands" )]
	public string Commands
	{
		get => commands;
		set
		{
			var next = value ?? "";
			if ( commands == next ) return;
			if ( !CircuitVoiceCommands.Valid( next ) ) next = "";
			commands = next;
			if ( Networking.IsHost && Active )
			{
				ResetMatch();
				CircuitVoice.Hooks().Forget?.Invoke( this );
				Report( false, false );
			}
		}
	}

	[Sync( SyncFlags.FromHost )] public bool Recording { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Listening { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Ready { get; set; }
	public int MatchSerial { get; private set; }
	public bool Matched => Command != 0;
	int pulse;
	public int Command => pulse != 0 && listeningApproved && Listening && Active && sessionOwner is not null && Owner == sessionOwner &&
		Connection.Find( sessionOwner.Id ) == sessionOwner ? pulse : 0;
	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Record", CircuitType.Bool );
		ports.Input( "Listen", CircuitType.Bool );
		ports.Input( "Stop", CircuitType.Bool );
		ports.Input( "Clear", CircuitType.Bool );
		ports.Output( "Source", CircuitType.Entity );
		ports.Output( "Recording", CircuitType.Bool );
		ports.Output( "Listening", CircuitType.Bool );
		ports.Output( "Ready", CircuitType.Bool );
		ports.Output( "Command", CircuitType.Number );
		ports.Output( "Matched", CircuitType.Bool );
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost || !Active ) return;
		if ( Output( "Source" )?.Entity != GameObject ) Set( "Source", CircuitValue.Of( GameObject ) );
		var high = (Bool( "Record" ) ? 1 : 0) | (Bool( "Listen" ) ? 2 : 0) |
			(Bool( "Stop" ) ? 4 : 0) | (Bool( "Clear" ) ? 8 : 0);
		var rise = high & ~held;
		held = high;
		if ( rise == 0 ) return;
		string request;
		if ( (rise & 8) != 0 ) request = "Clear";
		else if ( (high & 8) != 0 ) return;
		else if ( (rise & 4) != 0 ) request = "Stop";
		else if ( (high & 4) != 0 ) return;
		else if ( (rise & 2) != 0 && commands.Length > 0 ) request = "Listen";
		else if ( (rise & 1) != 0 ) request = "Record";
		else return;
		if ( request == "Stop" || request == "Clear" ) ResetMatch();
		CircuitVoice.Hooks().Request?.Invoke( this, request );
	}

	public void Report( bool recording, bool ready, bool listening = false )
	{
		if ( !Networking.IsHost ) return;
		var owner = Owner;
		var valid = Active && !GameObject.IsDestroyed && owner is not null && owner.Id != Guid.Empty &&
			Connection.Find( owner.Id ) == owner;
		Recording = valid && recording;
		listeningApproved = valid && listening && !recording && commands.Length > 0;
		Listening = listeningApproved;
		Ready = valid && ready;
		if ( sessionOwner != owner || !listeningApproved ) ResetMatch();
		sessionOwner = Recording || Listening || Ready ? owner : null;
		Set( "Recording", Recording );
		Set( "Listening", Listening );
		Set( "Ready", Ready );
		CircuitHost.Hooks().Thinking?.Invoke( this, sessionOwner is not null );
	}

	public bool Match( int command )
	{
		if ( !Networking.IsHost || !Active || GameObject.IsDestroyed || !listeningApproved || !Listening ||
			sessionOwner is null || Owner != sessionOwner || Connection.Find( sessionOwner.Id ) != sessionOwner || pulse != 0 ||
			!CircuitVoiceCommands.Contains( commands, command ) ) return false;
		MatchSerial = MatchSerial == int.MaxValue ? 1 : MatchSerial + 1;
		remaining = 0.2f;
		pulse = command;
		Set( "Command", (double)command );
		Set( "Matched", true );
		return true;
	}

	void ResetMatch()
	{
		remaining = 0;
		pulse = 0;
		Set( "Matched", false );
		Set( "Command", 0.0 );
	}

	protected override void Think( float delta )
	{
		if ( sessionOwner is null || sessionOwner != Owner || Connection.Find( sessionOwner.Id ) != sessionOwner )
		{
			CircuitVoice.Hooks().Forget?.Invoke( this );
			Report( false, false );
			return;
		}
		if ( !Matched ) return;
		remaining -= delta;
		if ( remaining <= 0.00001f ) ResetMatch();
	}

	protected override void OnEnabled()
	{
		if ( Networking.IsHost ) Report( false, false );
		base.OnEnabled();
		if ( Networking.IsHost ) CircuitHost.Hooks().Thinking?.Invoke( this, sessionOwner is not null );
	}

	protected override void OnDisabled()
	{
		if ( Networking.IsHost )
		{
			CircuitVoice.Hooks().Forget?.Invoke( this );
			Report( false, false );
		}
		base.OnDisabled();
	}
}
