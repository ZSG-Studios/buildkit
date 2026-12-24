using Sandbox.Animation;
using Sandbox.Mounting;
using static Sandbox.Animation.GraphBuilder;

namespace Buildkit.Extender;

/// <summary>
/// Animation graphs for the first-person weapons and the player body. The engine can build Sandbox's skeletons and
/// clips from their files but not its animation graphs, so these are our own, built at runtime around those clips.
/// They answer to the parameters Sandbox's weapon code sets.
/// </summary>
internal static class SandboxGraphs
{
	const string PlayerPath = "animations/sandbox_player.ag";
	const string BodyGraph = "models/citizen_human/animgraphs/human.ag";

	static readonly (string Name, Func<WeaponGraph, Node> Make)[] Weapons =
	{
		("crowbar", x => x.Crowbar()),
		("physgun", x => x.Physgun()),
		("toolgun", x => x.Toolgun()),
		("usp", x => x.Gun()),
		("colt1911", x => x.Gun()),
		("m4a1", x => x.M4a1()),
		("mp5", x => x.Mp5()),
		("revolver", x => x.Gun()),
		("rpg", x => x.Rpg()),
		("shotgun", x => x.Shotgun()),
		("sniper", x => x.Sniper()),
		("grenade", x => x.Grenade()),
		("fists", x => x.Fists()),
	};

	// A renderer holds its graph weakly, so the graphs and what they are made of are kept here.
	static List<object> _keep = new();

	/// <summary>
	/// Sandbox's graph path in lower case to our graph. <paramref name="read"/> gives a Sandbox file's bytes by its
	/// path without _c, or null.
	/// </summary>
	internal static Dictionary<string, Graph> Build( Func<string, byte[]> read )
	{
		var graphs = new Dictionary<string, Graph>();
		var keep = new List<object>();

		// Part of the engine's base content. Ours only adds a slot to it, so without ours players still move.
		var body = Graph.Load( BodyGraph );
		if ( body is null || body.IsError )
		{
			Log.Warning( $"Installed Sandbox: {BodyGraph} did not load, so players stand still." );
		}
		else
		{
			keep.Add( body );
			graphs[PlayerPath] = body;
			try { keep.Add( graphs[PlayerPath] = PlayerGraph.Build( body ) ); }
			catch ( Exception e ) { Log.Warning( $"Installed Sandbox: no hold poses for the player: {e.Message}" ); }
		}

		foreach ( var (name, make) in Weapons )
		{
			try
			{
				var weapon = new WeaponGraph( read, name, keep );
				var graph = weapon.Create( make( weapon ) );
				graphs[$"weapons/{name}/animations/{name}.ag"] = graph;
				keep.Add( graph );
			}
			catch ( Exception e )
			{
				Log.Warning( $"Installed Sandbox: no animation for {name}: {e.Message}" );
			}
		}

		_keep = keep;
		return graphs;
	}
}

/// <summary>
/// One weapon's clips, and the graphs made of them. A weapon that needs its own graph gets a method in a file of its
/// own, SandboxGraphs.Name.cs, and its line in <see cref="SandboxGraphs"/> calls that instead of <see cref="Gun"/>.
/// </summary>
sealed partial class WeaponGraph
{
	readonly Func<string, byte[]> _read;
	readonly string _folder;
	readonly List<object> _keep;
	readonly Skeleton _skeleton;
	readonly GraphBuilder _b = Graph.Builder;
	readonly Dictionary<string, Clip> _clips = new();
	readonly Dictionary<string, Node> _parameters = new();

	/// <summary>Everything Sandbox sets on any weapon, with the value it starts at.</summary>
	static readonly string[] Bools =
	{
		"b_deploy", "b_attack", "b_attack_dry", "b_attack_has_hit", "b_empty", "b_jump",
		"b_reload", "b_reload_bolt", "b_reload_cancel", "b_reload_finish", "b_reloading_shell",
		"b_button", "b_charge", "b_joystick", "ironsights", "selector_down",
	};

	static readonly (string Name, float Start)[] Floats =
	{
		("reload_duration", 2f), ("ironsights_fire_scale", 1f), ("holdtype_attack", 0f), ("stylus", 0f), ("brake", 0f),
		("joystick_x", 0f), ("joystick_y", 0f), ("throw_blend", 0f), ("throw_type", 0f),
	};

	public WeaponGraph( Func<string, byte[]> read, string folder, List<object> keep )
	{
		_read = read;
		_folder = folder;
		_keep = keep;

		var path = $"weapons/{folder}/animations/{folder}.skel";
		_skeleton = CompiledAnimation.CreateSkeleton( path, Data( path ) ?? throw new Exception( $"{path} is missing" ) );
		_keep.Add( _skeleton );
		_b.WithSkeleton( _skeleton );

		// The builder takes parameters only before the first node.
		foreach ( var name in Bools )
			_parameters[name] = _b.BoolParameter( name );
		foreach ( var (name, start) in Floats )
			_parameters[name] = _b.AddControlParameter( name, NodeKind.Float, new ControlParameterSettings { DefaultFloat = start } );
	}

	/// <summary>Everything weapons have in common goes on last, then the graph is made.</summary>
	public Graph Create( Node root )
	{
		// Bare fists hold nothing.
		if ( _folder != "fists" )
		{
			root = Hold( root, "hand_R" );
			root = Hold( root, "hand_L" );
		}

		return _b.Create( root, "extender_" + _folder );
	}

	/// <summary>
	/// Keeps a hand where it belongs on the weapon after blends and added clips have moved both. The clips carry a bone
	/// for that place. Follows Sandbox's weapon graphs, which all end this way (MIT, see LICENSE.sandbox).
	/// </summary>
	Node Hold( Node pose, string hand ) =>
		_b.TwoBoneIK( pose, hand, _b.BoneTarget( hand + "_to_weapon_ikrule" ), new TwoBoneIKSettings { BlendTime = 0f, WorldSpace = false } );

	Dictionary<string, object> Data( string path )
	{
		var bytes = _read( path );
		return bytes is null ? null : CompiledResource.Read( bytes ).ReadData();
	}

	// ---- Parts ----

	Clip Find( string name )
	{
		if ( _clips.TryGetValue( name, out var clip ) ) return clip;

		var path = $"weapons/{_folder}/animations/{name}.anim";
		if ( Data( path ) is { } data )
		{
			clip = CompiledAnimation.CreateClip( path, data, _skeleton );
			_keep.Add( clip );
		}

		return _clips[name] = clip;
	}

	bool Has( string name ) => Find( name ) is not null;
	Clip Need( string name ) => Find( name ) ?? throw new Exception( $"clip {name} is missing" );

	/// <summary>The names that start with <paramref name="prefix"/> and count up from 01.</summary>
	string[] Numbered( string prefix ) =>
		Enumerable.Range( 1, 12 ).Select( i => $"{prefix}_{i:00}" ).TakeWhile( Has ).ToArray();

	// Pose nodes hold their own playback, so each use gets a new one.
	Node Once( string name ) => _b.Clip( Need( name ), new ClipSettings { Looping = false } );
	Node Loop( string name ) => _b.Clip( Need( name ), new ClipSettings { Looping = true } );
	Node At( string name, float time ) => _b.Pose( Need( name ), new PoseSettings { FixedTime = time } );
	Node At( string name, Node time ) => _b.Pose( Need( name ), time );

	/// <summary>Play over the time the weapon takes to reload.</summary>
	Node Timed( string name ) => _b.DurationScale( Once( name ), Float( "reload_duration" ) );

	/// <summary>One of several clips by chance, picked when it starts.</summary>
	Node Any( params string[] names )
	{
		if ( names.Length == 0 ) throw new Exception( "no clips to pick from" );
		if ( names.Length == 1 ) return Once( names[0] );

		// Each option gets an equal share of what the ones before it left.
		var pick = _b.Selector();
		for ( var i = 0; i < names.Length; i++ )
		{
			var left = names.Length - i;
			var chosen = left == 1 ? _b.Constant( true ) : _b.Compare( _b.RandomFloat(), FloatComparison.LessThan, 1f / left );
			pick.Add( Once( names[i] ), chosen );
		}

		return pick;
	}

	Node Bool( string name ) => _parameters[name];
	Node Float( string name ) => _parameters[name];

	Node Smooth( Node value, float time ) => _b.Ease( value, new EaseSettings { Time = time, Easing = Easing.InOutQuad } );
	Node Smooth( string flag, float time ) => Smooth( _b.Switch( Bool( flag ), 1f, 0f ), time );

	static TransitionSettings In( float seconds ) => new() { Duration = seconds, BlendEasing = Easing.InOutQuad };

	static LayerSettings Added( Node weight = null ) => new() { BlendMode = LayerBlendMode.Additive, Weight = weight };

	/// <summary>
	/// A layer that plays when <paramref name="trigger"/> pulses and is off otherwise. A state can't restart itself, so
	/// two take turns when the trigger comes again before the end.
	/// </summary>
	StateMachineBuilder Shot( Node trigger, Func<Node> pose, float fade = 0.1f )
	{
		var machine = _b.StateMachine();
		var off = machine.AddOffState();
		var one = machine.AddState( pose() );
		var two = machine.AddState( pose() );

		machine.AddTransition( off, one, trigger, In( 0f ) );
		machine.AddTransition( one, two, trigger, In( 0.03f ) );
		machine.AddTransition( two, one, trigger, In( 0.03f ) );
		machine.AddTransition( one, off, machine.Completed( one, fade ), In( fade ) );
		machine.AddTransition( two, off, machine.Completed( two, fade ), In( fade ) );
		return machine;
	}

	/// <summary>A layer with the draw animation of the weapons whose draw is added to the idle pose.</summary>
	StateMachineBuilder Draw( string clip, Node again )
	{
		var machine = _b.StateMachine();
		var draw = machine.AddState( Once( clip ) );
		var off = machine.AddOffState();
		machine.AddTransition( draw, off, machine.Completed( draw, 0.1f ), In( 0.1f ) );
		machine.AddTransition( off, draw, again, In( 0f ) );
		return machine;
	}

	// ---- Weapons ----

	/// <summary>Everything with a trigger and a magazine: draw, idle, aim, fire, dry fire, reload.</summary>
	public Node Gun()
	{
		var deploy = Bool( "b_deploy" );
		var attack = Bool( "b_attack" );
		var dry = Bool( "b_attack_dry" );
		var empty = Bool( "b_empty" );
		var reload = Bool( "b_reload" );
		var cancel = Bool( "b_reload_cancel" );

		var machine = _b.StateMachine();
		var draw = machine.AddState( Once( "deploy" ) );
		var idle = machine.AddState( Rest() );
		machine.AddTransition( idle, draw, deploy, In( 0f ) );

		var full = machine.AddState( Timed( "reload" ) );
		var last = Has( "reload_empty" ) ? machine.AddState( Timed( "reload_empty" ) ) : full;

		foreach ( var from in new[] { idle, draw } )
		{
			if ( last != full )
				machine.AddTransition( from, last, _b.And( reload, empty ), In( 0.1f ) );
			machine.AddTransition( from, full, reload, In( 0.1f ) );
		}

		foreach ( var state in new[] { full, last }.Distinct() )
		{
			machine.AddTransition( state, draw, deploy, In( 0f ) );
			machine.AddTransition( state, idle, _b.Or( cancel, machine.Completed( state, 0.2f ) ), In( 0.2f ) );
		}

		// Only after the draw's own exits: a reload asked for while it ends still wins.
		machine.AddTransition( draw, idle, machine.Completed( draw, 0.15f ), In( 0.15f ) );

		var layers = _b.Layers( machine.Build() );

		// Aiming scales the kick down, except where the weapon has its own shot for it.
		var aimed = Bool( "ironsights" );
		var scale = Float( "ironsights_fire_scale" );
		if ( Has( "fire_ads" ) )
		{
			layers.AddLayer( Shot( _b.And( attack, _b.Not( aimed ) ), () => Any( Numbered( "fire" ) ) ), Added() );
			layers.AddLayer( Shot( _b.And( attack, aimed ), () => Once( "fire_ads" ) ), Added() );
		}
		else
		{
			layers.AddLayer( Shot( attack, () => Any( Numbered( "fire" ) ) ), Added( scale ) );
		}

		// These weapons' shots only move the gun; the finger, trigger and bolt have a clip of their own.
		if ( Has( "trigger" ) )
			layers.AddLayer( Shot( attack, () => Once( "trigger" ), 0.05f ), Added() );

		if ( Has( "dry_ads" ) )
		{
			layers.AddLayer( Shot( _b.And( dry, _b.Not( aimed ) ), () => Once( "dry" ) ), Added() );
			layers.AddLayer( Shot( _b.And( dry, aimed ), () => Once( "dry_ads" ) ), Added() );
		}
		else if ( Has( "dry" ) )
		{
			layers.AddLayer( Shot( dry, () => Once( "dry" ) ), Added( scale ) );
		}

		// The last shot leaves the slide back. It comes in as the shot's own slide movement goes out, or the two would
		// add up. Sandbox only updates b_empty on a shot and at the start of a reload.
		if ( Has( "last" ) )
		{
			var slide = _b.StateMachine();
			var closed = slide.AddOffState();
			var open = slide.AddState( At( "last", 1f ) );
			slide.AddTransition( closed, open, _b.And( attack, empty ), new TransitionSettings { Duration = 0.16f, BlendEasing = Easing.InCubic } );
			// A reload that is broken off leaves it back too.
			slide.AddTransition( closed, open, _b.And( cancel, empty ), In( 0.2f ) );
			slide.AddTransition( open, closed, _b.Or( reload, deploy ), In( 0.1f ) );
			layers.AddLayer( slide, Added() );
		}

		return layers;
	}

	/// <summary>Idle, and aiming where the weapon has a pose for it.</summary>
	Node Rest()
	{
		if ( !Has( "aim" ) ) return Loop( "idle" );
		if ( !Has( "aim_in" ) ) return _b.Blend( Loop( "idle" ), Loop( "aim" ), Smooth( "ironsights", 0.2f ) );

		var aimed = Bool( "ironsights" );
		var lowered = _b.Not( aimed );

		var machine = _b.StateMachine();
		var idle = machine.AddState( Loop( "idle" ) );
		var raise = machine.AddState( Once( "aim_in" ) );
		var aim = machine.AddState( Loop( "aim" ) );
		var lower = machine.AddState( Once( "aim_out" ) );

		// Coming back from a reload while still aiming.
		machine.SetEntryCondition( aim, aimed );

		machine.AddTransition( idle, raise, aimed, In( 0.1f ) );
		machine.AddTransition( raise, lower, lowered, In( 0.2f ) );
		machine.AddTransition( raise, aim, machine.Completed( raise, 0.1f ), In( 0.1f ) );
		machine.AddTransition( aim, lower, lowered, In( 0.1f ) );
		machine.AddTransition( lower, raise, aimed, In( 0.2f ) );
		machine.AddTransition( lower, idle, machine.Completed( lower, 0.1f ), In( 0.1f ) );
		return machine.Build();
	}

	public Node Crowbar()
	{
		var hit = Bool( "b_attack_has_hit" );
		return Melee( () => _b.Selector()
			.Add( Any( Numbered( "hit" ) ), hit )
			.Add( Any( Numbered( "swing" ) ), _b.Constant( true ) ) );
	}

	public Node Fists()
	{
		var hit = Bool( "b_attack_has_hit" );
		var miss = _b.Not( hit );
		var right = _b.Compare( Float( "holdtype_attack" ), FloatComparison.GreaterThan, 0.5f );
		return Melee( () => _b.Selector()
			.Add( Any( Numbered( "right_hit" ) ), _b.And( right, hit ) )
			.Add( Any( Numbered( "right_miss" ) ), _b.And( right, miss ) )
			.Add( Any( Numbered( "left_hit" ) ), hit )
			.Add( Any( Numbered( "left_miss" ) ), _b.Constant( true ) ) );
	}

	/// <summary>Draw, idle and whole-body swings.</summary>
	Node Melee( Func<Node> swing )
	{
		var deploy = Bool( "b_deploy" );
		var attack = Bool( "b_attack" );

		var machine = _b.StateMachine();
		var draw = machine.AddState( Once( "deploy" ) );
		var idle = machine.AddState( Loop( "idle" ) );
		var one = machine.AddState( swing() );
		var two = machine.AddState( swing() );

		foreach ( var state in new[] { idle, one, two } )
			machine.AddTransition( state, draw, deploy, In( 0f ) );

		foreach ( var state in new[] { draw, idle, two } )
			machine.AddTransition( state, one, attack, In( 0.05f ) );
		machine.AddTransition( one, two, attack, In( 0.05f ) );

		foreach ( var state in new[] { draw, one, two } )
			machine.AddTransition( state, idle, machine.Completed( state, 0.2f ), In( 0.2f ) );

		return machine.Build();
	}

	public Node Physgun()
	{
		var button = Bool( "b_button" );

		var press = _b.StateMachine();
		var off = press.AddOffState();
		var down = press.AddState( Once( "button_press" ) );
		var up = press.AddState( Once( "button_release" ) );
		press.AddTransition( off, down, button, In( 0.05f ) );
		press.AddTransition( down, up, _b.Not( button ), In( 0.1f ) );
		press.AddTransition( up, down, button, In( 0.1f ) );
		press.AddTransition( up, off, press.Completed( up, 0.1f ), In( 0.1f ) );

		return _b.Layers( Loop( "idle" ) )
			.AddLayer( At( "claws", Smooth( Float( "stylus" ), 0.15f ) ), new LayerSettings { BoneMask = _b.BoneMask( "claws" ) } )
			.AddLayer( At( "brake", Smooth( Float( "brake" ), 0.15f ) ), Added() )
			.AddLayer( press, Added() )
			.AddLayer( Draw( "draw", Bool( "b_deploy" ) ), Added() );
	}

	public Node Toolgun()
	{
		var attack = Bool( "b_attack" );
		var selected = Bool( "selector_down" );

		// The stick's clip is a three by three grid of poses, laid out in a circle as in Sandbox's toolgun.ag (MIT, see
		// LICENSE.sandbox): y goes up with every frame, x goes down with every row.
		var stick = _b.BlendSpace2D( Float( "joystick_x" ), Float( "joystick_y" ) );
		for ( var i = 0; i < 9; i++ )
		{
			var place = new Vector2( 1 - i / 3, i % 3 - 1 );
			stick.Add( place.Length > 1f ? place.Normal : place, At( "joystick", i / 8f ) );
		}

		// The hand flicks the selector down or back; the switch itself stays where it was put.
		var flick = _b.StateMachine();
		var centered = flick.AddOffState();
		var down = flick.AddState( Once( "selector_down" ) );
		var lowered = flick.AddOffState();
		var center = flick.AddState( Once( "selector_center" ) );
		flick.AddTransition( centered, down, selected, In( 0.05f ) );
		flick.AddTransition( down, lowered, flick.Completed( down, 0.1f ), In( 0.1f ) );
		flick.AddTransition( lowered, center, _b.Not( selected ), In( 0.05f ) );
		flick.AddTransition( center, centered, flick.Completed( center, 0.1f ), In( 0.1f ) );

		var recoil = Enumerable.Range( 2, 9 ).Select( i => $"recoil_{i:00}" ).Where( Has ).Prepend( "recoil" ).ToArray();

		return _b.Layers( Loop( "idle" ) )
			.AddLayer( At( "selector", Smooth( _b.Switch( selected, 0.5f, 0f ), 0.15f ) ), Added() )
			.AddLayer( stick, new LayerSettings { BlendMode = LayerBlendMode.Additive, Weight = Smooth( "b_joystick", 0.12f ), BoneMask = _b.BoneMask( "joystick_hand" ) } )
			.AddLayer( flick, Added() )
			.AddLayer( Shot( attack, () => Any( recoil ) ), Added() )
			.AddLayer( Shot( attack, () => Once( "trigger" ), 0.05f ), Added() )
			.AddLayer( Draw( "deploy", Bool( "b_deploy" ) ), Added() );
	}

	public Node Grenade()
	{
		// Sandbox pulses b_reload for the next grenade in hand.
		var again = _b.Or( Bool( "b_deploy" ), Bool( "b_reload" ) );
		var attack = Bool( "b_attack" );
		var near = _b.Compare( Float( "throw_type" ), FloatComparison.GreaterThan, 0.5f );

		var machine = _b.StateMachine();
		var idle = machine.AddState( Loop( "idle" ) );
		var pull = machine.AddState( Once( "pull_pin" ) );

		// The pin stays where pulling it left it while the arm aims.
		var hold = machine.AddState( _b.Layers( At( "throw_strength", Float( "throw_blend" ) ) )
			.AddLayer( At( "pull_pin", 1f ), new LayerSettings { BoneMask = _b.BoneMask( "Pin" ) } ) );

		// Ends with the hand out of view and stays there until the next grenade.
		var thrown = machine.AddState( _b.Selector()
			.Add( Once( "throw_near" ), near )
			.Add( Once( "throw_far" ), _b.Constant( true ) ) );

		machine.AddTransition( idle, pull, Bool( "b_charge" ), In( 0.1f ) );
		machine.AddTransition( pull, thrown, attack, In( 0.1f ) );
		machine.AddTransition( hold, thrown, attack, In( 0.05f ) );
		foreach ( var state in new[] { pull, hold, thrown } )
			machine.AddTransition( state, idle, again, In( 0f ) );
		machine.AddTransition( pull, hold, machine.Completed( pull, 0.15f ), In( 0.15f ) );

		return _b.Layers( machine.Build() ).AddLayer( Draw( "deploy", again ), Added() );
	}
}
