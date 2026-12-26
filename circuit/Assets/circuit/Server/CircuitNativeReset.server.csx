/// <summary>Only commit resets that can finish synchronously. Sandbox disconnects stamped
/// wires in ManualLink.OnDestroy, which can run after replacement of the source.</summary>
public static class CircuitNativeReset
{
	const string Native = "circuit.refuse.native_links";
	const string Denied = "circuit.refuse.not_yours";

	static bool Editable( CircuitComponent part, Connection caller )
		=> part.IsValid() && !part.GameObject.IsDestroyed && !CircuitLimits.IsPendingTarget( part ) &&
			CircuitSystem.State().Live.Contains( part ) && CircuitServerAdapter.CanBuild( caller, part.GameObject );

	public static string Preflight( CircuitComponent part, Connection caller )
		=> Validate( part, caller, new CircuitNativeResetPairs() );

	static string Validate( CircuitComponent part, Connection caller, CircuitNativeResetPairs pairs )
	{
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty || !Editable( part, caller ) ) return Denied;
		if ( pairs.Inspect( part, caller ) is not null ) return Native;
		foreach ( var wire in part.Wires )
			if ( wire is null || !wire.IsLive || wire.Format < 1 || wire.Source is not CircuitComponent source ||
				!Editable( source, caller ) || !part.MayRewire( caller, wire.Input ) ||
				!CircuitWiring.ValidPath( wire.Route, part.Scene, caller ) ) return Denied;
		if ( CircuitSystem.State().Listeners.TryGetValue( part, out var targets ) )
			foreach ( var target in targets )
			{
				if ( !Editable( target, caller ) ) return Denied;
				foreach ( var wire in target.Wires )
					if ( wire is not null && wire.Source == part && (!wire.IsLive || wire.Format < 1 || !target.MayRewire( caller, wire.Input ) ||
						!CircuitWiring.ValidPath( wire.Route, part.Scene, caller )) ) return Denied;
			}
		return null;
	}

	// Length-prefixed fields keep arbitrary port names unambiguous. Use the host
	// listener index and saved rows, never the truncated WireEnds presentation.
	static void Field( List<string> fields, string value )
	{
		value ??= "";
		fields.Add( value.Length.ToString() + ":" + value );
	}

	static void Identity( List<string> fields, CircuitComponent part )
	{
		Field( fields, part.GameObject.Id.ToString() );
		Field( fields, part.Id.ToString() );
		Field( fields, part.Owner?.Id.ToString() );
		Field( fields, part.CatalogId );
		if ( part is CircuitChipComponent chip ) Field( fields, chip.PortSpec );
	}

	static void Row( List<string> fields, CircuitWire wire, CircuitComponent target, CircuitEditLoss loss )
	{
		var source = wire.Source as CircuitComponent;
		var output = source.Ports.FindOutput( wire.Output );
		var input = target.Ports.FindInput( wire.Input );
		if ( loss is not null && !loss.Add( source, output?.Id, target, input?.Id, false ) ) return;
		Field( fields, wire.ResetId.ToString() );
		Field( fields, wire.Combine.ToString() );
		Identity( fields, source );
		Field( fields, wire.Output );
		Field( fields, output?.Label );
		Identity( fields, target );
		Field( fields, wire.Input );
		Field( fields, input?.Label );
		Field( fields, wire.Link?.Id.ToString() );
		var route = wire.Route;
		if ( route is null ) { fields.Add( "-" ); return; }
		fields.Add( "+" );
		Field( fields, route.Paint.ToString() );
		Field( fields, route.Visible.ToString() );
		Field( fields, route.Width.ToString() );
		Field( fields, (route.Points?.Count ?? 0).ToString() );
		if ( route.Points is null ) return;
		foreach ( var bend in route.Points )
		{
			if ( bend is null ) { fields.Add( "-" ); continue; }
			Field( fields, bend.Anchor?.Id.ToString() );
			Field( fields, bend.Fixed.ToString() );
			Field( fields, bend.Offset.x.ToString() );
			Field( fields, bend.Offset.y.ToString() );
			Field( fields, bend.Offset.z.ToString() );
		}
	}

	public static string Signature( CircuitComponent part )
	{
		if ( !Networking.IsHost || !part.IsValid() || part.GameObject.IsDestroyed ) return null;
		var pairs = new CircuitNativeResetPairs();
		if ( pairs.Inspect( part, null ) is not null ) return null;
		return Snapshot( part, pairs );
	}

	// Edit has already authorized this exact caller and target. Keep the
	// inspection and snapshot adjacent without walking the contraption twice.
	public static string Preview( CircuitComponent part, Connection caller, out string signature, CircuitEditLoss loss = null )
	{
		signature = null;
		var pairs = new CircuitNativeResetPairs();
		var reason = Validate( part, caller, pairs );
		if ( reason is not null ) return reason;
		signature = Snapshot( part, pairs, loss );
		if ( loss is not null && loss.Refusal is not null ) return loss.Refusal;
		return signature is null ? Denied : null;
	}

	static string Snapshot( CircuitComponent part, CircuitNativeResetPairs pairs, CircuitEditLoss loss = null )
	{
		var fields = new List<string>();
		Identity( fields, part );
		fields.Add( "I" );
		foreach ( var port in part.Ports.Inputs ) Field( fields, port.Label );
		fields.Add( "O" );
		foreach ( var port in part.Ports.Outputs ) Field( fields, port.Label );
		fields.Add( "W" );
		foreach ( var wire in part.Wires )
		{
			if ( wire is null || !wire.IsLive || wire.Source is not CircuitComponent ) return null;
			Row( fields, wire, part, loss );
			if ( loss?.Refusal is not null ) return null;
		}
		if ( CircuitSystem.State().Listeners.TryGetValue( part, out var targets ) )
			foreach ( var target in targets )
			{
				if ( !target.IsValid() ) return null;
				foreach ( var wire in target.Wires )
				{
					if ( wire is null || wire.Source != part ) continue;
					// A self-wire already appeared as incoming. Preserve both signature entries.
					Row( fields, wire, target, target == part ? null : loss );
					if ( loss?.Refusal is not null ) return null;
				}
			}
		var native = pairs.Signature( loss );
		if ( native is null ) return null;
		Field( fields, native );
		return string.Join( "", fields );
	}

	public static string Commit( CircuitComponent part, Connection caller, string expectedSignature )
	{
		var pairs = new CircuitNativeResetPairs();
		var reason = Validate( part, caller, pairs );
		if ( reason is not null ) return reason;
		if ( string.IsNullOrEmpty( expectedSignature ) || Snapshot( part, pairs ) != expectedSignature )
			return "circuit.refuse.confirm_change";
		var refusal = pairs.Remove();
		if ( refusal is not null ) return refusal;
		CircuitDisconnect.All( part );
		return null;
	}
}
