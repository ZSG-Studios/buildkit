//
// Generated from shared/server/TickBudget.server.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Host only: lives in blueprint/Assets/blueprint/Server and is never sent to clients.
//

/// <summary>
/// One lane of Blueprint's per-tick time budget, in milliseconds. A lane is held in the addon's host
/// state and opened once per fixed step with <see cref="Begin"/>; the loop then asks
/// <see cref="Has"/> before each item and times the item with <see cref="Mark"/> and
/// <see cref="Charge"/>.
/// <para>
/// The rule: the first item of a window always runs, even when work done between ticks already
/// filled it (so a lane that carries time over never stalls); later items run only while
/// <see cref="Spent"/> is under <see cref="LimitMs"/>. So the worst window is the limit plus one
/// item, and each item kind has its own hard size cap.
/// </para>
/// <example><code>
/// budget.Begin( policy.CopyMsPerTick, catchUp );
/// while ( work.Count &gt; 0 &amp;&amp; budget.Has() )
/// {
///     var mark = budget.Mark();
///     DoOneItem();
///     budget.Charge( mark );
/// }
/// </code></example>
/// A cheap sweep may check <see cref="Has"/> every 16 items and charge once per batch.
/// </summary>
public sealed class BlueprintTickBudget
{
	/// <summary>
	/// The lane's name, for meters and logs.
	/// </summary>
	public string Name { get; set; }

	/// <summary>
	/// This window's limit in milliseconds. 0 or less means no limit (a host that opts out).
	/// </summary>
	public double LimitMs { get; set; }

	/// <summary>
	/// Milliseconds spent in this window, including what was carried over from between ticks.
	/// </summary>
	public double Spent { get; set; }

	/// <summary>
	/// Items charged in this window.
	/// </summary>
	public int Items { get; set; }

	/// <summary>
	/// The longest single item charged in this window.
	/// </summary>
	public double LargestItemMs { get; set; }

	/// <summary>
	/// Work done between ticks (in RPCs), carried into the next window, at most one full limit.
	/// </summary>
	public double Pending { get; set; }

	/// <summary>
	/// True when this window was opened on a catch-up step: <see cref="Has"/> refuses every item.
	/// </summary>
	public bool Skipped { get; set; }

	/// <summary>
	/// How many windows this lane has opened (lifetime).
	/// </summary>
	public long Windows { get; set; }

	/// <summary>
	/// The largest amount any window went over its limit (Spent minus LimitMs), lifetime.
	/// </summary>
	public double OverMsTotal { get; set; }

	/// <summary>
	/// Opens this step's window. Carry-over from <see cref="ChargeOutside"/> is spent first, so a
	/// window can start full. <paramref name="skip"/> is true on catch-up steps for Bulk and Removal lanes.
	/// </summary>
	public void Begin( double limitMs, bool skip )
	{
		LimitMs = limitMs;
		Spent = limitMs > 0 ? Math.Min( Pending, limitMs ) : 0;
		Pending = 0;
		Items = 0;
		LargestItemMs = 0;
		Skipped = skip;
		Windows++;
	}

	/// <summary>
	/// Whether the next item may run: never on a skipped window, always without a limit, otherwise
	/// while the window isn't spent. The first item of a window is always admitted, even when
	/// carry-over already filled it; later items need time left.
	/// </summary>
	public bool Has() => !Skipped && ( LimitMs <= 0 || Items == 0 || Spent < LimitMs );

	/// <summary>
	/// The time an item starts, for <see cref="Charge"/>.
	/// </summary>
	public double Mark() => BlueprintClock.Now();

	/// <summary>
	/// Charges the item that started at <paramref name="markedAt"/> to this window.
	/// </summary>
	public void Charge( double markedAt ) => ChargeMs( BlueprintClock.Now() - markedAt );

	/// <summary>
	/// Charges an item whose milliseconds are already known (quota-measured work, a nested run timed
	/// by its own meter) to this window: the same bookkeeping as the marked overload, without reading
	/// the clock.
	/// </summary>
	public void ChargeMs( double ms )
	{
		if ( ms < 0 ) ms = 0;
		Spent += ms;
		Items++;
		if ( ms > LargestItemMs ) LargestItemMs = ms;
		if ( LimitMs > 0 && Spent - LimitMs > OverMsTotal ) OverMsTotal = Spent - LimitMs;
	}

	/// <summary>
	/// Charges work done outside a tick (in an RPC) to the next window, up to one full limit.
	/// </summary>
	public void ChargeOutside( double ms )
	{
		if ( !( ms > 0 ) ) return;
		Pending = Math.Min( Math.Max( 0.0, LimitMs ), Pending + ms );
	}

	/// <summary>
	/// The bound tests check: this window spent at most its limit plus its largest item plus
	/// <paramref name="slackMs"/>. Always true without a limit.
	/// </summary>
	public bool Within( double slackMs ) => LimitMs <= 0 || Spent <= LimitMs + LargestItemMs + slackMs;

	/// <summary>
	/// Back to a fresh lane (keeps <see cref="Name"/>). Tests and scene end only.
	/// </summary>
	public void Clear()
	{
		LimitMs = 0;
		Spent = 0;
		Items = 0;
		LargestItemMs = 0;
		Pending = 0;
		Skipped = false;
		Windows = 0;
		OverMsTotal = 0;
	}
}
