/// <summary>
/// A paste gives nothing away and starts nothing early. A PIN wired into a keypad is in neither the copied
/// text nor what a scene save writes. A pasted thruster whose On wire says off never runs, a pasted turret
/// arrives safe with no gun. Once its owner mounts one, the pasted wire arms it only when it delivers on.
/// Mounting is a press at the turret and arming is its own fixed update, so the runner calls Run again over
/// real frames, then Cleanup.
/// </summary>
public sealed class BuildkitPasteSafetyTests
{
	static readonly BuildkitPasteSafetyTests test = new();

	BuildkitCheck check;
	BuildkitRig rig;
	readonly List<CircuitComponent> turrets = new();
	readonly List<float> wired = new();
	readonly List<M4a1Weapon> guns = new();
	BaseCombatWeapon original;
	int turn;
	int stage;
	double since;

	public static string Run() => test.Advance();

	public static string Cleanup()
	{
		var inventory = test.rig?.Player?.GetComponent<PlayerInventory>();
		test.rig?.Clean();
		foreach ( var gun in test.guns )
			if ( gun.IsValid() ) gun.GameObject.DestroyImmediate();
		if ( inventory.IsValid() && test.original.IsValid() ) inventory.SwitchWeapon( test.original );
		test.guns.Clear();
		test.original = null;
		test.turn = 0;
		test.stage = 0;
		test.rig = null;
		test.check = null;
		test.turrets.Clear();
		test.wired.Clear();
		return "";
	}

	string Advance()
	{
		if ( check is null ) return Begin();
		if ( Time.NowDouble - since < 0.3 ) return "WAIT";
		since = Time.NowDouble;
		if ( turn >= turrets.Count ) return check.Result();

		var part = turrets[turn];
		if ( stage == 0 ) Face( part.GameObject.Root );
		else if ( stage == 1 ) Mount( part.GameObject.Root );
		else
		{
			check.Equal( wired[turn] != 0f, part.Output( "Armed" ).IsOn, $"with the wire at {wired[turn]} it is armed only when on" );
			// Out of the way of the next one.
			part.GameObject.Root.DestroyImmediate();
			if ( guns[turn].IsValid() ) guns[turn].GameObject.DestroyImmediate();
			turn++;
			stage = 0;
			return "WAIT";
		}

		stage++;
		return "WAIT";
	}

	// Stands the turret in front of the player, who holds a gun and looks at it.
	void Face( GameObject turret )
	{
		var player = rig.Player;
		var inventory = player.GetComponent<PlayerInventory>();
		original ??= inventory.ActiveWeapon;
		check.True( inventory.Pickup( "weapons/m4a1/m4a1.prefab", false ), "a gun to mount" );
		var gun = inventory.Weapons.OfType<M4a1Weapon>().FirstOrDefault();
		guns.Add( gun );
		if ( !gun.IsValid() ) return;

		inventory.SwitchWeapon( gun );
		turret.WorldPosition = player.WorldPosition + player.EyeTransform.Forward.WithZ( 0 ).Normal * 64f;
		var eye = player.EyeTransform.Position;
		player.GetComponent<PlayerController>().EyeAngles = Rotation.LookAt( (turret.WorldPosition + Vector3.Up * 12f - eye).Normal ).Angles();
	}

	// The turret's own Use: it takes the gun the player holds.
	void Mount( GameObject turret )
	{
		var mount = turret.Components.GetAll<Component>( FindMode.EverythingInSelf )
			.FirstOrDefault( x => x.Serialize()?["__type"]?.ToString() == "KestrelTurret" );
		var press = mount as Component.IPressable;
		check.True( press is not null, "the pasted turret can be used" );
		press?.Press( new Component.IPressable.Event( mount ) );
		var gun = guns[turn];
		check.True( gun.IsValid() && gun.IsDropped, "one press mounts the gun" );
	}

	string Begin()
	{
		if ( !Networking.IsHost || Connection.Local is null ) return "requires solo host";
		check = new BuildkitCheck();
		rig = new BuildkitRig( 6 );
		var policy = BlueprintPolicy.Current();
		policy.CopyCooldown = 0f;
		policy.PasteCooldown = 0f;

		Pin( check, rig );
		Thruster( check, rig, 0f );
		Thruster( check, rig, 1f );
		Turret( 0f );
		Turret( 1f );
		since = Time.NowDouble;
		return "WAIT";
	}

	static CircuitComponent Place( BuildkitCheck check, BuildkitRig rig, string id, Vector3 offset )
	{
		CircuitLimits.Reset();
		var result = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = rig.Caller, Entry = id,
			Surface = new Transform( rig.Base + offset ) } );
		// The host hook hands the part over switched off; the tool switches it on by spawning it.
		var placed = result.Ok ? result.Object : null;
		if ( placed.IsValid() )
		{
			rig.Track( new[] { placed } );
			Ownable.Set( placed, rig.Caller );
			if ( !placed.Network.Active ) placed.NetworkSpawn( true, null );
		}

		var part = placed.IsValid() ? placed.GetComponentInChildren<CircuitComponent>() : null;
		check.True( part.IsValid(), id + " is placed: " + result.Reason );
		if ( !part.IsValid() ) return null;

		CircuitSystem.Step( 0 );
		return part;
	}

	static void Pin( BuildkitCheck check, BuildkitRig rig )
	{
		var source = Place( check, rig, "input.constant", new Vector3( 0f, 0f, 50f ) ) as CircuitConstant;
		var pad = Place( check, rig, "input.keypad", new Vector3( 0f, 80f, 50f ) );
		if ( !source.IsValid() || pad is null ) return;

		source.Message = "0420";
		CircuitSystem.Step( 0 );
		check.Equal( null, rig.Wire( source, "Text", pad, "PIN" ), "the PIN is wired" );
		CircuitSystem.Step( 0.1f );
		check.True( source.Secret, "wiring a PIN turns the Constant secret" );

		var text = rig.Copy( pad.GameObject.Root );
		check.True( text is not null && text.Contains( "CircuitKeypad" ) && text.Contains( "CircuitConstant" ), "both copy: " + rig.LastReason );
		check.True( text is not null && !text.Contains( "0420" ) && !text.Contains( "10420" ), "the PIN is not in the copied text" );
		var saved = source.GameObject.Root.Serialize().ToJsonString() + pad.GameObject.Root.Serialize().ToJsonString();
		check.True( !saved.Contains( "0420" ), "nor in what a save writes" );
	}

	static List<CircuitComponent> Copied( BuildkitCheck check, BuildkitRig rig, CircuitComponent target, Vector3 offset )
	{
		var text = rig.Copy( target.GameObject.Root );
		check.True( text is not null, "the pair copies: " + rig.LastReason );
		if ( text is null ) return new List<CircuitComponent>();

		var roots = rig.Paste( offset );
		check.Equal( 2, roots.Count, "and pastes: " + rig.LastReason );
		return roots.SelectMany( x => x.GetComponentsInChildren<CircuitComponent>() ).ToList();
	}

	static void Thruster( BuildkitCheck check, BuildkitRig rig, float value )
	{
		var source = Place( check, rig, "input.constant", new Vector3( 300f, value * 200f, 50f ) ) as CircuitConstant;
		var thruster = Place( check, rig, "physics.vector_thruster", new Vector3( 300f, value * 200f + 80f, 50f ) );
		if ( !source.IsValid() || thruster is null ) return;

		source.Value = value;
		CircuitSystem.Step( 0 );
		check.Equal( null, rig.Wire( source, "Out", thruster, "On" ), "On is wired" );
		var pasted = Copied( check, rig, thruster, new Vector3( 300f, value * 200f, 400f ) ).OfType<CircuitVectorThruster>().FirstOrDefault();
		if ( !pasted.IsValid() ) return;

		if ( value == 0f ) check.True( !pasted.Running(), "a thruster wired off does not run as it arrives" );
		CircuitSystem.Step( 0.1f );
		CircuitSystem.Step( 0.1f );
		check.Equal( value != 0f, pasted.Running(), $"with the wire at {value} it runs only when on" );
	}

	void Turret( float value )
	{
		var source = Place( check, rig, "input.constant", new Vector3( 600f, value * 300f, 50f ) ) as CircuitConstant;
		var turret = Place( check, rig, "kestrel.turret", new Vector3( 600f, value * 300f + 150f, 50f ) );
		if ( !source.IsValid() || turret is null ) return;

		source.Value = value;
		CircuitSystem.Step( 0 );
		check.Equal( null, rig.Wire( source, "Out", turret, "Enable" ), "Enable is wired" );
		var parts = Copied( check, rig, turret, new Vector3( 600f, value * 300f, 400f ) );
		var pasted = parts.FirstOrDefault( x => x.Ports.Outputs.Any( p => p.Id == "Armed" ) );
		check.True( pasted.IsValid(), "the turret's part is pasted" );
		if ( !pasted.IsValid() ) return;

		check.True( !pasted.Output( "Armed" ).IsOn, "a pasted turret is safe as it arrives, with no gun on it" );
		turrets.Add( pasted );
		wired.Add( value );
	}
}
