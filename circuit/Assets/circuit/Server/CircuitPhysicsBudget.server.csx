//
// Host only. The physics queries Circuit may run in one tick.
//

/// <summary>
/// How many physics queries (traces, sphere and box searches) Circuit components and chips may
/// run in one tick: at most a share per owner and a total for the server, so one player's sensors
/// can't take the whole tick. <see cref="CircuitSystem.Step"/> clears it every tick and turns over
/// thinking components from a rotating start, so the same sensors aren't always the ones left out.
/// </summary>
public sealed class CircuitPhysicsBudget
{
	readonly Dictionary<Guid, int> byOwner = new();

	/// <summary>
	/// Queries run this tick, by everyone.
	/// </summary>
	public int Used;

	/// <summary>
	/// Queries refused this tick (for tests and diagnostics).
	/// </summary>
	public int Refused;

	/// <summary>
	/// Queries <paramref name="owner"/> ran this tick.
	/// </summary>
	public int Of( Guid owner ) => byOwner.TryGetValue( owner, out var used ) ? used : 0;

	/// <summary>
	/// Counts one query for <paramref name="owner"/> if it fits under <paramref name="perOwner"/>
	/// and <paramref name="total"/> (0 or less: no limit). Returns whether it fitted.
	/// </summary>
	public bool TryUse( Guid owner, int perOwner, int total )
	{
		var used = Of( owner );
		if ( (total > 0 && Used >= total) || (perOwner > 0 && used >= perOwner) )
		{
			Refused++;
			return false;
		}

		byOwner[owner] = used + 1;
		Used++;
		return true;
	}

	/// <summary>
	/// Whether one more query for <paramref name="owner"/> would fit, without counting it.
	/// </summary>
	public bool Fits( Guid owner, int perOwner, int total ) => !(total > 0 && Used >= total) && !(perOwner > 0 && Of( owner ) >= perOwner);

	/// <summary>
	/// Starts a new tick.
	/// </summary>
	public void Clear()
	{
		if ( byOwner.Count > 0 ) byOwner.Clear();
		Used = 0;
		Refused = 0;
	}
}
