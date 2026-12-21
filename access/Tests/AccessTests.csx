/// <summary>Standalone Access timing, host refusal and native inventory smoke tests.</summary>
public static class AccessTests
{
	public static string Run()
	{
		var check = new AccessFixtureCheck();
		var caller = Connection.Local;
		var step = AccessHooks.State().Step;
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || caller is null || step is null || !player.IsValid() )
			return "Access tests require a local host pawn and installed Access hooks.";

		CheckTiming( check );
		var holder = new GameObject( false, "access_test_inactive" );
		try
		{
			var pick = holder.AddComponent<AccessLockpickWeapon>();
			var hack = holder.AddComponent<AccessHackpadWeapon>();
			var unrelated = holder.AddComponent<Toolgun>();
			check.Equal( -1f, step( pick, null, true ), "missing caller cannot start lockpick" );
			check.Equal( -1f, step( hack, null, true ), "missing caller cannot start hackpad" );
			check.Equal( -1f, step( null, caller, true ), "missing weapon is refused" );
			check.Equal( -1f, step( unrelated, caller, true ), "Toolgun cannot start Access" );
			check.Equal( -1f, step( pick, caller, true ), "inactive lockpick is refused" );
			check.Equal( -1f, step( hack, caller, true ), "inactive hackpad is refused" );
			CheckInventory( check, player, caller, step );
		}
		finally { if ( holder.IsValid() ) holder.DestroyImmediate(); }
		return check.Result();
	}

	static void CheckInventory( AccessFixtureCheck check, Player player, Connection caller,
		System.Func<BaseSandboxWeapon, Connection, bool, float> step )
	{
		var inv = player.GetComponent<PlayerInventory>();
		var original = inv.IsValid() ? inv.ActiveWeapon : null;
		if ( !inv.IsValid() || !original.IsValid() || Connection.All.Count() != 1 ||
			player.Network.Owner != caller || caller.Down( "attack1" ) || caller.Down( "reload" ) ||
			inv.GetWeapon<AccessLockpickWeapon>().IsValid() || inv.GetWeapon<AccessHackpadWeapon>().IsValid() )
		{
			check.True( false, "inventory check requires disposable solo host with idle input and no fixture weapons" );
			return;
		}

		AccessLockpickWeapon pick = null;
		AccessHackpadWeapon hack = null;
		try
		{
			check.True( inv.Pickup( "access/weapons/lockpick.prefab", false ), "native pickup accepts the authored lockpick" );
			pick = inv.GetWeapon<AccessLockpickWeapon>();
			check.True( inv.Pickup( "access/weapons/hackpad.prefab", false ), "native pickup accepts the authored hackpad" );
			hack = inv.GetWeapon<AccessHackpadWeapon>();
			check.True( pick.IsValid() && hack.IsValid() && pick.Id != hack.Id, "both standalone weapons are in the inventory" );
			if ( !pick.IsValid() || !hack.IsValid() ) return;

			inv.SwitchWeapon( pick );
			check.True( inv.ActiveWeapon == pick && pick.Active, "native inventory equips lockpick" );
			inv.SwitchWeapon( hack );
			check.True( inv.ActiveWeapon == hack && hack.Active && !pick.Active, "native switch holsters lockpick and equips hackpad" );
			check.Equal( -1f, step( pick, caller, true ), "a holstered lockpick cannot submit a held action" );
			check.Equal( 0f, step( pick, caller, false ), "lockpick host release remains accepted after holster" );

			inv.SwitchWeapon( original );
			check.True( inv.ActiveWeapon == original && !hack.Active, "native switch holsters hackpad and restores previous weapon" );
			check.Equal( -1f, step( hack, caller, true ), "a holstered hackpad cannot submit a held action" );
			check.Equal( 0f, step( hack, caller, false ), "hackpad host release remains accepted after holster" );
		}
		finally
		{
			if ( inv.IsValid() && original.IsValid() && inv.ActiveWeapon != original ) inv.SwitchWeapon( original );
			if ( pick.IsValid() && !pick.GameObject.IsDestroyed ) pick.GameObject.DestroyImmediate();
			if ( hack.IsValid() && !hack.GameObject.IsDestroyed ) hack.GameObject.DestroyImmediate();
			check.True( inv.IsValid() && inv.ActiveWeapon == original &&
				!inv.GetWeapon<AccessLockpickWeapon>().IsValid() && !inv.GetWeapon<AccessHackpadWeapon>().IsValid(),
				"fixture removes its own weapons and restores the previous active item" );
		}
	}

	static void CheckTiming( AccessFixtureCheck check )
	{
		Complete( check, false, 12 );
		Complete( check, true, 20 );

		var cancelled = new AccessHold();
		check.True( Progress( cancelled.Advance( 10, false ) ), "release case starts" );
		cancelled.Cancel();
		check.Equal( -1f, cancelled.Advance( 10.25, false ), "release retires the attempt instead of resuming it" );

		var stale = new AccessHold();
		check.True( Progress( stale.Advance( 20, true ) ), "stale case starts" );
		check.Equal( -1f, stale.Advance( 20.41, true ), "a missed heartbeat invalidates the attempt" );
		check.Equal( -1f, stale.Advance( 20.5, true ), "a late heartbeat cannot resurrect a stale attempt" );

		var swapped = new AccessHold();
		check.True( Progress( swapped.Advance( 30, false ) ), "tool switch case starts" );
		check.Equal( -1f, swapped.Advance( 30.25, true ), "switching tool kind rejects an in-flight attempt" );
		check.Equal( -1f, swapped.Advance( 30.3, false ), "returning to the old tool cannot finish that attempt" );

		var reversed = new AccessHold();
		check.True( Progress( reversed.Advance( 40, true ) ), "clock rollback case starts" );
		check.Equal( -1f, reversed.Advance( 39.95, true ), "host clock rollback cancels progress" );
		check.Equal( -1f, new AccessHold().Advance( double.NaN, false ), "invalid host time refuses" );
		check.Equal( -1f, new AccessHold().Advance( double.PositiveInfinity, true ), "infinite host time refuses" );

		var eye = new Vector3( 10, 20, 30 );
		check.True( AccessServer.InReach( eye, eye + Vector3.Forward * 96f ), "the exact 96-unit boundary is reachable" );
		check.True( !AccessServer.InReach( eye, eye + Vector3.Forward * 96.125f ), "past 96 units is refused" );
		check.True( !AccessServer.InReach( eye, new Vector3( float.NaN, 0, 0 ) ) &&
			!AccessServer.InReach( new Vector3( 0, float.PositiveInfinity, 0 ), eye ),
			"nonfinite hit coordinates and nonfinite eye positions both refuse" );
	}

	static void Complete( AccessFixtureCheck check, bool electronic, int quarters )
	{
		var name = electronic ? "hackpad" : "lockpick";
		var hold = new AccessHold();
		var first = hold.Advance( 100, electronic );
		check.True( Progress( first ), name + " starts without completing" );
		var prior = first;
		var monotonic = true;
		for ( var i = 1; i < quarters; i++ )
		{
			var next = hold.Advance( 100 + i * 0.25, electronic );
			monotonic &= Progress( next ) && next >= prior;
			prior = next;
		}
		check.True( monotonic, name + " stays in progress through the last early heartbeat" );
		check.Equal( 1f, hold.Advance( 100 + quarters * 0.25, electronic ), name + " completes at its exact duration" );
		check.Equal( -1f, hold.Advance( 100 + quarters * 0.25 + 0.125, electronic ), name + " completion cannot be replayed" );
	}

	static bool Progress( float progress ) => progress > 0f && progress < 1f;
}

public sealed class AccessFixtureCheck
{
	readonly List<string> failures = new();
	public void True( bool condition, string message )
	{
		if ( !condition ) failures.Add( message );
	}
	public void Equal( float expected, float actual, string message )
	{
		if ( expected != actual ) failures.Add( message + ": expected " + expected + ", got " + actual );
	}
	public string Result() => string.Join( "; ", failures );
}
