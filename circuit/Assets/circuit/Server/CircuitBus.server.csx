//
// Host only. Channels that Circuit components talk over without wires.
//

/// <summary>
/// Wireless channels on the host. A component joins one channel (a radio's channel, a numpad
/// key) and hears every value another member sends there, slot by slot. A newcomer hears the
/// latest value of each slot at once. When a sender leaves (removed, disabled, retuned), the slots
/// it last sent go back to their default: at once for newcomers, and for the remaining members at
/// the next step, once per slot however many members left, so a channel emptying costs O(members).
/// Channel names carry their scope ("radio:&lt;owner&gt;:5"), so players only hear their own
/// unless a component chooses a public channel. A channel holds at most
/// <see cref="CircuitPolicySettings.MaxMembersPerChannel"/> members, so one send reaches a bounded
/// number of components; one past it waits, silent, and joins when a member leaves. Sends walk a
/// reused list, so they allocate nothing once warmed up.
/// </summary>
public static class CircuitBus
{
	static readonly CircuitBusState state = new();

	/// <summary>
	/// The bus's bookkeeping, for tests and diagnostics.
	/// </summary>
	public static CircuitBusState State() => state;

	/// <summary>
	/// Puts <paramref name="component"/> on <paramref name="channel"/> (leaving any other first)
	/// and delivers the channel's latest values to it. When the channel is full it waits instead,
	/// hearing and sending nothing, until a member leaves.
	/// </summary>
	public static void Join( CircuitComponent component, string channel )
	{
		if ( component is null || string.IsNullOrEmpty( channel ) ) return;
		if ( CircuitSystem.IsInert( component ) ) return;
		if ( state.ChannelOf.TryGetValue( component, out var current ) && current == channel ) return;
		if ( state.WaitingFor.TryGetValue( component, out var awaited ) && awaited == channel ) return;

		Leave( component );
		if ( !state.Members.TryGetValue( channel, out var members ) )
			state.Members[channel] = members = new HashSet<CircuitComponent>();

		var max = CircuitPolicy.Current().MaxMembersPerChannel;
		if ( max > 0 && members.Count >= max )
		{
			Wait( component, channel );
			return;
		}

		state.ChannelOf[component] = channel;
		members.Add( component );

		if ( !state.Latest.TryGetValue( channel, out var latest ) ) return;

		var slots = Rent();
		foreach ( var slot in latest ) slots.Add( slot.Key );
		foreach ( var slot in slots )
		{
			if ( latest.TryGetValue( slot, out var value ) ) Deliver( component, channel, slot, value );
		}

		Return( slots );
	}

	/// <summary>
	/// Takes <paramref name="component"/> off its channel (or out of a full channel's wait). The
	/// slots it last sent go back to their default (for the others at the next step), and a waiting
	/// component takes its place. Costs O(the slots it sent), not O(the channel).
	/// </summary>
	public static void ReleaseRadio( CircuitWirelessRadio radio, string slot )
	{
		radio.ReleaseSlot( slot );
		if ( !state.ChannelOf.TryGetValue( radio, out var channel ) ||
			!state.Senders.TryGetValue( channel, out var senders ) ||
			!senders.TryGetValue( slot, out var owner ) || owner != radio ) return;
		senders.Remove( slot );
		if ( state.HeldSlots.TryGetValue( radio, out var held ) ) held.Remove( slot );
		if ( state.Latest.TryGetValue( channel, out var latest ) ) latest[slot] = CircuitValue.Of( 0.0 );
		if ( !state.ResetDue.TryGetValue( channel, out var due ) ) state.ResetDue[channel] = due = RentDue();
		due.Add( slot );
	}

	public static void Leave( CircuitComponent component )
	{
		if ( component is null ) return;
		if ( state.WaitingFor.TryGetValue( component, out var awaited ) )
		{
			// Its entry in the wait queue is dropped lazily (WaitingFor is the truth).
			state.WaitingFor.Remove( component );
			Unwait( awaited );
			if ( state.Members.TryGetValue( awaited, out var empty ) && empty.Count == 0 ) Forget( awaited );
		}

		if ( !state.ChannelOf.TryGetValue( component, out var channel ) ) return;

		state.ChannelOf.Remove( component );
		if ( state.Members.TryGetValue( channel, out var members ) ) members.Remove( component );

		if ( state.HeldSlots.TryGetValue( component, out var held ) )
		{
			state.HeldSlots.Remove( component );
			if ( state.Senders.TryGetValue( channel, out var senders ) && state.Latest.TryGetValue( channel, out var latest ) )
			{
				foreach ( var slot in held )
				{
					if ( !senders.TryGetValue( slot, out var sender ) || sender != component ) continue;

					senders.Remove( slot );
					if ( latest.TryGetValue( slot, out var value ) ) latest[slot] = CircuitValue.Default( value.Type );
					if ( !state.ResetDue.TryGetValue( channel, out var due ) ) state.ResetDue[channel] = due = RentDue();
					due.Add( slot );
				}
			}

			held.Clear();
			if ( state.SpareSlots.Count < 16 ) state.SpareSlots.Push( held );
		}

		Admit( channel );
		if ( members is null || members.Count == 0 ) Forget( channel );
	}

	/// <summary>
	/// Sends <paramref name="value"/> in <paramref name="slot"/> of <paramref name="channel"/> to every
	/// other member, and keeps it as the slot's latest. Only a member of the channel may send.
	/// </summary>
	public static void Send( CircuitComponent sender, string channel, string slot, CircuitValue value )
	{
		if ( sender is null || string.IsNullOrEmpty( slot ) ) return;
		if ( !state.ChannelOf.TryGetValue( sender, out var joined ) || joined != channel ) return;
		// A native disconnect releases the claim even if the last sample was zero.
		if ( value is null )
		{
			if ( sender is CircuitWirelessRadio ended ) ReleaseRadio( ended, slot );
			return;
		}

		if ( !state.Latest.TryGetValue( channel, out var latest ) ) state.Latest[channel] = latest = new Dictionary<string, CircuitValue>();
		if ( !state.Senders.TryGetValue( channel, out var senders ) ) state.Senders[channel] = senders = new Dictionary<string, CircuitComponent>();
		if ( sender is CircuitWirelessRadio radio )
		{
			if ( senders.TryGetValue( slot, out var current ) && current != sender )
			{
				if ( !radio.Conflicts.Contains( slot ) ) radio.Conflicts += slot;
				return;
			}
			if ( radio.Conflicts.Contains( slot ) ) radio.Conflicts = radio.Conflicts.Replace( slot, "" );
		}
		latest[slot] = value;
		if ( !senders.TryGetValue( slot, out var previous ) || previous != sender )
		{
			if ( previous is not null && state.HeldSlots.TryGetValue( previous, out var theirs ) ) theirs.Remove( slot );
			if ( !state.HeldSlots.TryGetValue( sender, out var mine ) ) state.HeldSlots[sender] = mine = Rent();
			mine.Add( slot );
			senders[slot] = sender;
		}

		// A new value replaces a reset that was due for this slot.
		if ( state.ResetDue.TryGetValue( channel, out var due ) ) due.Remove( slot );

		Broadcast( channel, sender, slot, value );
	}

	/// <summary>
	/// Sends the resets that came due since the last step: each slot whose sender left goes back to
	/// its default for the remaining members, once. CircuitSystem.Step runs this every step.
	/// </summary>
	public static void Step()
	{
		if ( state.ResetDue.Count == 0 ) return;

		// Copied out first: a delivery may send or leave, which changes ResetDue.
		var channels = state.ResetChannels;
		var slots = state.ResetSlots;
		channels.Clear();
		slots.Clear();
		foreach ( var due in state.ResetDue )
		{
			foreach ( var slot in due.Value )
			{
				channels.Add( due.Key );
				slots.Add( slot );
			}
		}

		foreach ( var due in state.ResetDue.Values ) ReturnDue( due );
		state.ResetDue.Clear();
		for ( var i = 0; i < channels.Count; i++ )
		{
			var channel = channels[i];
			var slot = slots[i];
			if ( !state.Latest.TryGetValue( channel, out var latest ) || !latest.TryGetValue( slot, out var value ) ) continue;
			if ( state.Senders.TryGetValue( channel, out var senders ) && senders.ContainsKey( slot ) ) continue;

			Broadcast( channel, null, slot, value );
		}

		channels.Clear();
		slots.Clear();
	}

	/// <summary>
	/// The members of <paramref name="channel"/> other than <paramref name="except"/> (a copy).
	/// </summary>
	public static CircuitComponent[] Others( string channel, CircuitComponent except )
	{
		if ( !state.Members.TryGetValue( channel, out var members ) ) return System.Array.Empty<CircuitComponent>();

		return members.Where( x => x != except && x.IsValid() ).ToArray();
	}

	/// <summary>
	/// Whether <paramref name="component"/> waits for room on a full channel.
	/// </summary>
	public static bool IsWaiting( CircuitComponent component ) => component is not null && state.WaitingFor.ContainsKey( component );

	static void Wait( CircuitComponent component, string channel )
	{
		state.WaitingFor[component] = channel;
		if ( !state.Waiting.TryGetValue( channel, out var queue ) ) state.Waiting[channel] = queue = new Queue<CircuitComponent>();
		queue.Enqueue( component );
		state.WaitingCount.TryGetValue( channel, out var count );
		state.WaitingCount[channel] = ++count;

		// A component that keeps retuning leaves stale entries behind; drop them before they pile up.
		if ( queue.Count > 2 * count + 16 ) Compact( channel, queue );
	}

	// One fewer component really waits for channel; the queue goes once nobody does.
	static void Unwait( string channel )
	{
		state.WaitingCount.TryGetValue( channel, out var count );
		if ( count > 1 )
		{
			state.WaitingCount[channel] = count - 1;
			return;
		}

		state.WaitingCount.Remove( channel );
		state.Waiting.Remove( channel );
	}

	static void Compact( string channel, Queue<CircuitComponent> queue )
	{
		for ( var i = queue.Count; i > 0; i-- )
		{
			var next = queue.Dequeue();
			if ( state.WaitingFor.TryGetValue( next, out var wanted ) && wanted == channel && !queue.Contains( next ) ) queue.Enqueue( next );
		}
	}

	// Delivers to every other member through a reused list (a delivery may itself send, so each
	// broadcast takes its own list from the pool).
	static void Broadcast( string channel, CircuitComponent except, string slot, CircuitValue value )
	{
		if ( !state.Members.TryGetValue( channel, out var members ) || members.Count == 0 ) return;

		var targets = RentMembers();
		foreach ( var member in members )
		{
			if ( member != except && member.IsValid() ) targets.Add( member );
		}

		for ( var i = 0; i < targets.Count; i++ ) Deliver( targets[i], channel, slot, value );
		targets.Clear();
		if ( state.SpareMembers.Count < 16 ) state.SpareMembers.Push( targets );
	}

	// Lets the longest-waiting component in while the channel has room. An entry that no longer
	// waits for this channel (it left or retuned) is skipped, and so is one that is gone or inactive.
	static void Admit( string channel )
	{
		if ( !state.Waiting.TryGetValue( channel, out var queue ) ) return;

		var max = CircuitPolicy.Current().MaxMembersPerChannel;
		var members = state.Members.TryGetValue( channel, out var found ) ? found : null;
		while ( queue.Count > 0 && (max <= 0 || members is null || members.Count < max) )
		{
			var next = queue.Dequeue();
			if ( next is null || !state.WaitingFor.TryGetValue( next, out var wanted ) || wanted != channel ) continue;

			state.WaitingFor.Remove( next );
			Unwait( channel );
			if ( !next.IsValid() || !next.Active ) continue;

			Join( next, channel );
			// Changes made while waiting were never broadcast. Retry once after admission.
			if ( next is CircuitWirelessRadio admitted && state.ChannelOf.ContainsKey( next ) )
			{
				admitted.RetryAfterAdmission();
				CircuitSystem.MarkDirty( admitted );
			}
			members = state.Members.TryGetValue( channel, out found ) ? found : null;
			if ( !state.Waiting.ContainsKey( channel ) ) break;
		}
	}

	static void Forget( string channel )
	{
		if ( state.WaitingCount.ContainsKey( channel ) ) return;

		state.Waiting.Remove( channel );
		state.Members.Remove( channel );
		state.Latest.Remove( channel );
		state.Senders.Remove( channel );
		if ( state.ResetDue.Remove( channel, out var due ) ) ReturnDue( due );
	}

	static HashSet<string> RentDue() => state.SpareDue.Count > 0 ? state.SpareDue.Pop() : new HashSet<string>();

	static void ReturnDue( HashSet<string> due )
	{
		due.Clear();
		if ( state.SpareDue.Count < 16 ) state.SpareDue.Push( due );
	}

	static List<CircuitComponent> RentMembers() => state.SpareMembers.Count > 0 ? state.SpareMembers.Pop() : new List<CircuitComponent>();

	static List<string> Rent() => state.SpareSlots.Count > 0 ? state.SpareSlots.Pop() : new List<string>();

	static void Return( List<string> slots )
	{
		slots.Clear();
		if ( state.SpareSlots.Count < 16 ) state.SpareSlots.Push( slots );
	}

	static void Deliver( CircuitComponent member, string channel, string slot, CircuitValue value )
	{
		state.Deliveries++;
		try
		{
			member.Hear( channel, slot, value );
		}
		catch ( Exception exception )
		{
			Log.Warning( $"Circuit component {member.GameObject?.Name} failed to hear {channel}: {exception.Message}" );
		}
	}
}
