/// <summary>Keep the existing permission ledger local to its scene. Never create one during a rights check.</summary>
public sealed class BuildkitSafeguardStartup : GameObjectSystem
{
	SafeguardHost host;
	bool retired;

	// The guards and the Access bridge hold delegates, which a script reload kills for good. Install them again for every new scene.
	public BuildkitSafeguardStartup( Scene scene ) : base( scene )
	{
		if ( scene.IsEditor ) return;
		BuildkitSafeguardBridge.Install();
		BuildkitAccessBridge.Install();
	}

	public SafeguardHost Current()
	{
		if ( retired || !Networking.IsHost || Scene != Game.ActiveScene || Scene.IsEditor || Scene.IsDestroyed ) return null;
		if ( !host.IsValid() || host.GameObject.IsDestroyed )
			host = Scene.GetAllComponents<SafeguardHost>().FirstOrDefault( x => x.IsValid() && !x.GameObject.IsDestroyed );
		return host.IsValid() && host.Active && host.Scene == Scene ? host : null;
	}

	public override void Dispose()
	{
		retired = true;
		host = null;
		base.Dispose();
	}
}
