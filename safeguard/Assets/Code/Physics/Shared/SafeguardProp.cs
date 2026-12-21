namespace Buildkit.Safeguard;

/// <summary>
/// Host-only state for one player-made root, added by <see cref="SafeguardPhysics"/> (never saved, cloned or networked).
/// Hears the physgun and carry events Sandbox sends to the held root, counts collisions for the spam guard and clamps
/// throws. The ghost itself is the networked tag <see cref="SafeguardPhysics.GhostTag"/>, so clients need no copy of this.
/// </summary>
[Hide]
public sealed class SafeguardProp : Component, IPhysgunEvent, ICarryEvent, Component.ICollisionListener
{
	internal int Holders;
	internal bool SpawnCheck = true;
	internal bool Ghosted;
	internal string GhostReason;
	internal RealTimeSince SinceGhosted;
	internal RealTimeSince SinceAdopted;
	internal RealTimeSince SinceReleased = 1000;
	internal int Collisions;
	internal long Order;

	/// <summary>Host: a physgun or carry holds this root, from Sandbox's synced grab state (set every tick).</summary>
	internal bool HeldBySync;

	internal bool Held => Holders > 0 || HeldBySync;

	protected override void OnAwake()
	{
		Flags |= ComponentFlags.NotNetworked | ComponentFlags.NotSaved | ComponentFlags.NotCloned | ComponentFlags.Hidden;
	}

	void IPhysgunEvent.OnPhysgunPickup() => Holders++;

	void IPhysgunEvent.OnPhysgunDrop() => Release();

	void ICarryEvent.OnCarryPickup( Player player ) => Holders++;

	void ICarryEvent.OnCarryDrop( Player player, bool thrown ) => Release();

	private void Release()
	{
		Holders = Math.Max( 0, Holders - 1 );
		SinceReleased = 0;
	}

	/// <summary>Host: forget holders when nobody has handled the root for a while (a missed drop event).</summary>
	internal void ForgetStaleHolders()
	{
		if ( Holders > 0 && DamageBlame.GetThrownVelocity( GameObject ) is null ) Holders = 0;
	}

	void Component.ICollisionListener.OnCollisionStart( Collision collision )
	{
		if ( Networking.IsHost ) Collisions++;
	}
}
