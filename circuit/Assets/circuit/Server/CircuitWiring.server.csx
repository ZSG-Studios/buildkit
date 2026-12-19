//
// Host only. Makes and removes Circuit wires.
//

/// <summary>
/// Makes and removes Circuit wires on the host. A wire is data: a <see cref="CircuitWire"/> with
/// format 1 on the target component (no object per wire). What used to be per wire — the
/// ManualLink pair that joined the two contraptions and the beam — is now at most one shared,
/// sentinel-stamped pair per unordered root pair (<see cref="CircuitGrouping"/>), and the wire is
/// drawn by the client from the target's synced <c>WireSources</c>. A wire rides the caller's
/// <see cref="CircuitWireUndoToken"/> for that click group, so undo works exactly as before.
/// Ownership is checked by the tool (CanTarget on both ends) before it calls these.
/// </summary>
public static class CircuitWiring
{
	/// <summary>
	/// Why <c>source.output</c> can't feed <c>target.input</c>, or null when it can.
	/// </summary>
	public static string Check( CircuitComponent source, string outputId, CircuitComponent target, string inputId )
	{
		if ( !source.IsValid() || !target.IsValid() ) return "circuit.refuse.no_target";

		var output = source.Ports.FindOutput( outputId );
		var input = target.Ports.FindInput( inputId );
		if ( output is null || input is null ) return "circuit.refuse.no_port";
		if ( !CircuitTypes.Compatible( output.Type, input.Type ) ) return "circuit.refuse.type_mismatch";

		var replacing = target.WireInto( input.Id ) is not null;
		if ( !replacing && target.Wires.Count >= CircuitPolicy.Current().MaxWiresPerComponent ) return "circuit.refuse.too_many_wires";

		return null;
	}

	/// <summary>
	/// Wires <c>Source.Output</c> into <c>Target.Input</c>, replacing any wire already in that
	/// input, and delivers the output's current value. The wire is recorded on the caller's undo
	/// token for the request's click group (a new one when the group had none left), so the result
	/// carries that token for the tool to undo with — <see cref="CircuitHostResult.New"/> says
	/// whether it is a token made by this call. Also asks <see cref="CircuitGrouping"/> to join the
	/// two roots when nothing else already does.
	/// </summary>
	public static CircuitHostResult Link( CircuitLinkRequest request )
	{
		if ( request?.Caller is null ) return CircuitHostResult.Refuse( "circuit.refuse.unavailable" );

		var source = request.Source;
		var target = request.Target;
		var outputId = request.Output;
		var inputId = request.Input;

		var reason = Check( source, outputId, target, inputId );
		if ( reason is not null ) return CircuitHostResult.Refuse( reason );

		var output = source.Ports.FindOutput( outputId );
		var input = target.Ports.FindInput( inputId );

		var existing = target.WireInto( input.Id );
		if ( existing is not null ) Remove( target, existing );

		var undo = CircuitSystem.State().UndoTokens;
		var token = undo.TokenFor( request.Caller.Id, request.Group );
		var isNew = token is null;
		if ( isNew ) token = undo.Make( target.GameObject.Scene, request.Caller.Id, request.Group );

		target.Wires.Add( new CircuitWire { Input = input.Id, Source = source, Output = output.Id, Format = 1, Link = null } );
		token.Record( target, input.Id, source, output.Id );

		CircuitSystem.Listen( source, target );
		CircuitSystem.Recount( target );
		if ( target.Accept( input.Id, output.Value ) ) CircuitSystem.MarkDirty( target );

		// One contraption, the way the old per-wire pairs made it: a group pair when joints and
		// any existing pair fall short. Charged to the grouping lane (carried into its next window
		// from this RPC).
		CircuitGrouping.Ensure( source.GameObject.Root, target.GameObject.Root );
		CircuitSystem.Flush();

		return CircuitHostResult.Done( token.GameObject, isNew );
	}

	/// <summary>
	/// Removes the wire feeding <c>target.input</c> and resets the input. Returns null, or a refusal reason.
	/// </summary>
	public static string Unlink( Connection caller, CircuitComponent target, string inputId )
	{
		if ( caller is null ) return "circuit.refuse.unavailable";
		if ( !target.IsValid() ) return "circuit.refuse.no_target";

		var wire = target.WireInto( inputId );
		if ( wire is null ) return "circuit.refuse.no_wire";

		Remove( target, wire );
		CircuitSystem.Flush();
		return null;
	}

	/// <summary>
	/// Takes a wire off its target and asks <see cref="CircuitGrouping"/> to release the roots'
	/// pair when no live wire is left between them (released a few a step from the queue). Resets
	/// the input the wire fed. Called by unwiring, the chip's port re-declaration and the undo.
	/// </summary>
	public static void RemoveWire( CircuitComponent target, CircuitWire wire )
	{
		Remove( target, wire );
	}

	static void Remove( CircuitComponent target, CircuitWire wire )
	{
		var sourceRoot = wire.Source?.GameObject?.Root;

		target.Wires.Remove( wire );
		CircuitSystem.Recount( target );

		if ( sourceRoot is not null && target.GameObject is { } go ) CircuitGrouping.Release( sourceRoot, go.Root );

		if ( CircuitSystem.ResetInput( target, wire.Input ) ) CircuitSystem.MarkDirty( target );
	}
}
