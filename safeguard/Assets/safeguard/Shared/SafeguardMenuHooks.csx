/// <summary>The host side of the Utilities menu. An object, not a delegate: a script reload moves it to
/// the rebuilt code, but drops a stored delegate that names a script type.</summary>
public class SafeguardMenuApi
{
	public virtual string Handle( Connection caller, SafeguardRequest request ) => null;
}

/// <summary>Host-only handler bound at script startup. Clients have none.</summary>
public sealed class SafeguardMenuHooks
{
	internal SafeguardMenuApi Host;
}
