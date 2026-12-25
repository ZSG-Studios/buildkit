/// <summary>
/// Parts Circuit no longer has. Saves, dupes and blueprints made before still hold them, so each keeps its class name
/// and its ports: the build loads as it was and its wires can be taken off. They do nothing, and are offered nowhere.
/// </summary>
public class CircuitRemovedPart : CircuitComponent
{
	protected override void OnEnabled()
	{
		WearBody();
		base.OnEnabled();
	}

	// A save names the old body, whose files are gone. Every machine fits the shared one, in the district the old name ends with.
	// It is smaller than all the old bodies, so it never pushes a neighbour away.
	void WearBody()
	{
		var renderer = GameObject.GetComponent<ModelRenderer>( true );
		if ( !renderer.IsValid() ) return;

		var old = renderer.Model?.Name ?? "";
		var district = old.EndsWith( "_residential.vmdl" ) ? 1 : old.EndsWith( "_commercial.vmdl" ) ? 2 : old.EndsWith( "_underground.vmdl" ) ? 3 : 0;
		var body = CircuitLooks.Model( CircuitDistrict.Path( CircuitField.RemovedBody, district ) );
		if ( body is null ) return;

		renderer.MaterialGroup = null;
		renderer.Model = body;
		renderer.Tint = Color.White;
		var box = GameObject.GetComponent<BoxCollider>( true );
		if ( !box.IsValid() ) return;
		box.Center = body.Bounds.Center;
		box.Scale = body.Bounds.Size;
	}
}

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
