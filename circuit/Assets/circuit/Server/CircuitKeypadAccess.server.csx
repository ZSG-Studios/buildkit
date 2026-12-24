/// <summary>A game's keypad approval. False refuses.</summary>
public class CircuitKeypadGrant
{
	public virtual bool Grants( Connection caller, GameObject target ) => false;
}

/// <summary>Optional explicit keypad approval. Ordinary build access is insufficient.</summary>
public sealed class CircuitKeypadAccess
{
	CircuitKeypadGrant rule;

	/// <summary>The same approval as an object, which a script reload keeps. <see cref="Install"/> overrides it.</summary>
	public static void Use( CircuitKeypadGrant rule )
	{
		state.revision++;
		state.rule = rule;
	}

	static readonly CircuitKeypadAccess state = new();
	System.Func<Connection, GameObject, bool> grant;
	int revision;
	bool checking;

	public static System.Func<Connection, GameObject, bool> Current() => state.grant;

	public static void Install( System.Func<Connection, GameObject, bool> grant )
	{
		state.revision++;
		state.grant = grant;
	}

	public static bool Allows( Connection caller, GameObject target )
	{
		if ( !Networking.IsHost || caller is null || caller.Id == Guid.Empty || Connection.Find( caller.Id ) != caller ||
			!target.IsValid() || target.IsDestroyed || !target.Active ) return false;
		if ( state.checking )
		{
			state.revision++;
			return false;
		}
		var owner = target.GetComponent<Ownable>()?.Owner;
		if ( owner == caller ) return true;
		var revision = state.revision;
		state.checking = true;
		try
		{
			var rule = state.rule;
			if ( state.grant is null && rule is not null )
				return rule.Grants( caller, target ) && revision == state.revision && target.IsValid() &&
					!target.IsDestroyed && target.Active && target.GetComponent<Ownable>()?.Owner == owner &&
					Connection.Find( caller.Id ) == caller;
			var grant = state.grant ?? Game.Scripting.Globals.Get<System.Func<Connection, GameObject, bool>>( "buildkit.safeguard.v1.keypad", null );
			return grant is not null && grant( caller, target ) && revision == state.revision && target.IsValid() &&
				!target.IsDestroyed && target.Active && target.GetComponent<Ownable>()?.Owner == owner &&
				Connection.Find( caller.Id ) == caller;
		}
		catch ( Exception ) { return false; }
		finally { state.checking = false; }
	}
}
