//
// Host only: this file runs on the host and is never sent to clients.
// Destructible parts. Off unless the server owner turns it on.
//

new CircuitDamageHost().Bind();

/// <summary>Choices a server owner saved outside server code. Set Saved to have them read at each hit.</summary>
public class CircuitDamageSaved
{
	public virtual void Apply( CircuitDamageSettings settings, string id ) { }
}

/// <summary>
/// The server owner's choice, off by default. A part's health is <see cref="Health"/> for its type
/// times <see cref="Multiplier"/>.
/// </summary>
public sealed class CircuitDamageSettings
{
	static readonly CircuitDamageSettings state = new();
	public static CircuitDamageSettings State() => state;


	public CircuitDamageSaved Saved { get; set; }

	bool enabled;

	/// <summary>Whether parts can be damaged and destroyed at all.</summary>
	public bool Enabled
	{
		get => enabled;
		set
		{
			// Weapons and blasts find a part only through the Extender's compiled damageable.
			if ( value && !enabled && Game.TypeLibrary.GetType( "Buildkit.Extender.ScriptDamageable" ) is null )
				Log.Info( "Circuit: destructible parts are on, but weapons and explosions cannot hit parts without Sandbox Extender." );
			enabled = value;
		}
	}

	float multiplier = 1;

	/// <summary>Scales every part's health, 0.01 to 1000.</summary>
	public float Multiplier
	{
		get => multiplier;
		set => multiplier = float.IsFinite( value ) ? Math.Clamp( value, 0.01f, 1000 ) : 1;
	}

	/// <summary>Health for one part type by catalog id, replacing the default for it.</summary>
	public readonly Dictionary<string, float> Overrides = new();

	/// <summary>The health of a part type before the multiplier.</summary>
	public float Health( string id )
	{
		var own = id is null ? 0 : Overrides.GetValueOrDefault( id );
		return float.IsFinite( own ) && own > 0 ? own : Default( id );
	}

	/// <summary>Door hardware is toughest, then machines, then panels and small parts.</summary>
	public static float Default( string id )
	{
		if ( id is null ) return 100;
		if ( id == "input.keypad" || id == "control.door" ) return 250;
		if ( id.StartsWith( "physics." ) ) return 150;
		if ( id.StartsWith( "display." ) ) return 60;
		if ( id.StartsWith( "gate." ) ) return 50;
		return 100;
	}

	public void Reset()
	{
		Enabled = false;
		Multiplier = 1;
		Overrides.Clear();
	}
}

/// <summary>
/// Takes hits on parts. Safeguard and games can cancel or change each one through the engine's
/// damage events. A part at zero is removed as the remover tool would remove it, so its wires and
/// host state go with it.
/// </summary>
public sealed class CircuitDamageHost : CircuitDamageApi
{
	// Damage taken, by part. Not saved: a copy or a loaded part starts whole.
	static readonly Dictionary<Guid, float> taken = new();

	public void Bind() => CircuitDamageHooks.State().Host = this;

	/// <summary>The damage a part has taken.</summary>
	public static float Taken( CircuitComponent part ) =>
		part.IsValid() ? taken.GetValueOrDefault( part.Id ) : 0;

	/// <summary>
	/// Whether this part is one damage may break. A fading door added to a prop is the prop's
	/// business, and so is a part whose object takes damage itself. Door lock hardware is fitted to a
	/// door it must never destroy, so only the fitting breaks.
	/// </summary>
	public static bool Destructible( CircuitComponent part )
	{
		if ( !part.IsValid() || part.GameObject.IsDestroyed || part is CircuitFadingDoor ) return false;
		if ( part is CircuitDoorDevice ) return true;
		if ( part.GameObject.GetComponent<Prop>( true ).IsValid() ) return false;
		foreach ( var other in part.GameObject.Components.GetAll( FindMode.EverythingInSelf ) )
			if ( other != part && other is Component.IDamageable && !CircuitDamageHooks.State().Owns( other ) ) return false;
		return true;
	}

	public override void Hit( CircuitComponent part, DamageInfo damage )
	{
		var settings = CircuitDamageSettings.State();
		if ( Networking.IsHost && part.IsValid() ) settings.Saved?.Apply( settings, part.CatalogId );
		if ( !Networking.IsHost || !settings.Enabled || damage is null || !Destructible( part ) ) return;

		var hit = new Component.IDamageable.DamageEvent
		{
			Victim = part.GameObject,
			DamageInfo = damage,
			Instigator = damage.Attacker,
			AcceptedDamage = damage.Damage
		};
		part.Scene.RunEvent<Component.IDamageable.IEvents>( x => x.OnDamaging( hit ) );
		if ( hit.Cancelled || !float.IsFinite( hit.AcceptedDamage ) || hit.AcceptedDamage <= 0 || !Destructible( part ) ) return;

		var total = Taken( part ) + hit.AcceptedDamage;

		var id = part.Id;
		taken[id] = total;
		if ( total < settings.Health( part.CatalogId ) * settings.Multiplier ) return;

		if ( part is CircuitDoorDevice door )
		{
			// A door that cannot be let go of yet (open, or the unlock refused) breaks on a later hit.
			if ( Break( door ) ) taken.Remove( id );
			return;
		}

		taken.Remove( id );
		part.GameObject.Destroy();
	}

	// Take the fitting off the door and leave the door, unlocked if the lock was this fitting's.
	static bool Break( CircuitDoorDevice door )
	{
		var root = door.GameObject;
		var writer = door.MapInstaller != Guid.Empty ? Connection.Find( door.MapInstaller ) : door.Owner;
		if ( writer is not null && door.HoldsLock( writer ) && CircuitDoorApi.Locked( root ) &&
			!CircuitDoorAdapterHost.State().SetFittingLock( door, writer, false ) ) return false;
		if ( !CircuitDoorApi.Detach( root ) ) return false;
		door.Enabled = false;
		door.Destroy();
		if ( root.IsValid() && !root.IsDestroyed && root.Network.Active ) root.Network.Refresh();
		return true;
	}
}
