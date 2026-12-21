namespace Buildkit.Safeguard;

/// <summary>One instance per spawned object. No grants or payment state are copied into a paste.</summary>
public sealed class PropPolicy( long owner )
{
	public long Owner { get; } = owner;
	public bool Paid { get; private set; }
	private PropShares shares;

	public bool Can( long actor, PropAction action, ShareWindow window )
	{
		if ( actor <= 0 || Owner <= 0 || action is < PropAction.Edit or > PropAction.Duplicate ) return false;
		if ( Paid && action is PropAction.Delete or PropAction.Duplicate ) return false;
		return actor == Owner || shares?.Allows( actor, action, window ) == true;
	}

	public ShareResult SetGrant( long actor, long recipient, PropAction action, bool allow, ShareWindow window )
	{
		if ( Paid || actor != Owner ) return ShareResult.Denied;
		return (shares ??= new PropShares( Owner )).Set( actor, recipient, action, allow, window );
	}

	public void RefreshShares( ShareWindow window ) => shares?.Refresh( window );
	public bool Shared => shares?.Any == true;

	public void RevokeAll( long actor )
	{
		if ( actor == Owner ) shares?.Clear();
	}

	public void MarkPaid()
	{
		Paid = true;
		shares = null;
	}

	public static bool Fits( int used, int added, int max ) =>
		used >= 0 && added >= 0 && used <= max && added <= max - used;
}
