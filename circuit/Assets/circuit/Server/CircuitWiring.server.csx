//
// Host only. Makes and removes Circuit wires.
//

/// <summary>
/// Makes and removes Circuit wires on the host. A wire is data: a <see cref="CircuitWire"/> with
/// format 1 on the target component (no object per wire). What used to be per wire — the
/// ManualLink pair that joined the two contraptions and the beam — is now at most one shared,
/// sentinel-stamped pair per unordered root pair (<see cref="CircuitGrouping"/>), and the wire is
/// drawn by the client from the target's synced <c>WirePaints</c> or <c>WireSources</c>. A wire rides the caller's
/// <see cref="CircuitWireUndoToken"/> for that click group, so undo works exactly as before.
/// Recheck affected endpoints and route anchors after the tool checks CanTarget.
/// </summary>
public static class CircuitWiring
{
	/// <summary>
	/// Why <c>source.output</c> can't feed <c>target.input</c>, or null when it can.
	/// </summary>
	public static string Check( CircuitComponent source, string outputId, CircuitComponent target, string inputId )
		=> CheckPorts( source, outputId, target, inputId, false );

	static string CheckPorts( CircuitComponent source, string outputId, CircuitComponent target, string inputId, bool transfer )
	{
		if ( !source.IsValid() || !target.IsValid() ) return "circuit.refuse.no_target";

		var output = source.Ports.FindOutput( outputId );
		var input = target.Ports.FindInput( inputId );
		if ( output is null || input is null ) return "circuit.refuse.no_port";
		if ( !CircuitPort.Compatible( output, input ) ) return "circuit.refuse.type_mismatch";
		if ( output.Auto && (source is not CircuitSelector from || !from.CanBind( input.Type )) )
			return "circuit.refuse.type_mismatch";
		if ( input.Auto && (target is not CircuitSelector to || !to.CanBind( output.Type )) )
			return "circuit.refuse.type_mismatch";

		var replacing = transfer || target.WireInto( input.Id ) is not null;
		if ( !replacing && target.Wires.Count >= CircuitPolicy.Current().MaxWiresPerComponent ) return "circuit.refuse.too_many_wires";

		return null;
	}

	const string Stale = "circuit.refuse.stale_preview";
	const string Multiple = "circuit.refuse.multiple";
	const string Mode = "circuit.refuse.combine";
	const string Duplicate = "circuit.refuse.duplicate_wire";

	static bool Same( string a, string b ) => string.Equals( a, b, StringComparison.OrdinalIgnoreCase );

	static CircuitWire Original( CircuitRewireRequest request )
	{
		var exact = request.OriginalSource is not null || request.OriginalOutput is not null;
		if ( exact && (!request.OriginalSource.IsValid() || string.IsNullOrEmpty( request.OriginalOutput )) ) return null;
		CircuitWire found = null;
		foreach ( var wire in request.OriginalTarget.Wires )
		{
			if ( wire is null || !Same( wire.Input, request.OriginalInput ) ) continue;
			if ( exact && (wire.Source != request.OriginalSource || !Same( wire.Output, request.OriginalOutput )) ) continue;
			if ( found is not null ) return null;
			found = wire;
		}
		return found;
	}

	static bool HasSibling( CircuitComponent part, CircuitWire wire )
	{
		foreach ( var other in part.Wires )
			if ( other is not null && other != wire && Same( other.Input, wire.Input ) ) return true;
		return false;
	}

	static bool EditableEnd( CircuitComponent part, Scene scene, Connection caller, bool displaced = false )
	{
		if ( !part.IsValid() || (!displaced && !part.Active) || part.Scene != scene || part.GameObject.IsDestroyed ||
			CircuitLimits.IsPendingTarget( part ) ) return false;
		var go = part.GameObject;
		return !go.Root.Tags.Has( "player" ) && !go.GetComponentInParent<Player>().IsValid() &&
			CircuitServerAdapter.CanBuild( caller, go );
	}

	public static bool ValidPath( CircuitRoute path, Scene scene, Connection caller )
		=> ValidPath( path, scene, caller, false );

	static bool ValidPath( CircuitRoute path, Scene scene, Connection caller, bool removing )
	{
		if ( path is null ) return true;
		if ( path.Paint < 0 || path.Paint > 9 || !float.IsFinite( path.Width ) || path.Width < 0.05f ||
			path.Width > 0.8f || path.Points is null || path.Points.Count > 16 ) return false;
		foreach ( var bend in path.Points )
		{
			if ( bend is null || !CircuitPlacement.IsFinite( bend.Offset ) || bend.Offset.Length > 65536f ) return false;
			var go = bend.Anchor;
			if ( bend.Fixed )
			{
				if ( go is not null ) return false;
				continue;
			}
			// A deleted support is already bypassed by CircuitBend.Resolve. Never install it again.
			if ( removing && go is not null && (!go.IsValid() || go.IsDestroyed) ) continue;
			if ( !go.IsValid() || go.IsDestroyed || !go.Active || go.Scene != scene || CircuitLimits.IsPendingRoot( go ) ||
				go.Root.Tags.Has( "player" ) || go.GetComponentInParent<Player>().IsValid() ||
				!CircuitServerAdapter.CanBuild( caller, go ) || !CircuitPlacement.IsFinite( go.WorldTransform.PointToWorld( bend.Offset ) ) )
				return false;
		}
		return true;
	}

	// Restored inputs can still be waiting for a disabled source. Check its rights before displacement.
	public static bool CanRemove( Connection caller, CircuitComponent target, CircuitWire wire, bool replacing = false )
	{
		if ( caller is null || !target.IsValid() || wire?.Source is not CircuitComponent source ||
			!EditableEnd( target, target.Scene, caller ) ) return false;
		// Undo also checks a detached wire it intends to restore. That route must still be fully valid.
		var attached = target.Wires.Contains( wire );
		if ( !EditableEnd( source, target.Scene, caller, replacing && attached ) ||
			!ValidPath( wire.Route, target.Scene, caller, attached ) ) return false;
		// Admission already checks each retained contributor separately. Removal and undo
		// must also authorize the group that will supply the newly reduced value.
		return replacing || !attached || wire.Combine == 0 || CanRetain( caller, target, wire );
	}

	static bool CanRetain( Connection caller, CircuitComponent target, CircuitWire removed )
	{
		foreach ( var sibling in target.Wires )
		{
			if ( sibling is null || sibling == removed || !Same( sibling.Input, removed.Input ) ) continue;
			if ( removed.Combine == 0 || sibling.Combine != removed.Combine ||
				CircuitAggregate.Reading( target, sibling ) is null || !CanRemove( caller, target, sibling, true ) ) return false;
		}
		return true;
	}

	static CircuitRoute CopyPath( CircuitRoute path )
	{
		if ( path is null ) return null;
		var copy = new CircuitRoute { Paint = path.Paint, Width = path.Width, Visible = path.Visible };
		foreach ( var bend in path.Points )
			copy.Points.Add( new CircuitBend { Fixed = bend.Fixed, Anchor = bend.Anchor, Offset = bend.Offset } );
		return copy;
	}

	// Shape omits paint-only wires. Include their paint and width as well.
	static string RouteKey( CircuitRoute path )
	{
		var width = path?.Width ?? 0.2f;
		return (path?.Paint ?? 0) + "/" + width.ToString( "R", System.Globalization.CultureInfo.InvariantCulture ) +
			"/" + CircuitWireTool.Shape( path );
	}

	// Both directions (apply and undo) are admitted in full before removing anything.
	static string AdmitEdit( Connection caller, CircuitComponent origin, CircuitWire old, CircuitComponent source,
		string output, CircuitComponent target, string input, CircuitRoute path, List<CircuitWire> priorSiblings = null )
	{
		if ( caller is null || !origin.IsValid() || old is null || !old.IsLive || old.Source is not CircuitComponent prior ||
			!origin.Wires.Contains( old ) || origin.Scene != Game.ActiveScene ) return Stale;
		var scene = origin.Scene;
		if ( !EditableEnd( origin, scene, caller ) || !EditableEnd( prior, scene, caller ) ||
			!EditableEnd( target, scene, caller ) || !EditableEnd( source, scene, caller ) ) return "circuit.refuse.not_yours";
		if ( origin.Wires.Count > CircuitWireEnds.Max || target.Wires.Count > CircuitWireEnds.Max ||
			origin.Wires.Count( w => w is not null && w.Source == prior && Same( w.Output, old.Output ) && Same( w.Input, old.Input ) ) != 1 ||
			origin.Ports.FindInput( old.Input ) is null || prior.Ports.FindOutput( old.Output ) is null ) return Stale;
		if ( !ValidPath( old.Route, scene, caller ) || !ValidPath( path, scene, caller ) ) return Stale;
		var sameTarget = origin == target;
		var reason = CheckPorts( source, output, target, input, sameTarget );
		if ( reason is not null ) return reason;
		var port = target.Ports.FindInput( input );
		if ( !CircuitCombine.Valid( old.Combine, port ) ) return Mode;
		// Moving away also changes the old input's reduction. Check its remaining
		// contributors just as we do for a source change on the same input.
		if ( (!sameTarget || !Same( old.Input, port.Id )) && !CanRetain( caller, origin, old ) )
			return "circuit.refuse.not_yours";
		foreach ( var occupant in target.Wires )
		{
			if ( occupant is null || occupant == old || !Same( occupant.Input, port.Id ) ) continue;
			if ( old.Combine == 0 || occupant.Combine != old.Combine ||
				((!sameTarget || !Same( old.Input, port.Id )) && priorSiblings?.Contains( occupant ) != true) ) return Stale;
			if ( occupant.Source == source && Same( occupant.Output, output ) ) return Duplicate;
			if ( CircuitAggregate.Reading( target, occupant ) is null ) return Stale;
			if ( !CanRemove( caller, target, occupant, true ) ) return "circuit.refuse.not_yours";
		}
		if ( !sameTarget )
		{
			if ( target.Wires.Count >= CircuitWireEnds.Max ) return "circuit.refuse.wire_limit";
			var max = CircuitPolicy.Current().MaxWiresPerPlayer;
			var owner = target.Owner;
			if ( max > 0 && owner is not null && origin.Owner?.Id != owner.Id && CircuitSystem.WiresOf( owner.Id ) >= max )
				return "circuit.refuse.wire_limit";
		}
		return null;
	}

	public static CircuitHostResult Rewire( CircuitRewireRequest request )
	{
		if ( !Networking.IsHost || request?.Caller is null ) return CircuitHostResult.Refuse( "circuit.refuse.unavailable" );
		var caller = request.Caller;
		var origin = request.OriginalTarget;
		var target = request.Target;
		var source = request.Source;
		if ( !origin.IsValid() || !target.IsValid() || !source.IsValid() ||
			request.Snapshot != CircuitCableView.Snapshot( origin ) ||
			(target != origin && request.TargetSnapshot != CircuitCableView.Snapshot( target )) )
			return CircuitHostResult.Refuse( Stale );
		var old = Original( request );
		var issue = AdmitEdit( caller, origin, old, source, request.Output, target, request.Input, request.Path );
		if ( issue is not null ) return CircuitHostResult.Refuse( issue );
		if ( request.OriginalPaint != (old.Route?.Paint ?? 0) || request.Shape != CircuitWireTool.Shape( old.Route ) )
			return CircuitHostResult.Refuse( Stale );

		var input = target.Ports.FindInput( request.Input ).Id;
		var output = source.Ports.FindOutput( request.Output ).Id;
		var priorKey = RouteKey( old.Route );
		var appliedKey = RouteKey( request.Path );
		if ( origin == target && old.Source == source && old.Input == input && old.Output == output && priorKey == appliedKey )
			return CircuitHostResult.Refuse( Stale );
		var reason = CircuitLimits.CheckLink( caller );
		if ( reason is not null ) return CircuitHostResult.Refuse( reason );

		var replacement = new CircuitWire { Format = 1, Combine = old.Combine, Source = source, Input = input, Output = output, Route = CopyPath( request.Path ) };
		var token = CircuitSystem.State().UndoTokens.Make( origin.Scene, caller.Id, request.Group );
		var previous = new CircuitWire { Format = 1, Combine = old.Combine, Source = old.Source, Input = old.Input, Output = old.Output, Route = old.Route };
		var applied = Swap( origin, old, target, replacement );
		token.Remember( target, applied );
		var record = token.Records[0];
		record.PreviousTarget = origin;
		// Endpoint swaps retire the original instance. Reuse it on undo so an earlier
		// promotion token still recognizes the exact restored driver.
		record.Previous = applied == old ? previous : old;
		if ( old.Combine != 0 && (origin != target || !Same( old.Input, input )) )
			record.PriorSiblings = origin.Wires.Where( w => w is not null && Same( w.Input, old.Input ) ).ToList();
		record.PreviousKey = priorKey;
		record.AppliedRoute = applied.Route;
		record.AppliedKey = appliedKey;
		CircuitSystem.Flush();
		return CircuitHostResult.Done( token.GameObject, true );
	}

	public static bool UndoRewire( CircuitWireRecord record, Connection caller )
	{
		var restore = record.Previous;
		if ( restore is null || restore.Source is not CircuitComponent source ||
			AdmitEdit( caller, record.Target, record.Wire, source, restore.Output, record.PreviousTarget, restore.Input, restore.Route, record.PriorSiblings ) is not null ||
			RouteKey( record.Wire.Route ) != record.AppliedKey || RouteKey( restore.Route ) != record.PreviousKey ) return false;
		Swap( record.Target, record.Wire, record.PreviousTarget, restore );
		return true;
	}

	static CircuitWire Swap( CircuitComponent origin, CircuitWire old, CircuitComponent target, CircuitWire next )
	{
		var prior = (CircuitComponent)old.Source;
		var source = (CircuitComponent)next.Source;
		var sameInput = origin == target && old.Input == next.Input;
		var samePair = prior.GameObject.Root == source.GameObject.Root && origin.GameObject.Root == target.GameObject.Root;
		var wasCustom = old.Route?.Custom == true;
		var state = CircuitSystem.State();
		var flushing = state.Flushing;
		state.Flushing = true;
		try
		{
			// Keep the signal object (including pending edge samples) for a visual-only edit.
			if ( sameInput && source == prior && old.Output == next.Output )
			{
				old.Route = next.Route;
				origin.WireRevision++;
				CircuitSystem.Recount( origin );
				if ( wasCustom || old.Route?.Custom == true ) SyncPaths( origin );
				return old;
			}

			BindSelection( source, next.Output, target, next.Input );
			if ( origin == target ) origin.Wires[origin.Wires.IndexOf( old )] = next;
			else
			{
				origin.Wires.Remove( old );
				target.Wires.Add( next );
				target.WireRevision++;
			}
			origin.WireRevision++;
			if ( target is CircuitMultiGate gate ) gate.Connected( next.Input );
			CircuitSystem.Listen( source, target );
			CircuitSystem.Recount( origin );
			if ( target != origin ) CircuitSystem.Recount( target );
			if ( !sameInput )
			{
				ResetSelection( origin );
				if ( CircuitSystem.RefreshInput( origin, old.Input ) || origin is CircuitLamp || origin is CircuitSoundEmitter ||
					origin is CircuitWirelessRadio ) CircuitSystem.MarkDirty( origin );
			}
			if ( prior != source ) ResetSelection( prior );
			// Never publish an intervening default level on a retained input.
			if ( CircuitSystem.RefreshInput( target, next.Input ) || target is CircuitWirelessRadio ||
				target is CircuitLamp || target is CircuitSoundEmitter ) CircuitSystem.MarkDirty( target );
			if ( !samePair )
			{
				CircuitGrouping.Release( prior.GameObject.Root, origin.GameObject.Root );
				CircuitGrouping.Ensure( source.GameObject.Root, target.GameObject.Root );
			}
			if ( wasCustom ) SyncPaths( origin );
			if ( next.Route?.Custom == true && (!wasCustom || target != origin) ) SyncPaths( target );
			return next;
		}
		finally { state.Flushing = flushing; }
	}

	/// <summary>Admit every selected input before making a single grouped edit.</summary>
	public static CircuitHostResult Batch( CircuitLinkRequest request )
	{
		if ( request?.Caller is null ) return CircuitHostResult.Refuse( "circuit.refuse.unavailable" );
		var from = request.Source;
		if ( request.Combine != 0 ) return CircuitHostResult.Refuse( Mode );
		var rows = request.Batches;
		if ( !from.IsValid() || !from.Active || from.GameObject.IsDestroyed || CircuitLimits.IsPendingTarget( from ) ||
			request.WirePaint < 0 || request.WirePaint > 9 ) return CircuitHostResult.Refuse( "circuit.refuse.stale_preview" );
		if ( rows is null ) rows = new[] { request };
		else if ( rows.Length < 1 || rows.Length > 4 || request.Target is not null || request.Inputs is not null ||
			request.Preview is not null || request.Input is not null || request.Output is not null || request.Path is not null )
			return CircuitHostResult.Refuse( "circuit.refuse.stale_preview" );
		if ( !CircuitServerAdapter.CanBuild( request.Caller, from.GameObject ) )
			return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );

		var policy = CircuitPolicy.Current();
		var targets = new HashSet<GameObject>();
		var links = new List<CircuitLinkRequest>();
		var additions = new Dictionary<Guid, int>();
		var total = 0;
		foreach ( var row in rows )
		{
			if ( row is null || row.Combine != 0 || row.Batches is not null || row.Inputs is null ||
				row.Inputs.Length < 1 || row.Inputs.Length > 64 - links.Count ||
				(request.Batches is not null && (row.Source is not null || row.Caller is not null || row.Group != 0 ||
					row.WirePaint != 0 || row.Input is not null || row.Output is not null || row.Path is not null)) )
				return CircuitHostResult.Refuse( "circuit.refuse.stale_preview" );

			var to = row.Target;
			if ( !to.IsValid() || !to.Active || from == to || from.Scene != to.Scene || to.GameObject.IsDestroyed ||
				CircuitLimits.IsPendingTarget( to ) || to.Wires.Count > CircuitWireEnds.Max || !targets.Add( to.GameObject ) )
				return CircuitHostResult.Refuse( "circuit.refuse.stale_preview" );
			if ( !CircuitServerAdapter.CanBuild( request.Caller, to.GameObject ) )
				return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );

			var preview = new CircuitBatch { Source = from };
			preview.Preview( to, true );
			if ( preview.Ends != row.Preview ) return CircuitHostResult.Refuse( "circuit.refuse.stale_preview" );

			var names = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			var extra = 0;
			foreach ( var id in row.Inputs )
			{
				if ( string.IsNullOrEmpty( id ) || !names.Add( id ) ) return CircuitHostResult.Refuse( "circuit.refuse.no_port" );
				var input = to.Ports.FindInput( id );
				var output = CircuitBatch.Match( from, input );
				if ( output is null ) return CircuitHostResult.Refuse( "circuit.refuse.no_port" );
				var issue = Check( from, output.Id, to, input.Id );
				if ( issue is not null ) return CircuitHostResult.Refuse( issue );
				var previous = to.WireInto( input.Id );
				if ( previous is not null && (previous.Combine != 0 || HasSibling( to, previous )) ) return CircuitHostResult.Refuse( Multiple );
				if ( previous is null ) extra++;
				else if ( !previous.IsLive || previous.Source is not CircuitComponent prior || !prior.Active ||
					prior.Scene != to.Scene || CircuitLimits.IsPendingTarget( prior ) ||
					!CircuitServerAdapter.CanBuild( request.Caller, prior.GameObject ) || !ValidPath( previous.Route, to.Scene, request.Caller ) )
					return CircuitHostResult.Refuse( "circuit.refuse.stale_preview" );
				links.Add( new CircuitLinkRequest { Source = from, Output = output.Id, Target = to, Input = input.Id,
					Caller = request.Caller, Group = request.Group, WirePaint = request.WirePaint } );
			}
			if ( to.Wires.Count + extra > policy.MaxWiresPerComponent || to.Wires.Count + extra > CircuitWireEnds.Max )
				return CircuitHostResult.Refuse( "circuit.refuse.wire_limit" );
			total += extra;
			var owner = to.Owner;
			if ( extra > 0 && policy.MaxWiresPerPlayer > 0 && owner is not null && owner.Id != request.Caller.Id )
			{
				additions.TryGetValue( owner.Id, out var count );
				additions[owner.Id] = count + extra;
			}
		}
		if ( policy.MaxWiresPerPlayer > 0 )
		{
			if ( CircuitLimits.Wires( request.Caller ) + total > policy.MaxWiresPerPlayer )
				return CircuitHostResult.Refuse( "circuit.refuse.wire_limit" );
			foreach ( var entry in additions )
				if ( CircuitSystem.WiresOf( entry.Key ) + entry.Value > policy.MaxWiresPerPlayer )
					return CircuitHostResult.Refuse( "circuit.refuse.wire_limit" );
		}

		// Fits tests liveCount < limit. Lower its limit by N-1 to reserve room for
		// all N charges without consuming a prefix on a rate refusal. Zero is unlimited.
		var rate = policy.LinksPerSecond;
		if ( rate > 0 && (links.Count > rate ||
			!CircuitLimits.Links().Fits( request.Caller.Id, Time.NowDouble, rate - links.Count + 1 )) )
			return CircuitHostResult.Refuse( "circuit.refuse.too_fast" );
		foreach ( var link in links )
		{
			var issue = CircuitLimits.CheckLink( request.Caller );
			if ( issue is not null ) return CircuitHostResult.Refuse( issue );
		}

		var state = CircuitSystem.State();
		var token = state.UndoTokens.Make( from.Scene, request.Caller.Id, request.Group );
		var flushing = state.Flushing;
		state.Flushing = true;
		try
		{
			foreach ( var link in links ) Commit( link, token, true );
			// A displaced selector can receive data from a later row. Reconcile
			// its binding only after the complete consumer set is in place.
			foreach ( var record in token.Records )
				if ( record.Previous?.Source is CircuitSelector old && old != from && old.IsValid() )
					ResetSelection( old );
		}
		finally { state.Flushing = flushing; }
		CircuitSystem.Flush();
		return CircuitHostResult.Done( token.GameObject, true );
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

		// Validate before replacing a working input, allocating an undo token or publishing.
		var paint = request.WirePaint;
		if ( paint < 0 || paint > 9 ) return CircuitHostResult.Refuse( "circuit.refuse.paint" );
		if ( source.GameObject.Scene != target.GameObject.Scene || source.GameObject.IsDestroyed || target.GameObject.IsDestroyed )
			return CircuitHostResult.Refuse( "circuit.refuse.no_target" );

		var port = target.Ports.FindInput( inputId );
		var previous = target.WireInto( port.Id );
		if ( !CircuitCombine.Valid( request.Combine, port ) ) return CircuitHostResult.Refuse( Mode );
		if ( request.Combine == 0 )
		{
			if ( previous is not null && (previous.Combine != 0 || HasSibling( target, previous )) )
				return CircuitHostResult.Refuse( Multiple );
		}
		else
		{
			var output = source.Ports.FindOutput( outputId );
			foreach ( var sibling in target.Wires )
			{
				if ( sibling is null || !Same( sibling.Input, port.Id ) ) continue;
				if ( sibling.Source == source && Same( sibling.Output, output.Id ) ) return CircuitHostResult.Refuse( Duplicate );
				if ( sibling.Combine != request.Combine && !(sibling.Combine == 0 && !HasSibling( target, sibling )) )
					return CircuitHostResult.Refuse( Mode );
				if ( CircuitAggregate.Reading( target, sibling ) is null ) return CircuitHostResult.Refuse( Stale );
				if ( !CanRemove( request.Caller, target, sibling, true ) ) return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );
			}
			if ( target.Wires.Count >= CircuitPolicy.Current().MaxWiresPerComponent )
				return CircuitHostResult.Refuse( "circuit.refuse.too_many_wires" );
			if ( target.Wires.Count >= CircuitWireEnds.Max || CircuitLimits.Full( request.Caller, target ) )
				return CircuitHostResult.Refuse( "circuit.refuse.wire_limit" );
		}
		if ( !EditableEnd( source, target.Scene, request.Caller ) || !EditableEnd( target, target.Scene, request.Caller ) ||
			!ValidPath( request.Path, target.Scene, request.Caller ) ||
			(request.Combine == 0 && previous is not null && !CanRemove( request.Caller, target, previous, true )) )
			return CircuitHostResult.Refuse( "circuit.refuse.not_yours" );

		var undo = CircuitSystem.State().UndoTokens;
		var token = undo.TokenFor( request.Caller.Id, request.Group );
		var isNew = token is null || (token.Records.Count > 0 && token.Records[0].AppliedKey is not null);
		if ( isNew ) token = undo.Make( target.GameObject.Scene, request.Caller.Id, request.Group );

		Commit( request, token, false );
		CircuitSystem.Flush();
		return CircuitHostResult.Done( token.GameObject, isNew );
	}

	// Admission and rate checks are complete. Do not run a second fallible admission
	// pass between writes in the same batch.
	static void Commit( CircuitLinkRequest request, CircuitWireUndoToken token, bool batch )
	{
		var source = request.Source;
		var target = request.Target;
		var output = source.Ports.FindOutput( request.Output );
		var input = target.Ports.FindInput( request.Input );
		var paint = request.WirePaint;
		if ( output.Auto || input.Auto ) BindSelection( source, output.Id, target, input.Id );
		var existing = target.WireInto( input.Id );
		var previous = batch && existing is not null ? new CircuitWire { Source = existing.Source, Input = existing.Input,
			Output = existing.Output, Format = 1, Route = existing.Route } : null;
		var promote = request.Combine != 0 && existing is not null && existing.Combine == 0;
		if ( promote ) existing.Combine = request.Combine;
		if ( existing is not null && request.Combine == 0 )
		{
			var earlier = existing.Source as CircuitSelector;
			Remove( target, existing, true );
			if ( !batch && earlier.IsValid() && earlier != source ) ResetSelection( earlier );
		}

		var wire = new CircuitWire { Combine = request.Combine, Input = input.Id, Source = source, Output = output.Id, Format = 1, Link = null, Route = request.Path ?? (paint == 0 ? null : new CircuitRoute { Paint = paint }) };
		target.Wires.Add( wire );
		if ( target is CircuitMultiGate multi ) multi.Connected( input.Id );
		token.Remember( target, wire );
		if ( promote ) token.Records[token.Records.Count - 1].Promoted = existing;
		if ( batch )
		{
			var record = token.Records[token.Records.Count - 1];
			record.Previous = previous;
			record.Batch = true;
			record.AppliedRoute = wire.Route;
			record.AppliedPaint = paint;
		}
		target.WireRevision++;
		if ( wire.Route?.Custom == true ) SyncPaths( target );

		CircuitSystem.Listen( source, target );
		CircuitSystem.Recount( target );
		var changed = request.Combine == 0 ? target.Accept( input.Id, output.Value ) : CircuitSystem.RefreshInput( target, input.Id );
		if ( changed || target is CircuitWirelessRadio || target is CircuitLamp || target is CircuitSoundEmitter ) CircuitSystem.MarkDirty( target );

		// One contraption, the way the old per-wire pairs made it: a group pair when joints and
		// any existing pair fall short. Charged to the grouping lane (carried into its next window
		// from this RPC).
		CircuitGrouping.Ensure( source.GameObject.Root, target.GameObject.Root );
	}

	/// <summary>Disconnect only the named pair from the reviewed input snapshot.</summary>
	public static string UnlinkExact( CircuitRewireRequest request )
	{
		if ( !Networking.IsHost || request?.Caller is null ) return "circuit.refuse.unavailable";
		var target = request.OriginalTarget;
		if ( !target.IsValid() || target.Scene != Game.ActiveScene || !request.OriginalSource.IsValid() ||
			request.Snapshot != CircuitCableView.Snapshot( target ) ) return Stale;
		var wire = Original( request );
		if ( wire is null ) return Stale;
		if ( !CanRemove( request.Caller, target, wire ) ) return "circuit.refuse.not_yours";
		var issue = CircuitLimits.CheckLink( request.Caller );
		if ( issue is not null ) return issue;
		Remove( target, wire );
		CircuitSystem.Flush();
		return null;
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
		if ( HasSibling( target, wire ) ) return Multiple;

		if ( !CanRemove( caller, target, wire ) ) return "circuit.refuse.not_yours";
		Remove( target, wire );
		CircuitSystem.Flush();
		return null;
	}

	/// <summary>
	/// Takes a wire off its target and asks <see cref="CircuitGrouping"/> to release the roots'
	/// pair when no live wire is left between them (released a few a step from the queue). Resets
	/// the input the wire fed. Called by unwiring, the chip's port re-declaration and the undo.
	/// </summary>
	public static void SyncPaths( CircuitComponent target )
	{
		var view = target.GameObject.GetComponent<CircuitCableView>( true );
		if ( !view.IsValid() ) view = target.GameObject.AddComponent<CircuitCableView>();
		view.Rebuild( target );
	}

	public static void RemoveWire( CircuitComponent target, CircuitWire wire )
	{
		Remove( target, wire );
	}

	// Call after Check succeeds, including when restoring a previous batch wire.
	public static void BindSelection( CircuitComponent source, string outputId, CircuitComponent target, string inputId )
	{
		var output = source.Ports.FindOutput( outputId );
		var input = target.Ports.FindInput( inputId );
		if ( output.Auto && source is CircuitSelector from ) from.Bind( input.Type );
		if ( input.Auto && target is CircuitSelector to ) to.Bind( output.Type );
	}

	public static void ResetSelection( CircuitComponent component )
	{
		if ( component is not CircuitSelector gate || gate.Binding == 0 ) return;
		foreach ( var input in gate.Wires )
			if ( input is not null && input.IsLive && input.Input != "Condition" && input.Input != "Index" ) return;
		if ( CircuitSystem.State().Listeners.TryGetValue( gate, out var consumers ) )
			foreach ( var item in consumers )
				if ( item.IsValid() && !item.GameObject.IsDestroyed && item.Wires.Any( w => w is not null && w.Source == gate && w.IsLive ) ) return;
		if ( gate.HasNativeData() ) return;
		gate.Binding = 0;
		gate.UpdateTypes( gate.Ports );
	}

	static void Remove( CircuitComponent target, CircuitWire wire, bool replacing = false )
	{
		var sourceRoot = wire.Source?.GameObject?.Root;

		target.Wires.Remove( wire );
		target.WireRevision++;
		if ( !replacing ) ResetSelection( target );
		if ( wire.Source is CircuitSelector old && old.IsValid() && !replacing ) ResetSelection( old );
		if ( wire.Route?.Custom == true ) SyncPaths( target );
		wire.Route = null;
		CircuitSystem.Recount( target );

		if ( sourceRoot is not null && target.GameObject is { } go ) CircuitGrouping.Release( sourceRoot, go.Root );

		if ( CircuitSystem.RefreshInput( target, wire.Input ) || target is CircuitLamp || target is CircuitSoundEmitter || target is CircuitWirelessRadio ) CircuitSystem.MarkDirty( target );
	}
}
