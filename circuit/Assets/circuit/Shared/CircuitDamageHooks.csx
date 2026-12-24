public class CircuitDamageApi
{
	public virtual void Hit( CircuitComponent part, DamageInfo damage ) { }
}

/// <summary>
/// What weapons and blasts can hit on a part. A script cannot implement Component.IDamageable on the engine players
/// have, so the Extender part supplies this with a compiled component (circuit/extender/damage.txt).
/// </summary>
public class CircuitDamageTarget
{
	public virtual void Attach( CircuitComponent part ) { }

	/// <summary>Whether this component is the one a target added, not something else that takes damage.</summary>
	public virtual bool Owns( Component component ) => false;
}

/// <summary>
/// Where a part hands a hit to the host. Server/CircuitDamage.server.csx fills it in; clients
/// never have that file.
/// </summary>
public sealed class CircuitDamageHooks
{
	static readonly CircuitDamageHooks state = new();
	public static CircuitDamageHooks State() => state;

	public CircuitDamageApi Host { get; set; }
	public void Hit( CircuitComponent part, DamageInfo damage ) => Host?.Hit( part, damage );

	public CircuitDamageTarget Target { get; set; }
	public void Attach( CircuitComponent part ) => Target?.Attach( part );
	public bool Owns( Component component ) => Target?.Owns( component ) ?? false;
}
