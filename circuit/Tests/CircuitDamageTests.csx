/// <summary>
/// Destructible parts, hit by the engine's own blast damage: off by default, health per type times
/// the multiplier, Safeguard's fixtures spared and wires gone with a destroyed part.
/// </summary>
public static class CircuitDamageTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var settings = CircuitDamageSettings.State();
		var enabled = settings.Enabled;
		var multiplier = settings.Multiplier;
		var hadDoorHealth = settings.Overrides.ContainsKey( "control.door" );
		var doorHealth = settings.Overrides.GetValueOrDefault( "control.door" );
		try
		{
			var origin = new Vector3( 3500, 3500, 3000 );
			check.True( !new CircuitDamageSettings().Enabled, "damage is off by default" );

			settings.Enabled = false;
			settings.Multiplier = 1;
			var lamp = Place( check, rig, "display.lamp", origin );
			var button = Place( check, rig, "input.button", origin + new Vector3( 0, 800, 0 ) );
			if ( lamp is null || button is null ) return check.Result();
			Blast( lamp, 100000 );
			check.True( Alive( lamp ) && CircuitDamageHost.Taken( lamp ) == 0, "off: a blast leaves a part alone" );

			settings.Enabled = true;
			Blast( lamp, 10 );
			var once = CircuitDamageHost.Taken( lamp );
			check.True( Alive( lamp ) && once > 0 && once <= 10, $"on: a small blast hurts, took {once:0.0}" );

			lamp.GameObject.Tags.Add( "safeguard_fixture" );
			Blast( lamp, 100000 );
			check.True( Alive( lamp ) && CircuitDamageHost.Taken( lamp ) == once, "a Safeguard fixture takes no damage" );
			lamp.GameObject.Tags.Remove( "safeguard_fixture" );

			settings.Multiplier = 1000;
			Blast( lamp, 500 );
			check.True( Alive( lamp ), "the multiplier toughens parts" );
			settings.Multiplier = 1;

			check.True( rig.Wire( button, "Out", lamp, "On" ) is null, "the button wires into the lamp" );
			Blast( button, 100000 );
			check.True( !Alive( button ), "enough damage destroys a part" );
			CircuitSystem.Prune();
			check.True( !lamp.Wires.Any( w => w.Source == button ), "and its wires go with it" );

			var failed = DoorLock( check, rig, settings );
			if ( failed is not null ) return failed;
		}
		finally
		{
			if ( hadDoorHealth ) settings.Overrides["control.door"] = doorHealth;
			else settings.Overrides.Remove( "control.door" );
			settings.Enabled = enabled;
			settings.Multiplier = multiplier;
			rig.Dispose();
		}
		return check.Result();
	}

	static bool Alive( CircuitComponent part ) => part.IsValid() && !part.GameObject.IsDestroyed;

	// A real fitted lock on a real door: the lock breaks, the door stays and is let go of.
	static string DoorLock( CircuitCheck check, CircuitTestRig rig, CircuitDamageSettings settings )
	{
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		var apply = CircuitDoorInstall.Hooks().Apply;
		var model = Model.Load( "models/sbox/doors/door_a/door_a.vmdl" );
		if ( !player.IsValid() || CircuitDoorInstall.Hooks().Host is null || model is null || model.IsError )
			return "the door part needs a local pawn, the install hook and the stock door";

		var root = rig.Keep( new GameObject( false, "circuit_damage_door" ) );
		root.WorldPosition = player.EyeTransform.Position + new Vector3( 96, 48, 0 );
		root.Tags.Add( "removable" );
		var prop = root.AddComponent<Prop>();
		prop.Model = model;
		prop.IsStatic = true;
		var box = root.AddComponent<BoxCollider>();
		box.Center = model.Bounds.Center;
		box.Scale = model.Bounds.Size;
		Ownable.Set( root, caller );
		root.Enabled = true;

		var installed = apply( new CircuitDoorRequest { Target = root, Caller = caller, Hardware = "smart" } );
		if ( installed.Object.IsValid() ) rig.Keep( installed.Object );
		var door = root.GetComponent<CircuitDoorDevice>( true );
		check.True( installed.Ok && door.IsValid(), $"a lock fits the door: {installed.Reason}" );
		if ( !door.IsValid() ) return null;
		check.True( CircuitDoorApi.Locked( root ), "and a fresh smart lock holds it shut" );

		settings.Overrides["control.door"] = 1;
		settings.Enabled = false;
		Blast( door, 5 );
		check.True( Alive( door ) && CircuitDoorApi.Locked( root ), "off: a blast leaves door hardware alone" );

		settings.Enabled = true;
		Blast( door, 5 );
		check.True( !Alive( door ) || !door.Active, "on: damage breaks the lock hardware" );
		check.True( root.IsValid() && !root.IsDestroyed, "the door itself stays" );
		check.True( !CircuitDoorApi.Locked( root ), "and the broken lock no longer holds it" );
		return null;
	}

	static void Blast( CircuitComponent part, float amount )
	{
		var damage = new DamageInfo { Damage = amount };
		damage.Tags.Add( DamageTags.Explosion );
		// Only the Extender gives a part something a blast can find; without it, hand the hit over directly.
		if ( Game.TypeLibrary.GetType( "Buildkit.Extender.ScriptDamageable" ) is null ) CircuitDamageHooks.State().Hit( part, damage );
		else RadiusDamage.ApplyDamage( new Sphere( part.WorldPosition, 64 ), damage, 0, null, false );
	}

	static CircuitComponent Place( CircuitCheck check, CircuitTestRig rig, string id, Vector3 at )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = Connection.Local, Entry = id, Label = "", TvScale = 1,
			Surface = new Transform( at, Rotation.LookAt( Vector3.Forward, Vector3.Up ) )
		} );
		check.True( result.Ok, $"{id} places: {result.Reason}" );
		if ( !result.Ok ) return null;
		rig.Keep( result.Object );
		Ownable.Set( result.Object, Connection.Local );
		result.Object.Enabled = true;
		return result.Object.GetComponent<CircuitComponent>();
	}
}
