using System;
using Buildkit.Safeguard;

public static class SafeguardCoreTests
{
	static void Require( bool passed, string message )
	{
		if ( !passed ) throw new InvalidOperationException( message );
	}

	public static void Run()
	{
		OwnershipBoundaries();
		IndependentDeadlines();
		ClockAndRevocation();
		var prop = new PropPolicy( 1 );
		var now = new ShareWindow( 100, 10, 1 );
		const PropAction locks = PropAction.AxisLocks;
		const PropAction collisions = PropAction.Collisions;
		Require( prop.Can( 1, locks, now ) && !prop.Can( 2, locks, now ), "Owner-only by default" );
		Require( !new PropPolicy( 0 ).Can( 0, locks, now ) && !prop.Can( 1, (PropAction)99, now ), "Invalid identity/action" );
		Require( prop.SetGrant( 2, 3, locks, true, now ) == ShareResult.Denied, "Foreign grant" );
		Require( prop.SetGrant( 1, 2, PropAction.Delete, true, now ) == ShareResult.Denied, "Delete grant" );
		Require( prop.SetGrant( 1, 2, locks, true, now ) == ShareResult.Granted, "Share" );
		Require( prop.Can( 2, locks, now ) && !prop.Can( 2, collisions, now ), "Action scope" );
		Require( prop.SetGrant( 1, 3, locks, true, now ) == ShareResult.Full, "Recipient limit" );
		Require( prop.SetGrant( 1, 2, collisions, true, now ) == ShareResult.Granted, "Same recipient" );
		Require( !prop.Can( 2, locks, now with { Now = 99 } ) && !prop.Can( 2, locks, now with { Now = double.NaN } ), "Invalid clock" );
		Require( prop.SetGrant( 1, 2, locks, false, default ) == ShareResult.Revoked, "Revoke without clock" );
		Require( !prop.Can( 2, locks, now ) && prop.Can( 2, collisions, now ), "Scoped revocation" );
		Require( !prop.Can( 2, collisions, now with { Now = 110 } ) && !prop.Shared, "Exact expiry" );
		now = now with { Now = 120, Limit = 64 };
		for ( int recipient = 2; recipient <= 65; recipient++ )
			Require( prop.SetGrant( 1, recipient, locks, true, now ) == ShareResult.Granted, "Fill recipient table" );
		Require( prop.Can( 65, locks, now ), "Last recipient" );
		prop.RefreshShares( now with { Limit = 1 } );
		Require( !prop.Can( 65, locks, now ) && prop.Can( 2, locks, now ), "Cap increase cannot restore removed shares" );
		prop.RevokeAll( 2 );
		Require( prop.Can( 2, locks, now ), "Foreign clear" );
		prop.RevokeAll( 1 );
		Require( !prop.Shared && !prop.Can( 2, locks, now ), "Owner clear" );
		prop.SetGrant( 1, 2, locks, true, now );
		prop.MarkPaid();
		Require( !prop.Shared && !prop.Can( 2, locks, now ) && !prop.Can( 1, PropAction.Duplicate, now )
			&& !prop.Can( 1, PropAction.Delete, now ), "Paid safeguard" );
		Require( !PropPolicy.Fits( int.MaxValue, 1, int.MaxValue ), "Capacity overflow" );
		var departures = new PropDepartures();
		departures.Leave( 1, 100, 10 );
		departures.Leave( 1, 105, 10 );
		Require( departures.Due( 1, 110 ), "Repeated departure must preserve deadline" );
		departures.Join( 1 );
		Require( !departures.Offline( 1 ), "Rejoin" );
	}

	static void OwnershipBoundaries()
	{
		const long owner = 76561198000000001, builder = owner + 1;
		const PropAction locks = PropAction.AxisLocks;
		var window = new ShareWindow( 10, 60, 2 );
		var prop = new PropPolicy( owner );
		foreach ( long account in new[] { -1L, 0L, owner } )
			Require( prop.SetGrant( owner, account, locks, true, window ) == ShareResult.Denied, $"Invalid recipient {account}" );
		Require( !prop.Shared, "Rejected recipients leave the table empty" );
		Require( prop.SetGrant( owner, builder, locks, true, window ) == ShareResult.Granted, "Distinct adjacent account IDs" );
		Require( !new PropPolicy( owner ).Can( builder, locks, window ), "No grant inherited by a new prop" );
		Require( prop.SetGrant( builder, 3, locks, true, window ) == ShareResult.Denied, "No onward delegation" );
		Require( prop.SetGrant( builder, builder, locks, false, default ) == ShareResult.Denied, "Only owner may revoke" );
		foreach ( var action in new[] { PropAction.Edit, PropAction.Delete, PropAction.Duplicate, (PropAction)(-1) } )
		{
			Require( prop.SetGrant( owner, builder, action, true, window ) == ShareResult.Denied, $"Cannot grant {action}" );
			Require( !prop.Can( builder, action, window ), $"No implied {action}" );
		}
		Require( prop.Can( builder, locks, window ), "Denied edits preserve the original grant" );
		prop.MarkPaid();
		Require( prop.SetGrant( owner, builder, locks, true, window ) == ShareResult.Denied, "Paid prop cannot be reshared" );
		Require( !prop.Shared && !prop.Can( builder, locks, window ), "Payment permanently removes grants" );
	}

	static void IndependentDeadlines()
	{
		var prop = new PropPolicy( 1 );
		const PropAction locks = PropAction.AxisLocks, collisions = PropAction.Collisions;
		var start = new ShareWindow( 100, 10, 1 );
		Require( prop.SetGrant( 1, 2, locks, true, start ) == ShareResult.Granted, "Initial lock grant" );
		Require( prop.SetGrant( 1, 2, collisions, true, start with { Now = 102 } ) == ShareResult.Granted, "Later collision grant" );
		Require( prop.SetGrant( 1, 2, locks, true, start with { Now = 105 } ) == ShareResult.Renewed, "Renew at capacity" );
		var edge = start with { Now = 112 };
		Require( !prop.Can( 2, collisions, edge ) && prop.Can( 2, locks, edge ), "Renewal does not extend the other permission" );
		Require( prop.SetGrant( 1, 2, collisions, false, edge ) == ShareResult.Inactive, "Expired action is inactive" );
		Require( prop.SetGrant( 1, 3, locks, true, edge ) == ShareResult.Full, "Remaining grant keeps the slot" );
		Require( prop.Can( 2, locks, start with { Now = 114.999 } ), "Just before renewal expiry" );
		edge = start with { Now = 115 };
		Require( prop.SetGrant( 1, 3, locks, true, edge ) == ShareResult.Granted, "Reuse slot at exact non-stacked expiry" );
		Require( !prop.Can( 2, locks, edge ) && prop.Can( 3, locks, edge ), "No stale access after slot reuse" );
		Require( prop.SetGrant( 1, 2, locks, true, edge with { Limit = 0 } ) == ShareResult.Disabled, "Disable sharing" );
		Require( !prop.Shared && !prop.Can( 3, locks, edge ), "Re-enabling does not restore old grants" );
	}

	static void ClockAndRevocation()
	{
		var prop = new PropPolicy( 1 );
		var start = new ShareWindow( 20, 10, 2 );
		const PropAction locks = PropAction.AxisLocks;
		Require( prop.SetGrant( 1, 2, locks, true, start ) == ShareResult.Granted, "Clock test grant" );
		foreach ( var invalid in new[] {
			start with { Now = 19 }, start with { Now = double.PositiveInfinity }, start with { Now = double.MaxValue },
			start with { Seconds = 0 }, start with { Seconds = 86_401 }, start with { Limit = -1 }, start with { Limit = 65 }
		} )
		{
			Require( !prop.Can( 2, locks, invalid ), $"Invalid decision window {invalid}" );
			Require( prop.SetGrant( 1, 2, locks, true, invalid ) == ShareResult.Denied, $"Invalid renewal {invalid}" );
		}
		Require( prop.Can( 2, locks, start ), "Invalid settings cannot advance clock or evict recipient" );
		Require( prop.SetGrant( 1, 2, locks, false, start with { Now = 19 } ) == ShareResult.Revoked, "Revoke on clock rollback" );
		Require( prop.SetGrant( 1, 2, locks, false, default ) == ShareResult.Inactive, "Repeat revoke is idempotent" );
		Require( !prop.Shared && !prop.Can( 2, locks, start ), "Recovered clock cannot restore revoked grant" );
	}
}
