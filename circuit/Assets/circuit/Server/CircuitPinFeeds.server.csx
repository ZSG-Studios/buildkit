/// <summary>
/// Which parts set a PIN, straight or through other parts, so that only their owner changes them. Marked again
/// only after wires changed, walking back from every keypad once, with each part taken once so loops end.
/// </summary>
public static class CircuitPinFeeds
{
	/// <summary>A part's wires may have changed.</summary>
	public static void Changed( CircuitComponent part )
	{
		var key = string.Join( ";", part.Wires.Select( x => x is null ? "" : $"{x.Input}:{(x.Source as CircuitComponent)?.Id}" ) );
		if ( key == part.PinWireKey ) return;
		part.PinWireKey = key;
		Touch( part );

		if ( part is not (CircuitKeypad or CircuitDoorDevice) ) return;
		var wired = part.IsWired( "PIN" );
		// A wired PIN replaces the typed one for good: cutting the wire leaves no PIN, not the old one.
		if ( wired && !part.PinWired )
		{
			if ( part is CircuitKeypad pad ) CircuitKeypadHost.Hooks().Forget( pad );
			else CircuitDoorAccess.Hooks().Release( part );
		}
		part.PinWired = wired;
	}

	/// <summary>Marks are out of date only when a keypad's or a marked part's wires change: no other change can
	/// alter what feeds a PIN, so nothing is walked for one.</summary>
	public static void Touch( CircuitComponent part )
	{
		if ( part.FeedsPin || part is CircuitKeypad or CircuitDoorDevice ) CircuitSystem.State().PinStale = true;
	}

	/// <summary>Remembers that <paramref name="part"/> has an owner. The host asks wherever it reads one.</summary>
	public static bool Note( CircuitComponent part, Connection owner )
	{
		if ( owner is not null && !part.HadOwner ) part.HadOwner = true;
		return part.HadOwner;
	}

	public static void Mark()
	{
		var state = CircuitSystem.State();
		// A keypad or a part behind a PIN that nobody owned yet: locked from the tick it gets an owner.
		var unowned = state.PinUnowned;
		for ( var i = unowned.Count - 1; i >= 0; i-- )
			if ( !unowned[i].IsValid() || Note( unowned[i], unowned[i].Owner ) ) unowned.RemoveAt( i );

		if ( !state.PinStale ) return;
		state.PinStale = false;
		state.PinWalks++;

		foreach ( var part in state.PinFeeders )
			if ( part.IsValid() ) part.FeedsPin = false;
		state.PinFeeders.Clear();
		unowned.Clear();

		var next = new Stack<CircuitComponent>();
		foreach ( var device in state.Live )
			if ( device.IsValid() && device is CircuitKeypad or CircuitDoorDevice )
			{
				if ( !Note( device, device.Owner ) ) unowned.Add( device );
				foreach ( var wire in device.Wires )
					if ( wire?.Source is CircuitComponent source && CircuitSecrets.IsPin( device, wire.Input ) ) next.Push( source );
			}

		while ( next.Count > 0 )
		{
			var part = next.Pop();
			if ( !part.IsValid() || !state.PinFeeders.Add( part ) ) continue;
			part.FeedsPin = true;
			if ( !Note( part, part.Owner ) ) unowned.Add( part );
			foreach ( var wire in part.Wires )
				if ( wire?.Source is CircuitComponent source ) next.Push( source );
		}
	}
}
