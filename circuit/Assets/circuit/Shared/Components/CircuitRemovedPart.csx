/// <summary>
/// Parts Circuit no longer has. Saves, dupes and blueprints made before still hold them, so each keeps its class name
/// and its ports: the build loads as it was and its wires can be taken off. They do nothing, and are offered nowhere.
/// </summary>
public class CircuitRemovedPart : CircuitComponent { }

public sealed class CircuitMicrophone : CircuitRemovedPart
{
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
}

/// <summary>The Speaker's old Voice mode. An ordinary Speaker is a CircuitSoundEmitter.</summary>
public sealed class CircuitVoiceSpeaker : CircuitRemovedPart
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Source", CircuitType.Entity );
		ports.Input( "Play", CircuitType.Bool );
		ports.Input( "Stop", CircuitType.Bool );
		ports.Input( "Clear", CircuitType.Bool );
		ports.Output( "Playing", CircuitType.Bool );
		ports.Output( "Ready", CircuitType.Bool );
	}
}

public sealed class CircuitVoiceCommandGate : CircuitRemovedPart
{
	// Sandbox wires went out from this one.
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Matched { get; set; } = new();

	protected override SignalOutput NativeOutput( string id ) => id == "Matched" ? Matched : null;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Enable", CircuitType.Bool );
		ports.Input( "Phrase", CircuitType.String );
		ports.Input( "Mic", CircuitType.Entity );
		ports.Output( "Matched", CircuitType.Bool, native: true );
	}
}
