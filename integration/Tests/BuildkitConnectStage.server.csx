/// <summary>
/// Item 103's two-player stage, built by the host in a row in front of him: a Target Finder straight
/// into a lamp, a text screen, a camera, a Sign and a Radio; a Zone counting; a door that a Zone
/// with an owner-only Player Filter opens; one button on one thruster. Run by
/// BuildkitConnectTwoPlayer.ps1; not a Test.ps1 suite. Each step returns "" or what was refused.
/// </summary>
public static class BuildkitConnectStage
{
	static readonly List<GameObject> made = new();
	static readonly List<string> problems = new();
	static readonly Stage stage = new();

	public static string Build()
	{
		Clear();
		var player = Player.FindForConnection( Connection.Local );
		if ( !Networking.IsHost || !player.IsValid() ) return "needs a hosting player";
		stage.Origin = player.WorldPosition;
		var yaw = Rotation.FromYaw( player.WorldRotation.Angles().yaw );
		stage.Forward = yaw.Forward;
		stage.Left = yaw.Left;

		var finder = Place( "sensor.target_finder", 320, 280 );
		// People only: props count too by default, and the parts here are nearer than anyone.
		if ( finder is CircuitTargetFinder people ) people.Props = false;
		var lamp = Place( "display.lamp", 260, 210 );
		var name = Place( "display.text_screen", 260, 140 );
		// The camera looks from above the found player's head at the parts: Position is a place in the world, so not relative.
		var camera = Place( "display.camera", 260, 70, face: stage.Forward );
		if ( camera is CircuitFeedCamera view ) view.Relative = false;
		var above = Place( "input.constant", 320, 210 );
		if ( above is CircuitConstant height ) height.Value = 90;
		var lift = Place( "gate.vector_compose", 320, 140 );
		var raised = Place( "gate.vector_add", 320, 70 );
		var monitor = Place( "display.monitor", 260, 0 );
		var send = Place( "comms.radio", 300, -50 );
		var receive = Place( "comms.radio", 340, -90 );
		var radio = Place( "display.text_screen", 260, -90 );
		var zone = Place( "sensor.zone", 300, -180 );
		var count = Place( "display.text_screen", 260, -180 );

		Wire( finder, "Found", lamp, "On" );
		Wire( finder, "Target", name, "Text" );
		Wire( above, "Out", lift, "Z" );
		Wire( finder, "Position", raised, "A" );
		Wire( lift, "Out", raised, "B" );
		Wire( raised, "Out", camera, "Position" );
		Wire( camera, "Camera", monitor, "Camera" );
		Wire( finder, "Target", send, "A" );
		Wire( receive, "OutA", radio, "Text" );
		Wire( zone, "Count", count, "Value" );

		// The way a player does it: a new camera with its default settings, a finder wired straight in.
		var watcher = Place( "sensor.target_finder", 320, -620 );
		if ( watcher is CircuitTargetFinder someone ) someone.Props = false;
		var follow = Place( "display.camera", 260, -620 );
		var followed = Place( "display.monitor", 260, -690 );
		Wire( watcher, "Position", follow, "Position" );
		Wire( follow, "Camera", followed, "Camera" );

		stage.Light = lamp as CircuitLamp;
		stage.Named = name as CircuitScreen;
		stage.Radioed = radio as CircuitScreen;

		var sign = Sign( 260, -270 );
		if ( sign is not null ) Wire( finder, "Target", sign, "Text" );
		stage.Words = sign?.GameObject;

		var filter = Place( "gate.player_filter", 340, 360 );
		if ( filter is CircuitPlayerFilterGate rule ) rule.Who = CircuitFilterRule.Me;
		stage.Doorman = filter as CircuitPlayerFilterGate;
		var watch = Place( "sensor.zone", 300, 360 );
		var slab = Prop( 300, 430, 50, false );
		var door = Place( "control.fading_door", 300, 430, slab );
		// Open for as long as somebody is there. A new door is Timed and shuts by itself after a few seconds.
		if ( door is CircuitFadingDoor leaf ) leaf.Activation = CircuitDoorActivation.Hold;
		Wire( filter, "Filter", watch, "Filter" );
		Wire( watch, "Inside", door, "Open" );
		if ( watch is CircuitZone near ) near.Range = 200;

		var button = Place( "input.button", 160, -330 );
		var crate = Prop( 220, -380, 30, true );
		var thruster = Place( "physics.vector_thruster", 220, -380, crate, Vector3.Down * 22, Vector3.Down );
		// Placed on the underside, its nose points down; reversed it lifts the crate.
		var turn = Place( "input.constant", 180, -430 );
		if ( turn is CircuitConstant one ) { one.Value = 1; one.RunEvaluate(); }
		Wire( turn, "Out", thruster, "Reverse" );
		Wire( button, "Out", thruster, "On" );
		stage.Leaf = door as CircuitFadingDoor;
		stage.Lifted = crate;
		stage.Floor = crate.WorldPosition.z;

		return string.Join( "; ", problems );
	}

	/// <summary>
	/// The guest's Kestrel turret with the guest's Player Filter wired into it, off to one side, and a gun for the
	/// guest to mount. The guest owns it and the host is the target, because a filter lets real accounts through
	/// only, and a second game on one PC has a made-up number. Spawn it a second or more after play starts.
	/// </summary>
	public static string Turret()
	{
		var guest = Connection.All.FirstOrDefault( x => x != Connection.Local );
		if ( guest is null ) return "turret: no guest to own it";
		CircuitLimits.Reset();
		var at = At( 300, 700 ) + Vector3.Down * 40;
		var result = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = guest, Entry = "kestrel.turret",
			Surface = new Transform( at, Rotation.LookAt( Vector3.Up, stage.Forward ) ) } );
		if ( !result.Ok || !result.Object.IsValid() ) return "turret: " + (result.Reason ?? "not spawned");
		var turret = result.Object;
		made.Add( turret );
		Ownable.Set( turret, guest );
		turret.Enabled = true;
		if ( !turret.Network.Active ) turret.NetworkSpawn( true, null );

		var filter = Place( "gate.player_filter", 420, 700, owner: guest ) as CircuitPlayerFilterGate;
		var aim = turret.GetComponentInChildren<CircuitComponent>();
		if ( !filter.IsValid() || !aim.IsValid() ) return "turret: no filter or no Circuit part: " + string.Join( "; ", problems );
		if ( filter.Owner != guest ) return "turret: the filter is not the guest's";
		stage.Filter = filter;
		Wire( filter, "Filter", aim, "Filter", guest );
		stage.Trigger = Place( "input.constant", 420, 740, owner: guest ) as CircuitConstant;
		Wire( stage.Trigger, "Out", aim, "Fire", guest );
		var player = Player.FindForConnection( guest );
		if ( !player.IsValid() || !player.GetComponent<PlayerInventory>().Pickup( "weapons/colt1911/colt1911.prefab" ) ) return "turret: no gun to mount";
		return string.Join( "; ", problems );
	}

	/// <summary>Sets the turret's filter: "listed" and "blocked" put the host on its list, "owner" admits the guest only.</summary>
	public static string Allow( string who )
	{
		var filter = stage.Filter;
		if ( !filter.IsValid() ) return "no filter";
		var players = who == "listed" ? "+" + Connection.Local.SteamId : who == "blocked" ? "-" + Connection.Local.SteamId : "";
		filter.Players = players;
		filter.Who = who == "listed" ? CircuitFilterRule.ListedPlayers : who == "blocked" ? CircuitFilterRule.EveryoneExceptListed : CircuitFilterRule.Me;
		filter.RunEvaluate();
		return filter.Players == players ? "" : "the filter did not take the host's SteamID";
	}

	/// <summary>Turns the turret's wired Fire on or off. Firing, the host gets health enough to live through it.</summary>
	public static string Fire( bool on )
	{
		if ( !stage.Trigger.IsValid() ) return "nothing is wired to Fire";
		if ( on ) Player.FindLocalPlayer().Health = 1000;
		stage.Trigger.Value = on ? 1 : 0;
		return "";
	}

	/// <summary>Puts one player on the door filter's list, and admits only those listed.</summary>
	public static string List( string id )
	{
		if ( !stage.Doorman.IsValid() ) return "no door filter";
		if ( id == Connection.Local.SteamId.ToString() ) return "the guest has the owner's SteamID, so this case proves nothing";
		stage.Doorman.Players = "+" + id;
		stage.Doorman.Who = CircuitFilterRule.ListedPlayers;
		stage.Doorman.RunEvaluate();
		return stage.Doorman.Players == "+" + id ? "" : $"the filter did not take the SteamID {id}";
	}

	/// <summary>The name the owner's player list shows for that SteamID, "(here)" while they are still in the game.</summary>
	public static string Listed( string id )
	{
		if ( Connection.All.Any( x => x.SteamId.ToString() == id ) ) return "(here)";
		var draft = CircuitCatalogSheet.LiveDraft( stage.Doorman );
		if ( draft is null ) return "(no settings for the filter)";
		var picker = new CircuitPlayerPicker( draft, stage.Doorman );
		try
		{
			// Searching by ID also lists a player who is not online; choosing what is already chosen redraws.
			picker.Descendants.OfType<TextEntry>().First().Text = id;
			picker.ChoosePlayer( id, "+" );
			return picker.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "filter-name" ) )?.Text ?? "(not listed)";
		}
		finally { picker.Delete( true ); }
	}

	/// <summary>Whether the owner-only door is open.</summary>
	public static string DoorOpen() => stage.Leaf.IsValid() && stage.Leaf.IsOpen ? "open" : "shut";

	/// <summary>Holds or lets go of the thruster's button, as a press does.</summary>
	public static string Press( bool down )
	{
		var button = made.Select( x => x.IsValid() ? x.GetComponent<CircuitButton>() : null ).FirstOrDefault( x => x.IsValid() );
		if ( !button.IsValid() ) return "no button";
		button.Push( down );
		return "";
	}

	/// <summary>A place in the stage's own measure, as "x y z", for moving a player there.</summary>
	public static string Point( float ahead, float side )
	{
		var at = At( ahead, side );
		// Whole numbers read the same in every culture.
		return $"{(int)MathF.Round( at.x )} {(int)MathF.Round( at.y )} {(int)MathF.Round( stage.Origin.z )}";
	}

	/// <summary>
	/// What the host's wires must have done: the name the finder passes on, the door and the crate.
	/// "" when all of it is true.
	/// </summary>
	public static string Expect( string who, bool open, bool up )
	{
		var wrong = new List<string>();
		if ( !stage.Light.IsValid() || !stage.Light.Lit ) wrong.Add( "the finder did not light the lamp" );
		if ( !stage.Named.IsValid() || !stage.Named.Shown.Contains( who ) ) wrong.Add( $"the screen shows '{stage.Named?.Shown}', wanted {who}" );
		if ( !stage.Radioed.IsValid() || !stage.Radioed.Shown.Contains( who ) ) wrong.Add( $"the radio screen shows '{stage.Radioed?.Shown}', wanted {who}" );
		var sign = stage.Words.IsValid() ? stage.Words.GetComponent<SignScreen>() : null;
		if ( !sign.IsValid() || !sign.ShowingText().Contains( who ) ) wrong.Add( $"the Sign shows '{sign?.ShowingText()}', wanted {who}" );
		if ( !stage.Leaf.IsValid() || stage.Leaf.IsOpen != open ) wrong.Add( $"the owner-only door is open={stage.Leaf?.IsOpen}, wanted {open}" );
		if ( stage.Lifted.IsValid() && (stage.Lifted.WorldPosition.z - stage.Floor > 30) != up ) wrong.Add( $"the crate is {stage.Lifted.WorldPosition.z - stage.Floor:0} above its start, wanted up={up}" );
		return string.Join( "; ", wrong );
	}

	public static string Clear()
	{
		foreach ( var go in made )
			if ( go.IsValid() ) go.Destroy();
		made.Clear();
		problems.Clear();
		return "";
	}

	static Vector3 At( float ahead, float side ) => stage.Origin + stage.Forward * ahead + stage.Left * side + Vector3.Up * 40;

	static CircuitComponent Place( string id, float ahead, float side, GameObject weld = null, Vector3 nudge = default, Vector3? face = null, Connection owner = null )
	{
		CircuitLimits.Reset();
		var result = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = owner ?? Connection.Local, Entry = id,
			Surface = new Transform( At( ahead, side ) + nudge, Rotation.LookAt( face ?? -stage.Forward, MathF.Abs( face?.z ?? 0 ) < 0.5f ? Vector3.Up : stage.Forward ) ), WeldTo = weld } );
		var part = result.Ok && result.Object.IsValid() ? result.Object.GetComponentInChildren<CircuitComponent>( true ) : null;
		// A fading door goes onto the prop it was placed on.
		if ( result.Ok && !part.IsValid() && weld.IsValid() ) part = weld.GetComponent<CircuitComponent>();
		if ( !part.IsValid() )
		{
			problems.Add( $"{id}: {result.Reason ?? "no part"}" );
			return null;
		}

		if ( result.Object.IsValid() && result.Object != weld )
		{
			made.Add( result.Object );
			// The spawner hands a part over switched off; whoever places it switches it on.
			Ownable.Set( result.Object, owner ?? Connection.Local );
			result.Object.Enabled = true;
			if ( !result.Object.Network.Active ) result.Object.NetworkSpawn( true, null );
		}
		return part;
	}

	static GameObject Prop( float ahead, float side, float size, bool loose )
	{
		var go = new GameObject( true, "tp103_prop" );
		go.WorldPosition = At( ahead, side );
		go.AddComponent<Prop>().Model = Model.Cube;
		go.WorldScale = size / 50f;
		go.AddComponent<BoxCollider>().Scale = new Vector3( 50 );
		var body = go.AddComponent<Rigidbody>();
		body.MotionEnabled = loose;
		body.MassOverride = 20;
		Ownable.Set( go, Connection.Local );
		go.NetworkSpawn( true, null );
		made.Add( go );
		return go;
	}

	static CircuitComponent Sign( float ahead, float side )
	{
		var go = SignServerHost.Spawn( Connection.Local, SignDesign.Default(), new Transform( At( ahead, side ), Rotation.LookAt( -stage.Forward ) ), null );
		if ( !go.IsValid() )
		{
			problems.Add( "sign.screen: not spawned" );
			return null;
		}

		var part = go.GetComponentInChildren<CircuitComponent>( true ) ?? CircuitCatalog.Find( "sign.screen" )?.Create( go );
		if ( !part.IsValid() )
		{
			problems.Add( "sign.screen: no part" );
			go.Destroy();
			return null;
		}

		part.CatalogId = "sign.screen";
		made.Add( go );
		return part;
	}

	static void Wire( CircuitComponent source, string output, CircuitComponent target, string input, Connection owner = null )
	{
		if ( !source.IsValid() || !target.IsValid() ) return;
		CircuitLimits.Reset();
		var result = CircuitWiring.Link( new CircuitLinkRequest { Caller = owner ?? Connection.Local, Source = source, Output = output, Target = target, Input = input } );
		if ( !result.Ok ) problems.Add( $"{source.CatalogId}.{output} > {target.CatalogId}.{input}: {result.Reason}" );
	}

	sealed class Stage
	{
		public Vector3 Origin, Forward, Left;
		public CircuitLamp Light;
		public CircuitScreen Named, Radioed;
		public CircuitFadingDoor Leaf;
		public CircuitPlayerFilterGate Filter;
		public CircuitPlayerFilterGate Doorman;
		public CircuitConstant Trigger;
		public GameObject Lifted, Words;
		public float Floor;
	}
}
