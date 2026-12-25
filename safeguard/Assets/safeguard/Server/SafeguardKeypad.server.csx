new SafeguardKeypad().Publish();

/// <summary>Optional host service. No scene or player survives the individual call.</summary>
public sealed class SafeguardKeypad
{
	public void Publish()
	{
		System.Func<Connection, GameObject, bool> grant = ( Connection caller, GameObject target ) => Allows( caller, target );
		Game.Scripting.Globals.Set( "buildkit.safeguard.v1.keypad", grant );
		// Asked by Circuit before a Lockpick or Hackpad opens another player's lock.
		System.Func<Connection, GameObject, bool> pick = ( Connection caller, GameObject target ) => MayPick( caller, target );
		Game.Scripting.Globals.Set( "buildkit.safeguard.v1.pick", pick );
	}

	bool Allows( Connection caller, GameObject target ) => Check( caller, target );

	// With LockPicking off, only the host, admins and players with edit rights pick another player's lock.
	static bool MayPick( Connection caller, GameObject target )
	{
		if ( caller is null || !target.IsValid() ) return false;
		var host = SafeguardHost.For( target.Scene );
		if ( !host.IsValid() || host.LockPicking || caller.IsHost || Permissions.Has( caller, Permissions.Admin ) ) return true;
		if ( host.AllowsExisting( caller, target, SafeguardAction.Edit ) ) return true;
		// The ledger cannot vouch for a build whose parts changed. Its owner keeps it.
		var item = target.Components.Get<Ownable>( FindMode.Enabled | FindMode.Disabled | FindMode.InSelf | FindMode.InAncestors );
		return host.Owner( target ) is null && item.IsValid() && item.Owner == caller;
	}

	static bool Check( Connection caller, GameObject target )
	{
		if ( !Networking.IsHost || !target.IsValid() || target.IsDestroyed || !target.Active ) return false;
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() || scene.IsDestroyed || scene.IsEditor || target.Scene != scene ) return false;
		var host = scene.GetAllComponents<SafeguardHost>().FirstOrDefault( x => x.IsValid() && x.Active && !x.GameObject.IsDestroyed );
		return host.IsValid() && host.AllowsKeypad( caller, target );
	}
}
