using Sandbox.UI;

/// <summary>
/// Wires Circuit components together the way Wiremod players expect: click an output, click an
/// input, done — either end first. With the tool out, the part under the crosshair shows every
/// port as a labelled marker in its kind's signal colour (<see cref="CircuitPortPick"/> lays the
/// two rows out, <c>CircuitPortMarkers</c> draws them); ports that would take the other end of
/// the wire being made glow green, the rest dim. Aiming at a wired port lists where its wires go
/// (in the status line and the settings pane); right-click unwires that port in one click;
/// reload cancels a wire being made. The host still validates every wire as before.
/// </summary>
[Title( "#circuit.tool.wire.name" )]
[Icon( "cable" )]
[ClassName( "circuit_wire" )]
[Group( "#circuit.group" )]
public sealed class CircuitWireTool : ToolMode, ICustomSettingsSheet
{
	readonly List<CircuitPortMarker> markers = new();
	readonly List<CircuitPortMarker> pendingMarkers = new();
	readonly List<CircuitWireEnd> listingScratch = new();
	readonly CircuitWatcher watcher = new();
	CircuitComponent markerPart;
	CircuitComponent pendingPart;
	CircuitPort pendingPort;
	CircuitPortMarker pickedMarker;
	int undoGroup;

	/// <summary>
	/// Whether markers show their port's name (on), or only a coloured dot (off). Not [Hide]:
	/// Sandbox's Tools tab builds a tool's settings sheet only when the tool has a visible
	/// [Property] row or a [Button] method (ToolsTab.HasSettings), and this is the Wire tool's
	/// one — the pane replaces the property rows (ICustomSettingsSheet), so it still never shows
	/// as a row there. It persists like every tool property.
	/// </summary>
	[Property, Title( "#circuit.setting.port_names" )]
	public bool PortNames { get; set; } = true;

	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.tool.wire.description";

	/// <summary>
	/// The part under the crosshair, or null.
	/// </summary>
	public CircuitComponent Aimed => markerPart.IsValid() ? markerPart : null;

	/// <summary>
	/// The port under the crosshair, or null.
	/// </summary>
	public CircuitPort AimedPort => pickedMarker?.Port;

	/// <summary>
	/// The part a wire is being made from (whose port was clicked first), or null.
	/// </summary>
	public CircuitComponent PendingPart => pendingPart.IsValid() ? pendingPart : null;

	/// <summary>
	/// The port a wire is being made from, or null.
	/// </summary>
	public CircuitPort PendingPort => pendingPort;

	/// <summary>
	/// Whether a wire is being made (a port was clicked and waits for the other end).
	/// </summary>
	public bool Connecting => pendingPort is not null;

	/// <summary>
	/// Whether right-click would unwire the port under the crosshair now (it has wires).
	/// </summary>
	public bool UnwireReady => pickedMarker is not null && markerPart.IsValid() && CircuitWireEnds.Wired( markerPart.WireEnds, pickedMarker.Port.Id );

	/// <summary>
	/// The pane: the three steps of wiring with the current one marked, and the aimed part's
	/// ports with their kinds, wires and where those wires go.
	/// </summary>
	public void BuildSettingsSheet( Panel body )
	{
		body.AddChild( new CircuitWireToolSheet( this ) );
	}

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, () => PickHint( pendingPort is not null ), OnPrimary );
		RegisterAction( ToolInput.Secondary, () => UnwireHint( UnwireReady ), OnUnwire );
		RegisterAction( ToolInput.Reload, () => CancelHint( pendingPort is not null ), CancelWire );
	}

	/// <summary>
	/// The primary hint: what to click next, in short words.
	/// </summary>
	public static string PickHint( bool connecting ) => connecting ? "#circuit.hint.wire_other" : "#circuit.hint.wire_pick";

	/// <summary>
	/// The right-click hint, shown while the aimed port has wires to take off.
	/// </summary>
	public static string UnwireHint( bool wiredAimed ) => wiredAimed ? "#circuit.hint.unwire_port" : null;

	/// <summary>
	/// The reload hint, shown while a wire is being made: reload cancels it.
	/// </summary>
	public static string CancelHint( bool connecting ) => connecting ? "#circuit.hint.wire_cancel" : null;

	/// <summary>
	/// Where the aimed port's wires go, one line: "A ← gate.add/Out" for an input, "Out →
	/// lamp/A" for an output, ends joined with commas. The part name is its catalogue id (status
	/// text isn't translated); the settings pane resolves it to the part's name.
	/// </summary>
	public static string Listing( string ends, string portId, bool input, List<CircuitWireEnd> scratch )
	{
		CircuitWireEnds.Parse( ends, input, scratch );
		if ( scratch.Count == 0 ) return null;

		var text = "";
		for ( var i = 0; i < scratch.Count; i++ )
		{
			var end = scratch[i];
			var name = PartName( end.OtherId );
			var piece = input ? $"{end.Port} ← {name}/{end.OtherPort}" : $"{end.Port} → {name}/{end.OtherPort}";
			text = i == 0 ? piece : text + ", " + piece;
		}

		return text;
	}

	/// <summary>
	/// The other end's part as the listing names it: its catalogue id, or the object's name.
	/// </summary>
	public static string PartName( string objectId )
	{
		if ( !Guid.TryParse( objectId, out var id ) ) return "?";

		var go = CircuitWireRegistry.Find( id );
		if ( go is null || go.IsDestroyed ) return "?";

		var component = go.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
		if ( component.IsValid() && !string.IsNullOrEmpty( component.CatalogId ) ) return component.CatalogId;

		return go.Name;
	}

	/// <summary>
	/// Tracks the part under the crosshair (its markers are laid out once, then only moved),
	/// picks the marker under the crosshair, paints the markers, draws the wire being made, and
	/// marks the crosshair red unless a primary click would do something sensible.
	/// </summary>
	public override void OnControl()
	{
		var player = Player;
		if ( !player.IsValid() )
		{
			Aim( default );
			IsValidState = false;
			return;
		}

		// Use the public cursor and eye rays for floating markers. TraceSelect still
		// handles the toolgun's surface selection, including snapped points.
		var ray = !IsProxy && InspectCursor.IsOpen ? InspectCursor.Ray : player.EyeTransform.ForwardRay;
		var select = TraceSelect();
		AimAtPorts( select.IsValid() ? select.GameObject.GetComponentInParent<CircuitComponent>() : null, ray );

		if ( pendingPort is not null && !pendingPart.IsValid() ) ClearPending();

		PaintMarkers();

		var aim = pickedMarker?.Position ?? (select.IsValid() ? select.WorldPosition() : ray.Project( 128 ));
		if ( pendingPort is not null ) DebugOverlay.Line( PendingPosition(), aim, CircuitLook.Accent );

		var cancel = markerPart == pendingPart && pickedMarker is not null && pickedMarker.Port == pendingPort;
		IsValidState = pickedMarker is not null && (pendingPort is null || cancel || WouldConnect( pickedMarker.Port ));

		if ( watcher.Due( markerPart, Time.NowDouble ) ) Watch( watcher.Watching );

		base.OnControl();
	}

	/// <summary>
	/// Keep the part while the crosshair moves off its body to a floating port.
	/// A direct hit on another part always switches the selection.
	/// </summary>
	public void AimAtPorts( CircuitComponent hit, Ray ray )
	{
		if ( hit.IsValid() || !markerPart.IsValid() ) SetAimed( hit );
		else
		{
			SetAimed( markerPart );
			var offset = markerPart.WorldPosition - ray.Position;
			var along = Vector3.Dot( offset, ray.Forward );
			var gap = offset - ray.Forward * along;
			var radius = HalfExtent( markerPart ) + CircuitPortPick.RowLift + CircuitPortPick.RowHeight;
			foreach ( var marker in markers ) radius = Math.Max( radius, marker.Position.Distance( markerPart.WorldPosition ) );
			if ( along <= 0 || gap.Length > radius + CircuitPortPick.MinTolerance + along * CircuitPortPick.ToleranceSlope )
				SetAimed( null );
		}

		pickedMarker = CircuitPortPick.Pick( markers, ray );
	}

	/// <summary>
	/// Aims the tool at <paramref name="point"/> without a trace — what <see cref="OnControl"/>
	/// does each frame, for tests and the settings pane.
	/// </summary>
	public void Aim( SelectionPoint point )
	{
		SetAimed( point.IsValid() ? point.GameObject.GetComponentInParent<CircuitComponent>() : null );
		pickedMarker = null;
	}

	/// <summary>
	/// A primary click on a port: starts a wire from it, completes the wire into it (output first
	/// or input first, both work), or cancels when it is the port the wire started on. A second
	/// port that wouldn't make a valid connection is refused here, before anything is sent.
	/// Returns whether a wire was made.
	/// </summary>
	public bool PressPort( CircuitComponent part, CircuitPort port )
	{
		if ( !part.IsValid() || port is null ) return false;

		if ( pendingPort is null )
		{
			pendingPart = part;
			pendingPort = port;
			CircuitPortPick.Build( pendingPart.Ports, pendingMarkers );
			return false;
		}

		if ( part == pendingPart && port == pendingPort )
		{
			ClearPending();
			return false;
		}

		CircuitComponent source, target;
		string outputId, inputId;
		if ( pendingPort.IsInput && !port.IsInput )
		{
			source = part;
			outputId = port.Id;
			target = pendingPart;
			inputId = pendingPort.Id;
		}
		else if ( !pendingPort.IsInput && port.IsInput )
		{
			source = pendingPart;
			outputId = pendingPort.Id;
			target = part;
			inputId = port.Id;
		}
		else
		{
			// The same direction twice: the crosshair was already red over it.
			return false;
		}

		var output = source.Ports.FindOutput( outputId );
		var input = target.Ports.FindInput( inputId );
		if ( output is null || input is null ) return false;

		if ( !CircuitTypes.Compatible( output.Type, input.Type ) )
		{
			CircuitNotice.Show( "circuit.refuse.type_mismatch" );
			return false;
		}

		undoGroup++;
		Link( source, outputId, target, inputId, undoGroup );
		ClearPending();
		return true;
	}

	/// <summary>
	/// Drops a wire being made. Nothing was sent, so nothing needs undoing.
	/// </summary>
	public void CancelWire() => ClearPending();

	// The pending wire and its markers go together.
	void ClearPending()
	{
		pendingPart = null;
		pendingPort = null;
		pendingMarkers.Clear();
	}

	/// <summary>
	/// Whether <paramref name="port"/> would take the other end of the wire being made: the
	/// opposite direction and a kind the wire's output can feed.
	/// </summary>
	public bool WouldConnect( CircuitPort port )
	{
		if ( pendingPort is null || port is null ) return false;
		if ( port.IsInput == pendingPort.IsInput ) return false;

		var output = pendingPort.IsInput ? port : pendingPort;
		var input = pendingPort.IsInput ? pendingPort : port;
		return CircuitTypes.Compatible( output.Type, input.Type );
	}

	void SetAimed( CircuitComponent component )
	{
		var part = component.IsValid() ? component : null;
		if ( part == markerPart )
		{
			if ( part is not null ) CircuitPortPick.Place( markers, part.WorldPosition, part.WorldRotation, HalfExtent( part ) );
			return;
		}

		markerPart = part;
		CircuitPortPick.Build( part?.Ports, markers );
		if ( part is not null ) CircuitPortPick.Place( markers, part.WorldPosition, part.WorldRotation, HalfExtent( part ) );
	}

	void PaintMarkers()
	{
		if ( !markerPart.IsValid() ) return;

		var ends = markerPart.WireEnds ?? "";
		for ( var i = 0; i < markers.Count; i++ )
		{
			var marker = markers[i];
			marker.Wired = CircuitWireEnds.Wired( ends, marker.Port.Id );

			if ( pendingPort is null )
			{
				marker.Colour = CircuitPortPick.SignalColour( marker.Port.Type );
			}
			else if ( markerPart == pendingPart && marker.Port == pendingPort )
			{
				marker.Colour = CircuitLook.Accent;
			}
			else
			{
				marker.Colour = WouldConnect( marker.Port ) ? CircuitPortMarkers.Glow : CircuitPortMarkers.Dimmed;
			}
		}
	}

	// Where the wire being made starts: the port's marker position right now (its part may be
	// anywhere — the player looks at the other end while the wire follows both). The pending
	// markers were laid out when the wire started; Place only refreshes their positions.
	Vector3 PendingPosition()
	{
		if ( !pendingPart.IsValid() || pendingPort is null ) return Vector3.Zero;

		CircuitPortPick.Place( pendingMarkers, pendingPart.WorldPosition, pendingPart.WorldRotation, HalfExtent( pendingPart ) );
		for ( var i = 0; i < pendingMarkers.Count; i++ )
		{
			if ( pendingMarkers[i].Port == pendingPort ) return pendingMarkers[i].Position;
		}

		return pendingPart.WorldPosition;
	}

	// Marker rows sit above the rendered part, including non-box models.
	static float HalfExtent( CircuitComponent part )
	{
		var renderer = part.GameObject.Components.Get<ModelRenderer>();
		var height = renderer?.Model?.Bounds.Size.z ?? 50f;
		var extent = height * MathF.Abs( part.GameObject.WorldTransform.Scale.z ) * 0.5f;
		return float.IsFinite( extent ) && extent > 0 ? extent : 5f;
	}

	void OnPrimary()
	{
		if ( pickedMarker is null || !markerPart.IsValid() ) return;
		if ( PressPort( markerPart, pickedMarker.Port ) ) ShootEffects( TraceSelect() );
	}

	void OnUnwire()
	{
		if ( pickedMarker is null || !markerPart.IsValid() ) return;

		if ( pickedMarker.Port.IsInput ) Unlink( markerPart, pickedMarker.Port.Id );
		else Unwire( markerPart, pickedMarker.Port.Id );
	}

	/// <summary>
	/// The aimed part's live values and, under the crosshair, where its wires go.
	/// </summary>
	public override ToolStatus? Status
	{
		get
		{
			if ( !markerPart.IsValid() && pendingPort is null ) return null;

			var listing = markerPart.IsValid() && pickedMarker is not null
				? Listing( markerPart.WireEnds ?? "", pickedMarker.Port.Id, pickedMarker.Port.IsInput, listingScratch )
				: null;
			return new ToolStatus( listing, null, markerPart.IsValid() ? markerPart.Readout : null );
		}
	}

	/// <summary>
	/// Wires <c>source.output</c> into <c>target.input</c> on the host. A wire is data: the host
	/// records it on this click group's undo token and makes one only when the group had none, so
	/// one click's wires undo together and no object per wire is spawned.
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
	/// Removes the wire into <c>target.input</c> on the host (right-click on an input).
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Unlink( Component target, string input )
	{
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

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

		FirePostToolAction( ToolInput.Secondary );
	}

	/// <summary>
	/// Removes every wire leaving <c>source.output</c> on the host (right-click on an output):
	/// one click takes the whole port's wires off.
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Unwire( Component source, string output )
	{
		if ( !FireToolAction( ToolInput.Secondary ) ) return;

		var caller = Rpc.Caller;
		if ( source is not CircuitComponent from || !from.IsValid() )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.no_target" );
			return;
		}

		if ( !CanTarget( from.GameObject ) )
		{
			CircuitRefuse.Send( caller, "circuit.refuse.not_yours" );
			return;
		}

		var unwire = CircuitHost.Hooks().Unwire;
		var reason = unwire is null ? "circuit.refuse.unavailable" : unwire( caller, from, output );
		if ( reason is not null )
		{
			CircuitRefuse.Send( caller, reason );
			return;
		}

		FirePostToolAction( ToolInput.Secondary );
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
		ClearPending();
		SetAimed( null );

		base.OnDisabled();
	}
}
