//
// Host only. Channels that Circuit components talk over without wires.
//

/// <summary>
/// Wireless channels on the host. A component joins one channel (a radio's channel, a numpad
/// key) and hears every value another member sends there, slot by slot. A newcomer hears the
/// latest value of each slot at once. When a sender leaves (removed, disabled, retuned), the slots
/// it last sent go back to their default for everyone, so nothing stays stuck on.
/// Channel names carry their scope ("radio:&lt;owner&gt;:5"), so players only hear their own
/// unless a component chooses a public channel.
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
	/// and delivers the channel's latest values to it.
	/// </summary>
	public static void Join( CircuitComponent component, string channel )
	{
		if ( component is null || string.IsNullOrEmpty( channel ) ) return;
		if ( state.ChannelOf.TryGetValue( component, out var current ) && current == channel ) return;

		Leave( component );
		state.ChannelOf[component] = channel;
		if ( !state.Members.TryGetValue( channel, out var members ) )
			state.Members[channel] = members = new HashSet<CircuitComponent>();
		members.Add( component );

		if ( !state.Latest.TryGetValue( channel, out var latest ) ) return;
		foreach ( var slot in latest.ToArray() ) Deliver( component, channel, slot.Key, slot.Value );
	}

	/// <summary>
	/// Takes <paramref name="component"/> off its channel, putting the slots it last sent back to
	/// their default for the others.
	/// </summary>
	public static void Leave( CircuitComponent component )
	{
		if ( component is null || !state.ChannelOf.TryGetValue( component, out var channel ) ) return;

		state.ChannelOf.Remove( component );
		if ( state.Members.TryGetValue( channel, out var members ) ) members.Remove( component );

		if ( state.Senders.TryGetValue( channel, out var senders ) && state.Latest.TryGetValue( channel, out var latest ) )
		{
			foreach ( var slot in senders.Where( x => x.Value == component ).Select( x => x.Key ).ToArray() )
			{
				senders.Remove( slot );
				var reset = CircuitValue.Default( latest[slot].Type );
				latest[slot] = reset;
				foreach ( var member in Others( channel, component ) ) Deliver( member, channel, slot, reset );
			}
		}

		if ( members is null || members.Count == 0 )
		{
			state.Members.Remove( channel );
			state.Latest.Remove( channel );
			state.Senders.Remove( channel );
		}
	}

	/// <summary>
	/// Sends <paramref name="value"/> in <paramref name="slot"/> from <paramref name="sender"/>
	/// to every other member of <paramref name="channel"/>. The sender must be on that channel.
	/// </summary>
	public static void Send( CircuitComponent sender, string channel, string slot, CircuitValue value )
	{
		if ( sender is null || value is null || string.IsNullOrEmpty( slot ) ) return;
		if ( !state.ChannelOf.TryGetValue( sender, out var joined ) || joined != channel ) return;

		if ( !state.Latest.TryGetValue( channel, out var latest ) ) state.Latest[channel] = latest = new Dictionary<string, CircuitValue>();
		if ( !state.Senders.TryGetValue( channel, out var senders ) ) state.Senders[channel] = senders = new Dictionary<string, CircuitComponent>();
		latest[slot] = value;
		senders[slot] = sender;

		foreach ( var member in Others( channel, sender ) ) Deliver( member, channel, slot, value );
	}

	/// <summary>
	/// The members of <paramref name="channel"/> other than <paramref name="except"/>.
	/// </summary>
	public static CircuitComponent[] Others( string channel, CircuitComponent except )
	{
		if ( !state.Members.TryGetValue( channel, out var members ) ) return System.Array.Empty<CircuitComponent>();

		return members.Where( x => x != except && x.IsValid() ).ToArray();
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
