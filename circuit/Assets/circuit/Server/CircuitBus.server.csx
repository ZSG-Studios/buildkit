//
// Host only. Channels that Circuit components talk over without wires.
//

/// <summary>
/// Wireless channels on the host. A component joins one channel (a radio's channel, a numpad
/// key) and hears every value another member sends there, slot by slot. A newcomer hears the
/// latest value of each slot at once. When a sender leaves (removed, disabled, retuned), the slots
/// it last sent go back to their default for everyone, so nothing stays stuck on.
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
			state.WaitingFor[component] = channel;
			if ( !state.Waiting.TryGetValue( channel, out var queue ) ) state.Waiting[channel] = queue = new List<CircuitComponent>();
			queue.Add( component );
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
	/// slots it last sent go back to their default for the others, and a waiting component takes its place.
	/// </summary>
	public static void Leave( CircuitComponent component )
	{
		if ( component is null ) return;
		if ( state.WaitingFor.TryGetValue( component, out var awaited ) )
		{
			state.WaitingFor.Remove( component );
			if ( state.Waiting.TryGetValue( awaited, out var queue ) )
			{
				queue.Remove( component );
				if ( queue.Count == 0 ) state.Waiting.Remove( awaited );
			}

			if ( state.Members.TryGetValue( awaited, out var empty ) && empty.Count == 0 ) Forget( awaited );
		}

		if ( !state.ChannelOf.TryGetValue( component, out var channel ) ) return;

		state.ChannelOf.Remove( component );
		if ( state.Members.TryGetValue( channel, out var members ) ) members.Remove( component );

		if ( state.Senders.TryGetValue( channel, out var senders ) && state.Latest.TryGetValue( channel, out var latest ) )
		{
			var slots = Rent();
			foreach ( var sent in senders )
			{
				if ( sent.Value == component ) slots.Add( sent.Key );
			}

			foreach ( var slot in slots )
			{
				senders.Remove( slot );
				var reset = CircuitValue.Default( latest[slot].Type );
				latest[slot] = reset;
				Broadcast( channel, component, slot, reset );
			}

			Return( slots );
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
		if ( sender is null || value is null || string.IsNullOrEmpty( slot ) ) return;
		if ( !state.ChannelOf.TryGetValue( sender, out var joined ) || joined != channel ) return;

		if ( !state.Latest.TryGetValue( channel, out var latest ) ) state.Latest[channel] = latest = new Dictionary<string, CircuitValue>();
		if ( !state.Senders.TryGetValue( channel, out var senders ) ) state.Senders[channel] = senders = new Dictionary<string, CircuitComponent>();
		latest[slot] = value;
		senders[slot] = sender;

		Broadcast( channel, sender, slot, value );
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

	// Lets the longest-waiting component in while the channel has room.
	static void Admit( string channel )
	{
		if ( !state.Waiting.TryGetValue( channel, out var queue ) ) return;

		var max = CircuitPolicy.Current().MaxMembersPerChannel;
		var members = state.Members.TryGetValue( channel, out var found ) ? found : null;
		while ( queue.Count > 0 && (max <= 0 || members is null || members.Count < max) )
		{
			var next = queue[0];
			queue.RemoveAt( 0 );
			state.WaitingFor.Remove( next );
			if ( queue.Count == 0 ) state.Waiting.Remove( channel );
			if ( !next.IsValid() ) continue;

			Join( next, channel );
			members = state.Members.TryGetValue( channel, out found ) ? found : null;
		}
	}

	static void Forget( string channel )
	{
		if ( state.Waiting.ContainsKey( channel ) ) return;

		state.Members.Remove( channel );
		state.Latest.Remove( channel );
		state.Senders.Remove( channel );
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
