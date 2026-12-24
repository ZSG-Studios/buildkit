/// <summary>Keep a host ledger in the active game scene. A save load or map change can clear the scene and
/// keep its systems, so a ledger created once is not enough.</summary>
public sealed class SafeguardStartup : GameObjectSystem
{
	System.IDisposable startup;
	SafeguardHost host;

	public SafeguardStartup( Scene scene ) : base( scene )
	{
		// An editor scene never starts, and a hook kept there goes stale when the scripts are rebuilt.
		if ( scene.IsEditor ) return;
		Arm();
	}

	// The engine holds this hook only while there is nothing to keep it company: a script reload drops a hook.
	// What it creates rests it from its own update and arms it again when destroyed.
	public void Arm()
	{
		if ( startup == null && !Scene.IsEditor && !Scene.IsDestroyed )
			startup = Scene.AddHook( GameObjectSystem.Stage.StartUpdate, -100, Ensure, "Safeguard", "Host ledger" );
	}

	public void Rest()
	{
		startup?.Dispose();
		startup = null;
	}

	void Ensure()
	{
		if ( Scene != Game.ActiveScene || Scene.IsEditor || Scene.IsDestroyed || !Networking.IsHost ) return;
		if ( !host.IsValid() || host.GameObject.IsDestroyed ) host = SafeguardHost.For( Scene );
	}

	public override void Dispose()
	{
		startup?.Dispose();
		startup = null;
		base.Dispose();
	}
}
