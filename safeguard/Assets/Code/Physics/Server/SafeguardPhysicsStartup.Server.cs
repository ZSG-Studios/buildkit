namespace Buildkit.Safeguard;

/// <summary>Loads the prop safety rules when the dedicated host builds its scene.</summary>
internal sealed class SafeguardPhysicsStartup : GameObjectSystem<SafeguardPhysicsStartup>, ISceneStartup
{
	public SafeguardPhysicsStartup( Scene scene ) : base( scene ) { }

	void ISceneStartup.OnHostInitialize()
	{
		if ( Game.IsOnMenu ) return;
		var ok = SafeguardPhysicsPolicy.Reload( out var message );
		if ( ok ) Log.Info( $"[safeguard.physics] {message}" );
		else Log.Warning( $"[safeguard.physics] {message}" );
	}
}
