/// <summary>
/// Wires Circuit components together. Aim at a component and press primary fire to pick its
/// input under the crosshair (secondary fire steps through the ports), then primary fire on
/// another component's output to wire it. Hold run while picking to pick several inputs and
/// wire them all to one output. Reload clears the picked inputs, or unwires the input aimed at.
/// The crosshair turns red when the output's kind can't feed every picked input.
/// </summary>
[Title( "#circuit.tool.wire.name" )]
[Icon( "cable" )]
[ClassName( "circuit_wire" )]
[Group( "#circuit.group" )]
public sealed class CircuitWireTool : ToolMode
{
	readonly List<KeyValuePair<CircuitComponent, string>> picked = new();
	CircuitComponent hovered;
	int portIndex;
	int undoGroup;
	readonly CircuitWatcher watcher = new();

	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.tool.wire.description";

	/// <summary>
	/// Whether primary fire now wires an output (inputs are picked and run isn't held).
	/// </summary>
	public bool ChoosingOutput => picked.Count > 0 && !Input.Down( "run" );

	/// <summary>
	/// The inputs picked so far: each component and input id.
	/// </summary>
	public IReadOnlyList<KeyValuePair<CircuitComponent, string>> Picked => picked;

	/// <summary>
	/// The port under the crosshair (an input while picking, an output while wiring), or null.
	/// </summary>
	public CircuitPort Port
	{
		get
		{
			var ports = Ports();
			return ports.Count == 0 ? null : ports[portIndex % ports.Count];
		}
	}

	/// <summary>
	/// The aimed port, how many inputs are picked, and the aimed component's live values.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			if ( !hovered.IsValid() && picked.Count == 0 ) return null;

			var port = Port is { } aimed ? aimed.Label : null;
			var count = picked.Count > 0 ? $"{picked.Count} ✓" : null;
			return new ToolStatus( port ?? count ?? "", port is null ? null : count, hovered.IsValid() ? hovered.Readout : null );
		}
	}

	protected override IEnumerable<ToolHint> ExtraHints => picked.Count > 0
		? new[] { new ToolHint( "#circuit.hint.pick_more", new[] { "run", "attack1" } ) }
		: System.Array.Empty<ToolHint>();

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => ChoosingOutput ? "#circuit.hint.wire" : "#circuit.hint.pick_input", OnPrimary );
		RegisterAction( ToolInput.Secondary, () => hovered.IsValid() ? "#circuit.hint.next_port" : null, OnSecondary );
		RegisterAction( ToolInput.Reload, () => ReloadHint( picked.Count, hovered, Port ), OnReload );
	}

	/// <summary>
	/// Tracks the component under the crosshair, draws the picked inputs' pending wires, and
	/// turns the crosshair red when primary fire would do nothing or be refused.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		var component = select.IsValid() ? select.GameObject.GetComponentInParent<CircuitComponent>() : null;
		if ( component != hovered )
		{
			hovered = component;
			portIndex = 0;
		}

		if ( watcher.Due( hovered, Time.NowDouble ) ) Watch( watcher.Watching );
		picked.RemoveAll( x => !x.Key.IsValid() );
		var aim = select.IsValid() ? select.WorldPosition() : AimRay.Project( 128 );
		foreach ( var pick in picked ) DebugOverlay.Line( pick.Key.WorldPosition, aim, CircuitLook.Accent );

		var port = Port;
		IsValidState = port is not null && OwnableExtensions.HasAccess( hovered.GameObject, Connection.Local ) && (!ChoosingOutput || picked.All( x => Fits( port, x ) ));

		base.OnControl();
	}

	/// <summary>
	/// The reload hint: clear the picks, or unwire the aimed input when it has a wire (read from the
	/// host's synced list on clients), else none.
	/// </summary>
	public static string ReloadHint( int picked, CircuitComponent hovered, CircuitPort port )
	{
		if ( picked > 0 ) return "#circuit.hint.clear";
		return port is { IsInput: true } && hovered.IsValid() && hovered.IsWired( port.Id ) ? "#circuit.hint.unwire" : null;
	}

	IReadOnlyList<CircuitPort> Ports()
	{
		if ( !hovered.IsValid() ) return System.Array.Empty<CircuitPort>();

		return ChoosingOutput ? hovered.Ports.Outputs : hovered.Ports.Inputs;
	}

	static bool Fits( CircuitPort output, KeyValuePair<CircuitComponent, string> input )
	{
		var port = input.Key.Ports.FindInput( input.Value );
		return port is not null && CircuitTypes.Compatible( output.Type, port.Type );
	}

	void OnPrimary()
	{
		var port = Port;
		if ( port is null ) return;

		if ( !ChoosingOutput )
		{
			var index = picked.FindIndex( x => x.Key == hovered && x.Value == port.Id );
			if ( index >= 0 ) picked.RemoveAt( index );
			else picked.Add( new KeyValuePair<CircuitComponent, string>( hovered, port.Id ) );
			portIndex = 0;
			return;
		}

		if ( !picked.All( x => Fits( port, x ) ) ) return;

		undoGroup++;
		foreach ( var pick in picked ) Link( hovered, port.Id, pick.Key, pick.Value, undoGroup );
		picked.Clear();
		portIndex = 0;
		ShootEffects( TraceSelect() );
	}

	void OnSecondary()
	{
		if ( Ports().Count > 0 ) portIndex = (portIndex + 1) % Ports().Count;
	}

	void OnReload()
	{
		if ( picked.Count > 0 )
		{
			picked.Clear();
			portIndex = 0;
			return;
		}

		if ( Port is { IsInput: true } port && hovered.IsValid() && hovered.IsWired( port.Id ) )
			Unlink( hovered, port.Id );
	}

	/// <summary>
	/// Wires <c>source.output</c> into <c>target.input</c> on the host. A wire is data: the host
	/// records it on this click group's undo token and makes one only when the group had none, so
	/// one click's wires undo together and no object per wire is spawned. Wires made by one click
	/// share <paramref name="group"/>, so they undo together.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Link( Component source, string output, Component target, string input, int group )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return;

		var caller = Rpc.Caller;
		if ( source is not CircuitComponent from || target is not CircuitComponent to || !from.IsValid() || !to.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
			return;
		}

		if ( !CanTarget( from.GameObject ) || !CanTarget( to.GameObject ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}

		var link = CircuitHost.Hooks().Link;
		var result = link is null ? CircuitHostResult.Refuse( "circuit.refuse.unavailable" ) : link( new CircuitLinkRequest { Caller = caller, Source = from, Output = output, Target = to, Input = input, Group = group } );
		if ( !result.Ok )
		{
			CircuitRefuse.Send( caller, result.Reason );
			return;
		}

		// One undo entry per click, holding the click's wires through its hidden token. A group
		// that still had a live token records onto it (no entry), so it can't undo twice.
		if ( result.New && result.Object.IsValid() ) AddUndoObject( result.Object, "#circuit.undo.wire", group );

		FirePostToolAction( ToolInput.Primary );
	}

	/// <summary>
	/// Removes the wire into <c>target.input</c> on the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Unlink( Component target, string input )
	{
		if ( !FireToolAction( ToolInput.Reload ) ) return;

		var caller = Rpc.Caller;
		if ( target is not CircuitComponent to || !to.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
			return;
		}

		if ( !CanTarget( to.GameObject ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}

		var unlink = CircuitHost.Hooks().Unlink;
		var reason = unlink is null ? "circuit.refuse.unavailable" : unlink( caller, to, input );
		if ( reason is not null )
		{
			CircuitRefuse.Send( caller, reason );
			return;
		}

		FirePostToolAction( ToolInput.Reload );
	}

	/// <summary>
	/// Tells the host this player's tool now watches <paramref name="target"/> (null: nothing), so
	/// it sends this player that component's readout. Rate limited on the host.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Watch( Component target )
	{
		CircuitHost.Hooks().Watch?.Invoke( Rpc.Caller, target as CircuitComponent );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();

		if ( !IsProxy ) CircuitWirePrefs.State().ToolsOut++;
	}

	protected override void OnDisabled()
	{
		if ( !IsProxy && CircuitWirePrefs.State().ToolsOut > 0 ) CircuitWirePrefs.State().ToolsOut--;
		if ( watcher.Watching is not null && !IsProxy ) Watch( null );
		watcher.Forget();

		base.OnDisabled();
	}
}
