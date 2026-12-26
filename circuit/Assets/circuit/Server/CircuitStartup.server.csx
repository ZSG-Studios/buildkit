//
// Host only. Gives each game scene its runner.
//

/// <summary>
/// The runner keeps Circuit's published services fresh, and Access asks them about doors on a server where no
/// Circuit part was ever placed. A script reload drops a hook but keeps a component, so this only makes the
/// runner and then rests.
/// </summary>
public sealed class CircuitStartup : GameObjectSystem
{
	System.IDisposable startup;

	public CircuitStartup( Scene scene ) : base( scene )
	{
		// An editor scene never starts.
		if ( !scene.IsEditor ) Arm();
	}

	public void Arm()
	{
		if ( startup == null && !Scene.IsEditor && !Scene.IsDestroyed )
			startup = Scene.AddHook( GameObjectSystem.Stage.StartUpdate, 0, Ensure, "Circuit", "Runner" );
	}

	void Ensure()
	{
		if ( Scene != Game.ActiveScene || !Networking.IsHost ) return;

		CircuitTickRunner.Ensure( Scene );
		startup?.Dispose();
		startup = null;
	}

	public override void Dispose()
	{
		startup?.Dispose();
		startup = null;
		base.Dispose();
	}
}
