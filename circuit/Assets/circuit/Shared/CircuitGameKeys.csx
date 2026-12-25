/// <summary>
/// The keys a host game wants for Circuit. Its own script sets <see cref="CircuitGameKeyHooks.Game"/>; in normal Sandbox
/// nothing does, and Circuit keeps its own keys. What the game answers, a key or
/// empty, comes before the player's own changed key, which stays saved and applies again where no game answers.
/// </summary>
public class CircuitGameKeys
{
	/// <summary>Null: the game says nothing. Empty: the game turns this key off. Otherwise a key name.</summary>
	public virtual string Get( string id ) => null;
}

public sealed class CircuitGameKeyHooks
{
	static readonly CircuitGameKeyHooks state = new();
	public static CircuitGameKeyHooks State() => state;
	public CircuitGameKeys Game { get; set; }

	/// <summary>The game's word on "help", "wire_keep", "wire_next" or "wire_close": null, empty or a usable key. An unusable name counts as null.</summary>
	public string Get( string id )
	{
		var value = Game?.Get( id )?.Trim();
		return value is null || value.Length == 0 || CircuitWireKeys.Accepts( value ) ? value : null;
	}
}
