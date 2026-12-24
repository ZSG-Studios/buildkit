// Timing follows Sandbox's m4a1.ag and m4a1_fire.ag (MIT, see LICENSE.sandbox).
using static Sandbox.Animation.GraphBuilder;

namespace Buildkit.Extender;

sealed partial class WeaponGraph
{
	/// <summary>The M4: draw, idle and aim, a shot picked by chance, dry fire, reload.</summary>
	public Node M4a1() => Rifle();

	/// <summary>
	/// A two-handed rifle. It differs from <see cref="Gun"/> in that a shot or a dry pull ends when a reload starts, and
	/// the trigger moves with both.
	/// </summary>
	Node Rifle()
	{
		var deploy = Bool( "b_deploy" );
		var attack = Bool( "b_attack" );
		var dry = Bool( "b_attack_dry" );
		var reload = Bool( "b_reload" );
		var cancel = Bool( "b_reload_cancel" );
		var finish = Bool( "b_reload_finish" );
		var aimed = Bool( "ironsights" );

		var machine = _b.StateMachine();
		var draw = machine.AddState( Once( "deploy" ) );
		var idle = machine.AddState( Rest() );
		var full = machine.AddState( Timed( "reload" ) );
		var last = machine.AddState( Timed( "reload_empty" ) );

		foreach ( var from in new[] { idle, draw } )
		{
			machine.AddTransition( from, last, _b.And( reload, Bool( "b_empty" ) ), In( 0.06f ) );
			machine.AddTransition( from, full, reload, In( 0.06f ) );
		}

		foreach ( var state in new[] { full, last } )
		{
			machine.AddTransition( state, draw, deploy, In( 0f ) );
			machine.AddTransition( state, idle, _b.Or( _b.Or( attack, cancel ), _b.Or( finish, machine.Completed( state, 0.06f ) ) ), In( 0.06f ) );
		}

		machine.AddTransition( idle, draw, deploy, In( 0f ) );
		// A shot or aiming cuts the draw short.
		machine.AddTransition( draw, idle, _b.Or( attack, aimed ), In( 0.02f ) );
		machine.AddTransition( draw, idle, machine.Completed( draw, 0.2f ), In( 0.2f ) );

		// Two shot states take turns, so that full auto starts a new kick on every round.
		var shots = _b.StateMachine();
		var off = shots.AddOffState();
		var one = shots.AddState( WithTrigger( Any( Numbered( "fire" ) ) ) );
		var two = shots.AddState( WithTrigger( Any( Numbered( "fire" ) ) ) );
		var click = shots.AddState( WithTrigger( Once( "dry" ) ) );

		shots.AddTransition( off, one, attack, In( 0.025f ) );
		shots.AddTransition( one, two, attack, In( 0.025f ) );
		shots.AddTransition( two, one, attack, In( 0.025f ) );
		shots.AddTransition( click, one, attack, In( 0.025f ) );

		foreach ( var from in new[] { off, one, two } )
			shots.AddTransition( from, click, dry, In( 0.03f ) );

		foreach ( var state in new[] { one, two, click } )
			shots.AddTransition( state, off, _b.Or( reload, shots.Completed( state, 0.05f ) ), In( 0.05f ) );

		return _b.Layers( machine.Build() )
			.AddLayer( shots, Added( Float( "ironsights_fire_scale" ) ) );
	}

	/// <summary>A shot's clip, with the finger and trigger where the weapon has a clip for them.</summary>
	Node WithTrigger( Node shot ) => Has( "trigger" ) ? _b.Layers( shot ).AddLayer( Once( "trigger" ), Added() ) : shot;
}
