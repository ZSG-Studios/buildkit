/// <summary>Emit one host tick for a fresh, configured microphone command.</summary>
[Title( "#circuit.gate.voice_command" ), Icon( "record_voice_over" )]
public sealed class CircuitVoiceCommandGate : CircuitComponent
{
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Matched { get; set; } = new();

	CircuitMicrophone source;
	int serial;

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Enable", CircuitType.Bool );
		ports.Input( "Phrase", CircuitType.String );
		ports.Input( "Mic", CircuitType.Entity );
		ports.Output( "Matched", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Matched" ? Matched : null;

	// A newly armed or retargeted gate must not replay an already active match.
	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		var entity = Input( "Mic" )?.Entity;
		source = Bool( "Enable" ) && entity.IsValid() && !entity.IsDestroyed && entity.Scene == Scene
			? entity.GetComponent<CircuitMicrophone>() : null;
		serial = source.IsValid() ? source.MatchSerial : 0;
		Set( "Matched", false );
		CircuitHost.Hooks().Thinking?.Invoke( this, source.IsValid() );
	}

	protected override void Think( float delta )
	{
		if ( !Networking.IsHost ) return;
		if ( !source.IsValid() || !source.Active || source.GameObject.IsDestroyed || source.Scene != Scene ||
			source.GameObject != Input( "Mic" )?.Entity || !Bool( "Enable" ) )
		{
			source = null;
			Set( "Matched", false );
			CircuitHost.Hooks().Thinking?.Invoke( this, false );
			return;
		}

		var fresh = source.MatchSerial != serial;
		serial = source.MatchSerial;
		var match = fresh && source.Matched && source.Command > 0 &&
			CircuitVoiceCommands.Current( this, source ) && CircuitVoiceCommands.Match( source.Commands, Text( "Phrase" ) ) == source.Command;
		Set( "Matched", match );
	}
}
