using System.Collections.Generic;

namespace Buildkit.Safeguard;

/// <summary>Per-object grants keyed by stable account. The caller supplies monotonic time in seconds.</summary>
public sealed class PropShares( long owner )
{
	private sealed class Recipient( long account )
	{
		public readonly long Account = account;
		public double LocksUntil;
		public double CollisionsUntil;
	}

	private readonly List<Recipient> recipients = new();
	public bool Any => recipients.Count > 0;
	private double lastTime;

	// A lower cap keeps the oldest active recipients. Raising it never restores removed grants.
	public bool Refresh( ShareWindow window )
	{
		if ( !window.Valid || window.Now < lastTime ) return false;
		lastTime = window.Now;
		for ( int i = recipients.Count - 1; i >= 0; i-- )
		{
			var entry = recipients[i];
			if ( entry.LocksUntil <= lastTime && entry.CollisionsUntil <= lastTime ) recipients.RemoveAt( i );
		}
		if ( recipients.Count > window.Limit )
			recipients.RemoveRange( window.Limit, recipients.Count - window.Limit );
		return true;
	}

	public void Clear() => recipients.Clear();

	public bool Allows( long actor, PropAction action, ShareWindow window )
	{
		if ( actor <= 0 || !Refresh( window ) ) return false;
		foreach ( var entry in recipients )
		{
			if ( entry.Account != actor ) continue;
			return action switch
			{
				PropAction.AxisLocks => entry.LocksUntil > window.Now,
				PropAction.Collisions => entry.CollisionsUntil > window.Now,
				_ => false
			};
		}
		return false;
	}

	public ShareResult Set( long actor, long account, PropAction action, bool allow, ShareWindow window )
	{
		if ( actor != owner || owner <= 0 || account <= 0 || account == owner ) return ShareResult.Denied;
		if ( action is not (PropAction.AxisLocks or PropAction.Collisions) ) return ShareResult.Denied;
		if ( !Refresh( window ) && allow ) return ShareResult.Denied;

		var entry = recipients.Find( x => x.Account == account );
		if ( entry is null )
		{
			if ( !allow ) return ShareResult.Inactive;
			if ( window.Limit == 0 ) return ShareResult.Disabled;
			if ( recipients.Count >= window.Limit ) return ShareResult.Full;
			entry = new Recipient( account );
			recipients.Add( entry );
		}

		// Retry/renew from now, never stack durations. Revocation works even with a bad clock.
		var active = (action == PropAction.AxisLocks ? entry.LocksUntil : entry.CollisionsUntil) > lastTime;
		var until = allow ? window.Now + window.Seconds : 0;
		if ( action == PropAction.AxisLocks ) entry.LocksUntil = until;
		else entry.CollisionsUntil = until;
		if ( entry.LocksUntil <= lastTime && entry.CollisionsUntil <= lastTime ) recipients.Remove( entry );
		if ( !allow ) return active ? ShareResult.Revoked : ShareResult.Inactive;
		return active ? ShareResult.Renewed : ShareResult.Granted;
	}
}
