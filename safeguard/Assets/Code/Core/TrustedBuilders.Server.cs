using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Buildkit.Safeguard;

/// <summary>Host session grants. The consuming ledger checks the whole connected build in covers.</summary>
public sealed class TrustedBuilders(
	Scene scene, Func<bool> isCurrent, Func<bool> enabled, Func<long, bool> offline,
	Func<double, ShareWindow> settings, Func<GameObject, PropPolicy> lookup,
	Func<long, GameObject, GameObject[], bool> covers ) : IDisposable
{
	private readonly record struct Session( Connection Actor, Guid Id );
	private readonly Dictionary<long, Session> sessions = new();
	private readonly Dictionary<long, PropShares> grants = new();
	private bool disposed;

	private bool checking;
	private bool invalidated;

	// Host callbacks may withdraw authority while a traversal is in progress.
	public void InvalidateCheck()
	{
		if ( checking ) invalidated = true;
	}

	private bool Host => !disposed && Networking.IsHost && scene.IsValid() && !scene.IsDestroyed
		&& Game.ActiveScene == scene && isCurrent();

	private static bool Supported( PropAction action ) =>
		action is PropAction.AxisLocks or PropAction.Collisions;

	private bool Online( Connection actor, long account ) =>
		account > 0 && actor is not null && Connection.Find( actor.Id ) == actor && actor.Id != Guid.Empty && (long)actor.SteamId == account
		&& !offline( account ) && Connection.All.Contains( actor )
		&& !Connection.All.Any( other => other != actor && (long)other.SteamId == account );

	// Bind both ends to the live sessions. A replacement cannot inherit either direction.
	private void Bind( Connection actor, long account )
	{
		var current = new Session( actor, actor.Id );
		if ( sessions.TryGetValue( account, out var old ) && old != current ) Forget( account );
		sessions[account] = current;
	}

	/// <summary>The caller can grant only for their own account. No owner override parameter.</summary>
	public ShareResult Grant( Connection caller, Connection recipient, PropAction action )
	{
		try { return GrantCurrent( caller, recipient, action ); }
		catch ( Exception ) { return ShareResult.Denied; }
	}

	private ShareResult GrantCurrent( Connection caller, Connection recipient, PropAction action )
	{
		if ( !Host || !enabled() || !Supported( action ) || caller is null || recipient is null ) return ShareResult.Denied;
		var window = settings( RealTime.NowDouble );
		if ( !window.Valid || !Host || !enabled() ) return ShareResult.Denied;
		var owner = (long)caller.SteamId;
		var builder = (long)recipient.SteamId;
		if ( owner == builder ) return ShareResult.Denied;
		if ( !Online( caller, owner ) || !Online( recipient, builder ) ) return ShareResult.Offline;
		if ( !Host || !enabled() || disposed || Connection.Find( caller.Id ) != caller ||
			Connection.Find( recipient.Id ) != recipient ) return ShareResult.Denied;

		InvalidateCheck();
		Bind( caller, owner );
		Bind( recipient, builder );
		if ( !grants.TryGetValue( owner, out var shares ) ) grants[owner] = shares = new PropShares( owner );
		return shares.Set( owner, builder, action, true, window );
	}

	// Only the original session can manage this owner's entries. Revocation does
	// not depend on current module settings, the recipient or a valid clock.
	private bool OwnsGrants( Connection caller, out long owner )
	{
		owner = caller is null ? 0 : (long)caller.SteamId;
		try
		{
			return Host && Online( caller, owner ) && sessions.TryGetValue( owner, out var saved )
				&& saved == new Session( caller, caller.Id );
		}
		catch ( Exception ) { return false; }
	}

	public ShareResult Revoke( Connection caller, long recipient, PropAction action )
	{
		if ( !Supported( action ) || !OwnsGrants( caller, out var owner )
			|| recipient <= 0 || recipient == owner ) return ShareResult.Denied;
		InvalidateCheck();
		return grants.TryGetValue( owner, out var shares )
			? shares.Set( owner, recipient, action, false, default ) : ShareResult.Inactive;
	}

	public bool RevokeAll( Connection caller )
	{
		if ( !OwnsGrants( caller, out var owner ) || !grants.Remove( owner ) ) return false;
		InvalidateCheck();
		return true;
	}

	private bool Current( long account )
	{
		if ( !sessions.TryGetValue( account, out var saved ) ) return false;
		if ( saved.Actor.Id == saved.Id && Online( saved.Actor, account ) ) return true;
		Forget( account );
		return false;
	}

	/// <summary>One direct grant must cover the complete operation. Never combine
	/// partial authorization from different owners, grants or admin overrides.</summary>
	public bool Allows( Connection caller, PropAction action, GameObject target, params GameObject[] related )
	{
		if ( checking ) return false;
		checking = true;
		invalidated = false;
		try
		{
			return CheckGrant( caller, action, target, related ) && Host && enabled() && !invalidated;
		}
		catch ( Exception ) { return false; }
		finally
		{
			checking = false;
		}
	}

	private bool CheckGrant( Connection caller, PropAction action, GameObject target, GameObject[] related )
	{
		if ( !Host || !enabled() || !Supported( action ) || caller is null || related is null
			|| !target.IsValid() || target.IsDestroyed || target.Scene != scene
			|| lookup( target ) is not { Paid: false } policy ) return false;

		var owner = policy.Owner;
		var builder = (long)caller.SteamId;
		if ( builder == owner || !Current( owner ) || !Current( builder )
			|| !sessions.TryGetValue( builder, out var recipient ) || !ReferenceEquals( recipient.Actor, caller )
			|| !grants.TryGetValue( owner, out var shares )
			|| !shares.Allows( builder, action, settings( RealTime.NowDouble ) ) ) return false;

		if ( !covers( owner, target, related ) || invalidated || !Host || !enabled() ) return false;
		if ( !Current( owner ) || !Current( builder ) ||
			!shares.Allows( builder, action, settings( RealTime.NowDouble ) ) ) return false;

		// A callback may have changed the session, payment or ledger during the traversal.
		return target.IsValid() && !target.IsDestroyed && target.Scene == scene &&
			ReferenceEquals( lookup( target ), policy ) && !policy.Paid &&
			related.All( go => go.IsValid() && !go.IsDestroyed && go.Scene == scene ) &&
			grants.TryGetValue( owner, out var current ) && ReferenceEquals( shares, current );
	}

	private void Forget( long account )
	{
		InvalidateCheck();
		sessions.Remove( account );
		grants.Remove( account );
		foreach ( var (owner, shares) in grants )
		{
			// PropShares permits revocation even when the clock or settings are unavailable.
			shares.Set( owner, account, PropAction.AxisLocks, false, default );
			shares.Set( owner, account, PropAction.Collisions, false, default );
		}
	}

	public void Disconnect( Connection actor )
	{
		if ( actor is null ) return;
		// Account metadata can already be gone when the leave notification arrives.
		foreach ( var (account, saved) in sessions )
		{
			if ( !ReferenceEquals( saved.Actor, actor ) || saved.Id != actor.Id ) continue;
			Forget( account );
			return;
		}
	}

	public void Dispose()
	{
		disposed = true;
		sessions.Clear();
		grants.Clear();
	}
}
