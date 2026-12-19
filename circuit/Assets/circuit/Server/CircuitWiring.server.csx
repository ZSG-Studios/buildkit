//
// Host only. Makes and removes Circuit wires.
//

/// <summary>
/// Makes and removes Circuit wires on the host. A wire is a <see cref="CircuitWire"/> on the
/// target component plus a <see cref="ManualLink"/> pair joining the two objects, so the Duplicator
/// treats them as one contraption and removing the link (undo, remover) removes the wire.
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
	/// input, and delivers the output's current value. Returns the target-side link object for the
	/// undo entry; its <see cref="ManualLink.Body"/> is the source side. Both are disabled and not yet
	/// networked: the caller sets their owner, then enables and spawns them.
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

		var link = CreateLink( source, target );
		target.Wires.Add( new CircuitWire { Input = input.Id, Source = source, Output = output.Id, Link = link } );

		CircuitSystem.Listen( source, target );
		CircuitSystem.Recount( target );
		if ( target.Accept( input.Id, output.Value ) ) CircuitSystem.MarkDirty( target );
		CircuitSystem.Flush();

		return CircuitHostResult.Done( link );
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
	/// Takes a wire off its target, destroys its link pair and resets the input it fed.
	/// </summary>
	static void Remove( CircuitComponent target, CircuitWire wire )
	{
		target.Wires.Remove( wire );
		CircuitSystem.Recount( target );
		if ( wire.Link.IsValid() ) wire.Link.Destroy();

		if ( CircuitSystem.ResetInput( target, wire.Input ) ) CircuitSystem.MarkDirty( target );
	}

	/// <summary>
	/// Makes the link pair: one object under each root, each pointing at the other. Returns the
	/// target-side one. Like Sandbox's own link pairs, both start disabled and not networked: the
	/// tool sets their owner first (prop protection reads it from the first snapshot), then spawns them.
	/// </summary>
	static GameObject CreateLink( CircuitComponent source, CircuitComponent target )
	{
		var targetLink = new GameObject( target.GameObject.Root, false, "circuit_link" );
		var sourceLink = new GameObject( source.GameObject.Root, false, "circuit_link" );

		targetLink.AddComponent<ManualLink>().Body = sourceLink;
		sourceLink.AddComponent<ManualLink>().Body = targetLink;

		var beam = targetLink.AddComponent<CircuitWireBeam>();
		beam.From = source.GameObject;
		beam.To = target.GameObject;

		return targetLink;
	}
}
