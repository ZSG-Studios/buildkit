/// <summary>Keep the local view in the active game scene, also after a load that clears the scene.</summary>
public sealed class SafeguardViewStartup : GameObjectSystem
{
	System.IDisposable startup;
	SafeguardGhostView view;

	public SafeguardViewStartup( Scene scene ) : base( scene )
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
			startup = Scene.AddHook( GameObjectSystem.Stage.StartUpdate, -100, Ensure, "Safeguard", "Local view" );
	}

	public void Rest()
	{
		startup?.Dispose();
		startup = null;
	}

	void Ensure()
	{
		if ( Scene != Game.ActiveScene || Scene.IsEditor || Scene.IsDestroyed ) return;
		if ( !view.IsValid() ) view = SafeguardGhostView.For( Scene );
	}

	public override void Dispose()
	{
		startup?.Dispose();
		startup = null;
		base.Dispose();
	}
}
