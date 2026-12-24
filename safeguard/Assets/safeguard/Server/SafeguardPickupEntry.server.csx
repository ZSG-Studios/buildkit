/// <summary>A game's side of a pickup. Override it and pass it to RegisterPickup. It is an object so a script
/// reload moves it to the rebuilt code.</summary>
public class SafeguardPickupHooks
{
	/// <summary>Take the other root's contents and return true. Safeguard then destroys it.</summary>
	public virtual bool Absorb( GameObject other ) => false;
	/// <summary>Record the loss before Safeguard destroys the pickup. Throw to keep it.</summary>
	public virtual void Expire( string reason ) { }
}

/// <summary>Holds callbacks registered as delegates. A script reload can drop them.</summary>
public sealed class SafeguardPickupDelegates : SafeguardPickupHooks
{
	readonly bool journalled;
	System.Func<GameObject, bool> absorb;
	System.Action<string> expire;

	public SafeguardPickupDelegates( System.Func<GameObject, bool> absorb, System.Action<string> expire )
	{
		this.absorb = absorb;
		this.expire = expire;
		journalled = expire is not null;
	}

	public override bool Absorb( GameObject other ) => absorb?.Invoke( other ) == true;

	public override void Expire( string reason )
	{
		if ( journalled && expire is null ) throw new System.InvalidOperationException( "the expiry record was lost by a script reload" );
		expire?.Invoke( reason );
	}
}

/// <summary>Host pickup hooks. The caller owns the inventory transaction and expiry journal.</summary>
public sealed class SafeguardPickupEntry
{
	public GameObject Root;
	public string Kind;
	public SafeguardPickupHooks Hooks;
	public RealTimeSince Age;
	/// <summary>After a failed expiry record, the earliest time to try again.</summary>
	public double RetryAt;
}
