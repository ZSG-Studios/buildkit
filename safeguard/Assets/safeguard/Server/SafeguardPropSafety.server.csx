/// <summary>
/// Host-only state for one player-made root, added by <see cref="SafeguardPhysics"/> (never saved, cloned or networked).
/// Hears the physgun and carry events Sandbox sends to the held root and clamps throws. Collisions are fed to it:
/// Steam's scripts cannot name the engine's collision type. The ghost itself is the networked tag <see cref="SafeguardPhysics.GhostTag"/>, so clients need no copy of this.
/// </summary>

public sealed class SafeguardPropSafety : Component, IPhysgunEvent, ICarryEvent
{
	public int Holders;
	public bool SpawnCheck = true;
	public bool Ghosted;
	public string GhostReason;
	public RealTimeSince SinceGhosted;
	public RealTimeSince SinceAdopted;
	public RealTimeSince SinceReleased = 1000;
	public int Collisions;
	public long Order;

	/// <summary>Host: a physgun or carry holds this root, from Sandbox's synced grab state (set every tick).</summary>
	public bool HeldBySync;

	public bool Held => Holders > 0 || HeldBySync;

	protected override void OnAwake()
	{
		Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved | ComponentFlags.NotCloned | ComponentFlags.Hidden;
	}

	public void OnPhysgunPickup() => Holders++;

	public void OnPhysgunDrop() => Release();

	public void OnCarryPickup( Player player ) => Holders++;

	public void OnCarryDrop( Player player, bool thrown ) => Release();

	private void Release()
	{
		Holders = Math.Max( 0, Holders - 1 );
		SinceReleased = 0;
	}

	/// <summary>Host: forget holders when nobody has handled the root for a while (a missed drop event).</summary>
	public void ForgetStaleHolders()
	{
		if ( Holders > 0 && DamageBlame.GetThrownVelocity( GameObject ) is null ) Holders = 0;
	}

	/// <summary>Collisions of this object in the current window, and how many were with each other root.</summary>
	public int Own;
	public readonly Dictionary<GameObject, int> Touched = new();

	/// <summary>Count one collision start of this object with another.</summary>
	public void Collided( GameObject other )
	{
		if ( !Networking.IsHost || !Active || Scene != Game.ActiveScene || Own == int.MaxValue ) return;
		Own++;
		if ( !other.IsValid() ) return;
		if ( Touched.Count >= 256 ) Touched.Clear();
		Touched.TryGetValue( other.Root, out var count );
		Touched[other.Root] = count + 1;
	}

	/// <summary>Optional feed from a host game that hears collisions itself. It is checked whether or not
	/// CollisionSpam is on, and replaces this object's own count.</summary>
	public void RecordCollision()
	{
		if ( Networking.IsHost && Active && Scene == Game.ActiveScene && Collisions < int.MaxValue ) Collisions++;
	}
}
