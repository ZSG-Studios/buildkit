new SafeguardKeypad().Publish();

/// <summary>Optional host service. No scene or player survives the individual call.</summary>
public sealed class SafeguardKeypad
{
	public void Publish()
	{
		System.Func<Connection, GameObject, bool> grant = ( Connection caller, GameObject target ) => Allows( caller, target );
		Game.Scripting.Globals.Set( "buildkit.safeguard.v1.keypad", grant );
	}

	bool Allows( Connection caller, GameObject target ) => Check( caller, target );

	static bool Check( Connection caller, GameObject target )
	{
		if ( !Networking.IsHost || !target.IsValid() || target.IsDestroyed || !target.Active ) return false;
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() || scene.IsDestroyed || scene.IsEditor || target.Scene != scene ) return false;
		var host = scene.GetAllComponents<SafeguardHost>().FirstOrDefault( x => x.IsValid() && x.Active && !x.GameObject.IsDestroyed );
		return host.IsValid() && host.AllowsKeypad( caller, target );
	}
}
