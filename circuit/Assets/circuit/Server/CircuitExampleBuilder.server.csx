//
// Host only. Builds the helper's example circuits.
//

CircuitExamples.Builders.Clear();
CircuitExamples.Builders.Add( CircuitExampleBuilder.Instance );

/// <summary>
/// Places an example as a player would: a frozen board (and for the door example a panel), each
/// part spawned through the host's own Spawn and Link hooks (so limits, rates, ownership and
/// build guards all apply), one undo for the whole build. It places through a hidden tool,
/// so a server can refuse it and Safeguard records who owns every object. Anything
/// refused part way removes what was already placed.
/// </summary>
public sealed class CircuitExampleBuilder : CircuitExampleMaker
{
	public static readonly CircuitExampleBuilder Instance = new();

	const string BoxModel = "models/dev/box.vmdl";
	const float BoxSize = 50f;
	const float BoardThickness = 4f;

	/// <summary>Why the last build was refused, or null. For tests and diagnostics.</summary>
	public string LastRefusal { get; set; }

	/// <summary>The roots the last successful build made, in the order made.</summary>
	public List<GameObject> Last { get; set; } = new();

	public override void Build( Connection caller, string id ) => TryBuild( caller, id );

	public bool TryBuild( Connection caller, string id )
	{
		Last.Clear();
		LastRefusal = null;
		var made = new List<GameObject>();
		var reason = Plan( caller, id, made, out var player );
		if ( reason is not null )
		{
			LastRefusal = reason;
			foreach ( var go in made )
				if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
			CircuitRefuse.Send( caller, reason );
			return false;
		}

		var tool = player.GameObject.GetComponentInChildren<CircuitExampleTool>( true );
		tool.Publish( made, "#circuit.example." + id + ".title" );

		Last.AddRange( made );
		Notices.SendLocalizedNotice( caller, "check_circle", CircuitLook.Accent, "#circuit.example.placed",
			new Dictionary<string, string>(), 3 );
		return true;
	}

	string Plan( Connection caller, string id, List<GameObject> made, out Player player )
	{
		player = null;
		if ( !Networking.IsHost || caller is null ) return "circuit.refuse.unavailable";
		var example = CircuitExamples.Find( id );
		if ( example is null ) return "circuit.refuse.unknown_component";
		player = Player.FindForConnection( caller );
		if ( !player.IsValid() ) return "circuit.refuse.unavailable";

		var parts = PartCount( id );
		var wires = WireCount( id );
		var policy = CircuitPolicy.Current();
		if ( policy.MaxComponentsPerPlayer > 0 && CircuitLimits.Owned( caller ) + parts > policy.MaxComponentsPerPlayer )
			return "circuit.refuse.component_limit";
		if ( policy.MaxComponentsTotal > 0 && CircuitSystem.State().Live.Count + parts > policy.MaxComponentsTotal )
			return "circuit.refuse.component_limit";
		if ( policy.MaxWiresPerPlayer > 0 && CircuitLimits.Wires( caller ) + wires > policy.MaxWiresPerPlayer )
			return "circuit.refuse.wire_limit";
		// Reserve the whole build in this second's rates, so it isn't refused half built.
		if ( policy.SpawnsPerSecond > 0 && (parts > policy.SpawnsPerSecond ||
			!CircuitLimits.Spawns().Fits( caller.Id, Time.NowDouble, policy.SpawnsPerSecond - parts + 1 )) )
			return "circuit.refuse.too_fast";
		if ( policy.LinksPerSecond > 0 && (wires > policy.LinksPerSecond ||
			!CircuitLimits.Links().Fits( caller.Id, Time.NowDouble, policy.LinksPerSecond - wires + 1 )) )
			return "circuit.refuse.too_fast";

		var tool = player.GameObject.GetComponentInChildren<CircuitExampleTool>( true );
		if ( !tool.IsValid() ) return "circuit.refuse.unavailable";
		var board = BoardPose( player );
		if ( !tool.Admit() ) return "circuit.refuse.not_yours";

		var build = new Session { Caller = caller, Scene = player.Scene, Board = board, Made = made };
		build.BoardObject = Panel( build, board, new Vector3( BoardThickness, 120, 56 ) );
		if ( build.BoardObject is null ) return build.Refusal;
		switch ( id )
		{
			case CircuitExamples.DoorButton: DoorButton( build ); break;
			case CircuitExamples.RangerLamp: RangerLamp( build ); break;
			case CircuitExamples.FinderAim: FinderAim( build ); break;
			case CircuitExamples.ChipCounter: ChipCounter( build ); break;
			case CircuitExamples.SpeakerAnnounce: SpeakerAnnounce( build ); break;
			default: return "circuit.refuse.unknown_component";
		}
		return build.Refusal;
	}

	// Every component a build places, the fading door included.
	static int PartCount( string id ) => id switch
	{
		CircuitExamples.DoorButton => 2,
		CircuitExamples.ChipCounter => 5,
		CircuitExamples.SpeakerAnnounce => 2,
		_ => 3
	};

	static int WireCount( string id ) => id switch
	{
		CircuitExamples.DoorButton => 1,
		CircuitExamples.RangerLamp => 2,
		CircuitExamples.FinderAim => 3,
		CircuitExamples.ChipCounter => 4,
		_ => 1
	};

	sealed class Session
	{
		public Connection Caller;
		public Scene Scene;
		public Transform Board;
		public GameObject BoardObject;
		public List<GameObject> Made;
		public string Refusal;
	}

	// In front of the player, facing them, standing on whatever is below.
	static Transform BoardPose( Player player )
	{
		var eye = player.EyeTransform.Position;
		var yaw = player.EyeTransform.Rotation.Angles().yaw;
		var forward = Rotation.FromYaw( yaw ).Forward;
		var scene = player.Scene;
		var ahead = scene.Trace.Ray( eye, eye + forward * 130f ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		var distance = ahead.Hit ? Math.Max( 40f, ahead.Distance - 30f ) : 100f;
		var spot = eye + forward * distance;
		var down = scene.Trace.Ray( spot, spot + Vector3.Down * 400f ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		var floor = down.Hit ? down.HitPosition.z : player.WorldPosition.z;
		return new Transform( spot.WithZ( floor + 52f ), Rotation.FromYaw( yaw + 180f ) );
	}

	// A frozen box panel the caller owns. Size is in units, along the pose's forward, left and up.
	// It counts as a spawned prop: it must have room, and Sandbox's spawn listeners may refuse it.
	static GameObject Panel( Session build, Transform pose, Vector3 size )
	{
		var model = Model.Load( BoxModel );
		if ( model is null || model.IsError ) { build.Refusal = "circuit.refuse.model_missing"; return null; }
		var scene = build.Scene;
		var space = scene.Trace.Box( size - new Vector3( 2, 2, 2 ), pose.Position, pose.Position + pose.Rotation.Forward * 0.01f )
			.Rotated( pose.Rotation ).Run();
		if ( space.Hit || space.StartedSolid ) { build.Refusal = "circuit.example.no_room"; return null; }

		var spawner = new PropSpawner( BoxModel );
		var asked = new Global.ISpawnEvents.SpawnData { Spawner = spawner, Transform = pose, Player = build.Caller };
		scene.RunEvent<Global.ISpawnEvents>( ( Global.ISpawnEvents x ) => x.OnSpawn( asked ) );
		if ( asked.Cancelled ) { build.Refusal = "circuit.example.blocked"; return null; }

		var go = new GameObject( false, CircuitOwners.HierarchyName( build.Caller, "circuit_example_panel" ) );
		go.WorldTransform = new Transform( pose.Position, pose.Rotation, size / BoxSize );
		go.Tags.Add( "removable" );
		var prop = go.AddComponent<Prop>();
		prop.Model = model;
		// The box model carries no collision of its own.
		var box = go.AddComponent<BoxCollider>();
		box.Scale = model.Bounds.Size;
		box.Center = model.Bounds.Center;
		go.AddComponent<Rigidbody>().MotionEnabled = false;
		Ownable.Set( go, build.Caller );
		go.NetworkSpawn( true, null );
		build.Made.Add( go );
		var spawned = new Global.ISpawnEvents.PostSpawnData { Spawner = spawner, Transform = pose, Player = build.Caller,
			Objects = new List<GameObject> { go } };
		scene.RunEvent<Global.ISpawnEvents>( ( Global.ISpawnEvents x ) => x.OnPostSpawn( spawned ) );
		return go;
	}

	// A point on the board's face: right of the middle and above it, as the player sees it.
	static Transform Spot( Session build, float right, float up )
	{
		var rotation = build.Board.Rotation;
		return new Transform( build.Board.Position + rotation.Forward * (BoardThickness * 0.5f) +
			rotation.Left * right + rotation.Up * up, rotation );
	}

	static CircuitComponent Part( Session build, string id, float right, float up, string label )
	{
		if ( build.Refusal is not null ) return null;
		var spawn = CircuitHost.Hooks().Spawn;
		if ( CircuitHost.Hooks().Host is null ) { build.Refusal = "circuit.refuse.unavailable"; return null; }
		var result = spawn( new CircuitSpawnRequest { Caller = build.Caller, Entry = id, Label = label,
			Surface = Spot( build, right, up ), WeldTo = build.BoardObject } );
		return Publish( build, result.Ok ? null : result.Reason, result.Object );
	}

	static CircuitComponent Chip( Session build, string source, float right, float up, string label )
	{
		if ( build.Refusal is not null ) return null;
		var upload = CircuitChipHost.Hooks().Upload;
		if ( CircuitChipHost.Hooks().Host is null ) { build.Refusal = "circuit.refuse.unavailable"; return null; }
		var result = upload( new CircuitChipRequest { Caller = build.Caller, Bundle = new CircuitChipBundle { Source = source }.Pack(),
			Surface = Spot( build, right, up ), WeldTo = build.BoardObject } );
		var part = Publish( build, result.Ok ? null : result.Reason, result.Object );
		if ( part is not null ) part.WireLabel = label;
		return part;
	}

	static CircuitComponent Publish( Session build, string refusal, GameObject go )
	{
		if ( refusal is not null ) { build.Refusal = refusal; return null; }
		Ownable.Set( go, build.Caller );
		go.NetworkSpawn( true, null );
		build.Made.Add( go );
		return go.GetComponent<CircuitComponent>();
	}

	static void Wire( Session build, CircuitComponent source, string output, CircuitComponent target, string input )
	{
		if ( build.Refusal is not null || source is null || target is null ) return;
		var link = CircuitHost.Hooks().Link;
		if ( CircuitHost.Hooks().Host is null ) { build.Refusal = "circuit.refuse.unavailable"; return; }
		var result = link( new CircuitLinkRequest { Caller = build.Caller, Source = source, Output = output, Target = target, Input = input } );
		if ( !result.Ok ) build.Refusal = result.Reason;
	}

	// Press the button: the panel beside the board fades so you can walk through, press again to close.
	static void DoorButton( Session build )
	{
		var button = Part( build, "input.button", 0, 4, "Door button" ) as CircuitButton;
		if ( button is null ) return;
		button.Toggle = true;

		var pose = build.Board;
		var door = Panel( build, new Transform( pose.Position + pose.Rotation.Left * 92f + pose.Rotation.Up * -4f, pose.Rotation ),
			new Vector3( 4, 56, 96 ) );
		if ( door is null ) return;
		var spawn = CircuitHost.Hooks().Spawn;
		var result = spawn( new CircuitSpawnRequest { Caller = build.Caller, Entry = "control.fading_door",
			Surface = new Transform( door.WorldPosition, pose.Rotation ), WeldTo = door } );
		if ( !result.Ok ) { build.Refusal = result.Reason; return; }
		// The marker only serves the tool's undo; this build's undo removes the whole panel.
		result.Object.Destroy();
		var fading = door.GetComponent<CircuitFadingDoor>();
		// Open for as long as the toggled button stays on.
		fading.Activation = CircuitDoorActivation.Hold;
		Wire( build, button, "Out", fading, "Open" );
	}

	// Stand in front of the ranger and the lamp lights; the screen reads the distance.
	static void RangerLamp( Session build )
	{
		var ranger = Part( build, "sensor.ranger", -28, 0, "Ranger" ) as CircuitRanger;
		if ( ranger is null ) return;
		ranger.Range = 110;
		var lamp = Part( build, "display.lamp", 14, 12, "Someone here" );
		var screen = Part( build, "display.text_screen", 34, -8, "Distance" );
		Wire( build, ranger, "Hit", lamp, "On" );
		Wire( build, ranger, "Distance", screen, "Value" );
	}

	const string Pointer = @"@name Turret Pointer
@inputs Target:vector Seen
@outputs Aiming

if (first()) {
    holoCreate(1, entity():pos() + vec(0, 0, 40), vec(0.7, 0.1, 0.1), ang(), vec(255, 140, 0), ""cube"")
    runOnTick(1)
}

Aiming = Seen
if (Seen) {
    local Origin = entity():pos() + vec(0, 0, 40)
    local Look = (Target + vec(0, 0, 40) - Origin):toAngle()
    holoAng(1, Look)
    holoPos(1, Origin)
}
";

	// The finder sees players; the chip turns a hologram barrel to follow them and the lamp lights.
	static void FinderAim( Session build )
	{
		var finder = Part( build, "sensor.target_finder", -30, 0, "Target finder" ) as CircuitTargetFinder;
		if ( finder is null ) return;
		finder.Range = 400;
		finder.Players = true;
		finder.Props = false;
		var chip = Chip( build, Pointer, 10, 0, "Turret pointer" );
		var lamp = Part( build, "display.lamp", 36, 10, "Target found" );
		Wire( build, finder, "Position", chip, "Target" );
		Wire( build, finder, "Found", chip, "Seen" );
		Wire( build, finder, "Found", lamp, "On" );
	}

	const string Tally = @"@name Press Counter
@inputs Press Reset
@outputs Count Odd

if (~Press & Press) { Count++ }
if (~Reset & Reset) { Count = 0 }
Odd = Count % 2
";

	// Two buttons feed a programmable chip; its outputs drive a number screen and a lamp.
	static void ChipCounter( Session build )
	{
		var press = Part( build, "input.button", -40, -6, "Count" );
		var reset = Part( build, "input.button", -16, -6, "Reset" );
		var chip = Chip( build, Tally, 8, 8, "Counter chip" );
		var screen = Part( build, "display.text_screen", 34, -6, "Presses" );
		var lamp = Part( build, "display.lamp", 36, 16, "Odd" );
		Wire( build, press, "Out", chip, "Press" );
		Wire( build, reset, "Out", chip, "Reset" );
		Wire( build, chip, "Count", screen, "Value" );
		Wire( build, chip, "Odd", lamp, "On" );
	}

	// Press the button and the speaker says the line.
	static void SpeakerAnnounce( Session build )
	{
		var button = Part( build, "input.button", -20, 0, "Announce" );
		var speaker = Part( build, "display.sound_emitter", 20, 0, "Announcement" ) as CircuitSoundEmitter;
		if ( speaker is not null ) speaker.Speech = "Attention please. This is a test announcement.";
		Wire( build, button, "Out", speaker, "Say" );
	}
}
