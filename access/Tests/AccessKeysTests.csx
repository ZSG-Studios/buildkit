/// <summary>Keys prefab, inventory policy and direct host refusals on an idle solo pawn.</summary>
public static class AccessKeysTests
{
	const string Prefab = "access/weapons/keys.prefab";

	public static string Run()
	{
		var turn = AccessKeyHooks.State().Turn;
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || caller is null || turn is null || !player.IsValid() ||
			Connection.All.Count() != 1 || player.Network.Owner != caller || caller.Down( "attack1" ) ||
			caller.Down( "attack2" ) || caller.Down( "reload" ) )
			return "Keys tests require an idle solo host pawn with the Keys hook installed.";

		var inv = player.GetComponent<PlayerInventory>();
		var original = inv.IsValid() ? inv.ActiveWeapon : null;
		if ( !original.IsValid() || inv.GetWeapon<AccessKeysWeapon>().IsValid() || !AccessGameItems.Allows( "keys" ) )
			return "Keys tests require an equipped weapon and Keys available but absent from inventory.";

		var prefab = GameObject.GetPrefab( Prefab );
		if ( !prefab.IsValid() || !prefab.GetComponent<AccessKeysWeapon>( true ).IsValid() )
			return "Keys prefab must register AccessKeysWeapon on its root.";

		var check = new AccessFixtureCheck();
		try
		{
			foreach ( var locking in new[] { true, false } )
			{
				check.True( !turn( null, caller, locking ), "missing weapon refused" );
				check.True( !turn( original, caller, locking ), "unrelated equipped weapon refused" );
			}

			var release = AccessGameItems.Restrict( new[] { "keys" } );
			try
			{
				check.True( !inv.Pickup( Prefab, false ), "excluded Keys pickup refused" );
				check.True( !inv.GetWeapon<AccessKeysWeapon>().IsValid(), "excluded Keys absent from inventory" );
			}
			finally { release(); }

			check.True( inv.Pickup( Prefab, false ), "Keys pickup restored after exclusion" );
			var keys = inv.GetWeapon<AccessKeysWeapon>();
			check.True( keys.IsValid() && keys.CanSwitchTo(), "authored Keys selectable" );
			if ( !keys.IsValid() ) return check.Result();

			inv.SwitchWeapon( keys );
			check.True( inv.ActiveWeapon == keys && keys.Active, "native inventory equips Keys" );
			check.True( !turn( keys, null, true ), "missing caller refused" );
			check.True( !turn( keys, caller, true ), "lock without primary input refused" );
			check.True( !turn( keys, caller, false ), "unlock without secondary input refused" );

			var restore = AccessGameItems.Restrict( new[] { "keys" } );
			try
			{
				check.True( !keys.CanSwitchTo() && !keys.CanPickup( inv ) && !keys.CanControl( player ),
					"equipped Keys exclusion blocks switching, pickup and remote control" );
				check.True( !turn( keys, caller, true ), "excluded Keys cannot lock" );
				check.True( !turn( keys, caller, false ), "excluded Keys cannot unlock" );
			}
			finally { restore(); }

			check.True( keys.CanSwitchTo(), "Keys selectable after policy release" );
			inv.SwitchWeapon( original );
			check.True( inv.ActiveWeapon == original && !keys.Active, "original weapon restored and Keys holstered" );
			check.True( !turn( keys, caller, true ), "holstered Keys cannot lock" );
			check.True( !turn( keys, caller, false ), "holstered Keys cannot unlock" );
		}
		finally
		{
			var added = inv.IsValid() ? inv.GetWeapon<AccessKeysWeapon>() : null;
			if ( inv.IsValid() && original.IsValid() && inv.ActiveWeapon != original ) inv.SwitchWeapon( original );
			if ( added.IsValid() ) added.GameObject.DestroyImmediate();
		}
		return check.Result();
	}
}
