/// <summary>
/// Wires between Circuit and Sandbox's own lights, thrusters, wheels and buttons. They are ordinary
/// Sandbox links: a ManualLink pair and a signal connection, so Sandbox's Wire tool, undo and
/// remover cut them like any other. Host only.
/// </summary>
public static class CircuitSandboxWire
{
	public const string ButtonOutput = "Pressed";

	/// <summary>The Sandbox part on an object, or null. A Circuit part is never one.</summary>
	public static Component Find( GameObject go )
	{
		if ( !go.IsValid() || go.GetComponentInParent<CircuitComponent>().IsValid() ) return null;
		return (Component)go.GetComponentInParent<PointLightEntity>() ?? (Component)go.GetComponentInParent<SpotLightEntity>() ??
			(Component)go.GetComponentInParent<ThrusterEntity>() ?? (Component)go.GetComponentInParent<WheelEntity>() ??
			(Component)go.GetComponentInParent<ButtonEntity>();
	}

	/// <summary>The part's inputs under Sandbox's own port ids, its default one first.</summary>
	public static string[] Inputs( Component stock ) => stock switch
	{
		PointLightEntity or SpotLightEntity => new[] { "Toggle", "TurnOn", "TurnOff" },
		ThrusterEntity => new[] { "Activate", "Reverse" },
		WheelEntity => new[] { "Forward", "Reverse", "Brake", "TurnLeft", "TurnRight" },
		_ => Array.Empty<string>()
	};

	public static CircuitType InputType( Component stock, string input ) =>
		stock is ThrusterEntity || (stock is WheelEntity && input != "Brake") ? CircuitType.Number : CircuitType.Bool;

	static CircuitPort Port( Component stock, string input ) => new( input, InputType( stock, input ), true, false );

	/// <summary>A Circuit output into a Sandbox input. Null when linked, else the reason's phrase key.</summary>
	public static string Connect( CircuitComponent source, string output, Component target, string input, out GameObject link )
	{
		link = null;
		var port = source.IsValid() ? source.Ports.FindOutput( output ) : null;
		if ( port is null || !target.IsValid() || !Inputs( target ).Contains( input ) ) return "circuit.refuse.unavailable";
		// A lamp that follows a secret value would give it away.
		if ( CircuitSecrets.Hidden( source, port ) ) return "circuit.refuse.secret";
		var wanted = Port( target, input );
		if ( CircuitWireFit.Kind( port, wanted ) == CircuitWireFitKind.Refused ) return "circuit.refuse.type_mismatch";
		if ( source.GameObject.Root == target.GameObject.Root ) return "circuit.refuse.unavailable";

		// Every output goes through a bridge, which converts it as a Circuit wire would.
		if ( source.GameObject.GetComponents<CircuitWireBridge>().Any( x => x.Feeds( output, target, input ) ) ) return "circuit.refuse.duplicate_wire";
		var bridge = source.GameObject.AddComponent<CircuitWireBridge>();
		bridge.Bind( source, output, InputType( target, input ) );
		return Link( bridge, nameof( CircuitWireBridge.Out ), bridge.Out, target, input, out link );
	}

	/// <summary>A Sandbox button into a Circuit input that takes Sandbox signals.</summary>
	public static string ConnectButton( ButtonEntity button, CircuitComponent target, string input, out GameObject link )
	{
		link = null;
		if ( !button.IsValid() || !target.IsValid() || target.Ports.FindInput( input ) is null ) return "circuit.refuse.unavailable";
		if ( !target.MayRewire( Rpc.Caller, input ) ) return "circuit.refuse.not_yours";
		var port = target.Ports.FindInput( input );
		var on = new CircuitPort( ButtonOutput, CircuitType.Bool, false, false );
		if ( CircuitWireFit.Kind( on, port ) == CircuitWireFitKind.Refused ) return "circuit.refuse.type_mismatch";
		if ( button.GameObject.Root == target.GameObject.Root ) return "circuit.refuse.unavailable";
		var receiver = target.GameObject.GetComponents<CircuitWireReceiver>().FirstOrDefault( x => x.Port == input );
		if ( receiver is null )
		{
			receiver = target.GameObject.AddComponent<CircuitWireReceiver>();
			receiver.Bind( target, input );
		}
		return Link( button, ButtonOutput, button.Pressed, receiver, nameof( CircuitWireReceiver.In ), out link );
	}

	static string Link( Component source, string outputId, SignalOutput output, Component target, string inputId, out GameObject link )
	{
		link = null;
		if ( output is null ) return "circuit.refuse.unavailable";
		var rows = output.Connections ??= new();
		if ( rows.Any( row => row is not null && row.Target == target && row.Input == inputId ) ) return "circuit.refuse.duplicate_wire";

		// The same pair Sandbox's own linking makes, one end under each object.
		var first = new GameObject( source.GameObject.Root, false, "link" );
		var second = new GameObject( target.GameObject.Root, false, "link" );
		var near = first.AddComponent<ManualLink>();
		var far = second.AddComponent<ManualLink>();
		near.Body = second;
		far.Body = first;
		foreach ( var end in new[] { near, far } )
		{
			end.SignalSource = source;
			end.SignalOutputId = outputId;
			end.SignalTarget = target;
			end.SignalInputId = inputId;
		}
		rows.Add( new SignalConnection { Target = target, Input = inputId } );
		second.Enabled = true;
		first.Enabled = true;
		second.NetworkSpawn();
		first.NetworkSpawn();
		source.GameObject.Network?.Refresh();
		link = first;
		return null;
	}
}

/// <summary>
/// Sends a Circuit output that is no Sandbox signal to Sandbox inputs, converted as a Circuit wire
/// would convert it. One per link; it goes when its link is cut.
/// </summary>
public sealed class CircuitWireBridge : Component
{
	[Property, Sync, SignalOutput] public SignalOutput Out { get; set; } = new();
	[Property] public CircuitComponent Source { get; set; }
	[Property] public string Port { get; set; }
	[Property] public CircuitType Wanted { get; set; }

	float last = float.NaN;

	public void Bind( CircuitComponent source, string port, CircuitType wanted )
	{
		Source = source;
		Port = port;
		Wanted = wanted;
	}

	public bool Feeds( string port, Component target, string input ) =>
		Port == port && Out?.Connections?.Any( row => row is not null && row.Target == target && row.Input == input ) == true;

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Out?.Connections is null || Out.Connections.Count == 0 )
		{
			Destroy();
			return;
		}
		var port = Source.IsValid() ? Source.Ports.FindOutput( Port ) : null;
		var value = port is null || CircuitSecrets.Hidden( Source, port ) ? 0f : (float)port.Value.To( Wanted ).Number;
		// Sent on change only.
		if ( value == last ) return;
		last = value;
		if ( Wanted == CircuitType.Bool ) Out.Emit( this, value != 0f );
		else Out.Emit( this, value );
	}
}

/// <summary>
/// Takes a Sandbox button's signal for one Circuit input, so any input that takes On/off can be
/// wired, converted as a Circuit wire would convert it. It goes when no link points at it.
/// </summary>
public sealed class CircuitWireReceiver : Component
{
	[Property] public CircuitComponent Part { get; set; }
	[Property] public string Port { get; set; }

	bool held;
	float nextCheck = 1f;

	[SignalInput]
	public bool In
	{
		get => held;
		set
		{
			held = value;
			if ( Part.IsValid() && Part.Accept( Port, CircuitValue.Of( value ) ) ) CircuitHost.Hooks().InputChanged( Part );
		}
	}

	public void Bind( CircuitComponent part, string port )
	{
		Part = part;
		Port = port;
	}

	protected override void OnFixedUpdate()
	{
		// Looking for the link once a second is enough to tidy up after a cut.
		nextCheck -= Time.Delta;
		if ( !Networking.IsHost || nextCheck > 0f ) return;
		nextCheck = 1f;
		if ( !GameObject.Root.GetComponentsInChildren<ManualLink>( true ).Any( x => x.SignalTarget == this ) ) Destroy();
	}
}
