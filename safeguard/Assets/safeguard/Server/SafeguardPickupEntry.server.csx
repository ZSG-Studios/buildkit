/// <summary>Host pickup hooks. The caller owns the inventory transaction and expiry journal.</summary>
public sealed class SafeguardPickupEntry
{
	public GameObject Root;
	public string Kind;
	public System.Func<GameObject, bool> Absorb;
	public System.Action<string> Expire;
	public RealTimeSince Age;
}
