/// <summary>
/// The host's limits for Remote Notifier devices, and who a notice goes to. Each device sends at
/// most once per <see cref="DeviceSeconds"/>, one owner's devices together at most
/// <see cref="OwnerCount"/> times per <see cref="Window"/>, and a player takes at most
/// <see cref="RecipientCount"/> notices from other people's devices per window. A refused notice is
/// dropped, never queued.
/// </summary>
public sealed class CircuitNotifierBudget
{
	public const double DeviceSeconds = 2;
	public const double Window = 10;
	public const int OwnerCount = 10;
	public const int RecipientCount = 5;

	readonly Dictionary<Guid, double> devices = new();
	readonly Dictionary<Guid, List<double>> owners = new();
	readonly Dictionary<Guid, List<double>> recipients = new();
	double last;

	/// <summary>Takes one send for <paramref name="device"/> and its <paramref name="owner"/>, or neither.</summary>
	public bool Send( Guid device, Guid owner, double now )
	{
		Turn( now );
		if ( devices.TryGetValue( device, out var sent ) && now - sent < DeviceSeconds ) return false;
		if ( !Take( owners, owner, OwnerCount, now ) ) return false;
		devices[device] = now;
		return true;
	}

	/// <summary>Takes one of the notices <paramref name="recipient"/> accepts from other people.</summary>
	public bool Receive( Guid recipient, double now )
	{
		Turn( now );
		return Take( recipients, recipient, RecipientCount, now );
	}

	/// <summary>
	/// The owner always gets their own notices. Anyone else gets them only while the owner shares the
	/// device and that player has asked for it.
	/// </summary>
	public static bool Gets( Guid player, Guid owner, bool shared, HashSet<Guid> subscribers ) =>
		player != Guid.Empty && owner != Guid.Empty &&
		(player == owner || (shared && subscribers is not null && subscribers.Contains( player )));

	public void Reset()
	{
		devices.Clear();
		owners.Clear();
		recipients.Clear();
		last = 0;
	}

	// A clock that went back (a new map) starts afresh.
	void Turn( double now )
	{
		if ( now < last ) Reset();
		last = now;
	}

	static bool Take( Dictionary<Guid, List<double>> table, Guid key, int count, double now )
	{
		if ( !table.TryGetValue( key, out var times ) ) table[key] = times = new List<double>();
		for ( var i = times.Count - 1; i >= 0; i-- )
			if ( now - times[i] >= Window ) times.RemoveAt( i );
		if ( times.Count >= count ) return false;
		times.Add( now );
		return true;
	}
}
