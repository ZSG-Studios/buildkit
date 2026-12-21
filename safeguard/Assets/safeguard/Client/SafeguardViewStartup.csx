/// <summary>Wait for the game scene to become active, then release the startup hook.</summary>
public sealed class SafeguardViewStartup : GameObjectSystem
{
	System.IDisposable startup;

	public SafeguardViewStartup( Scene scene ) : base( scene )
	{
		startup = scene.AddHook( GameObjectSystem.Stage.StartUpdate, -100, Begin, "Safeguard", "Local view" );
	}

	void Begin()
	{
		if ( Scene != Game.ActiveScene || Scene.IsEditor || Scene.IsDestroyed ) return;
		SafeguardGhostView.For( Scene );
		startup?.Dispose();
		startup = null;
	}
}
