/// <summary>Wait for the game scene to become active, then release the startup hook.</summary>
public sealed class SafeguardStartup : GameObjectSystem
{
	System.IDisposable startup;

	public SafeguardStartup( Scene scene ) : base( scene )
	{
		startup = scene.AddHook( GameObjectSystem.Stage.StartUpdate, -100, Begin, "Safeguard", "Host ledger" );
	}

	void Begin()
	{
		if ( Scene != Game.ActiveScene || Scene.IsEditor || Scene.IsDestroyed ) return;
		if ( Networking.IsHost ) SafeguardHost.For( Scene );
		startup?.Dispose();
		startup = null;
	}
}
