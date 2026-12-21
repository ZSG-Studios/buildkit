namespace Buildkit.Safeguard;

/// <summary>
/// A world pickup managed by Safeguard. Implement this interface on a component
/// of the pickup's root and call <see cref="SafeguardPhysics.RegisterPickup"/> once on the host after spawning it.
/// Prop safety then keeps it non-solid to players (touch triggers still fire), stops it hurting anyone, caps its speed,
/// merges pickups of the same kind that land close together, caps how many share an area and despawns old ones.
/// Every call below is made on the host only.
/// </summary>
public interface ISafeguardPickup
{
	/// <summary>Pickups merge only with the same kind (for example "cash").</summary>
	string PickupKind { get; }

	/// <summary>
	/// Host: move <paramref name="other"/>'s contents (same kind, nearby) into this pickup and return true; prop safety
	/// then destroys <paramref name="other"/> without calling its <see cref="OnPickupExpired"/>. Return false to keep both.
	/// </summary>
	bool TryAbsorb( ISafeguardPickup other );

	/// <summary>Host: prop safety is about to destroy this pickup (too old, or over the area or server cap). Journal it here.</summary>
	void OnPickupExpired( string reason );
}
