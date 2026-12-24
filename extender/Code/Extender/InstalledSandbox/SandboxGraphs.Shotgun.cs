using Sandbox.Animation;
using static Sandbox.Animation.GraphBuilder;

namespace Buildkit.Extender;

sealed partial class WeaponGraph
{
	/// <summary>
	/// How long the raise from empty takes. Sandbox gives it the half second before the first shell, too short for a
	/// clip that loads one itself, so it runs on into that shell's time.
	/// </summary>
	const float ShotgunEmptyRaise = 1f;

	/// <summary>Draw, idle and aim, fire, dry fire, and a reload that raises, loads shell by shell and finishes.</summary>
	public Node Shotgun()
	{
		var deploy = Bool( "b_deploy" );
		var attack = Bool( "b_attack" );
		var reload = Bool( "b_reload" );
		var shell = Bool( "b_reloading_shell" );
		var cancel = Bool( "b_reload_cancel" );
		var finish = Bool( "b_reload_finish" );
		var empty = Bool( "b_empty" );

		var machine = _b.StateMachine();
		var draw = machine.AddState( Once( "deploy" ) );
		var idle = machine.AddState( Rest() );
		var raise = machine.AddState( Timed( "reload" ) );
		var raiseEmpty = machine.AddState( _b.DurationScale( Once( "reload_empty" ), _b.Constant( ShotgunEmptyRaise ) ) );
		var one = machine.AddState( Timed( "shell" ) );
		var two = machine.AddState( Timed( "shell" ) );
		var end = machine.AddState( Once( "finish" ) );

		machine.AddTransition( idle, draw, deploy, In( 0f ) );
		foreach ( var from in new[] { idle, draw, end } )
		{
			machine.AddTransition( from, raiseEmpty, _b.And( reload, empty ), In( 0.1f ) );
			machine.AddTransition( from, raise, reload, In( 0.1f ) );
		}

		// The last shell and the finish can come in the same frame, so the finish goes first.
		foreach ( var state in new[] { raise, raiseEmpty, one, two } )
		{
			machine.AddTransition( state, draw, deploy, In( 0f ) );
			machine.AddTransition( state, idle, cancel, In( 0.2f ) );
			machine.AddTransition( state, end, finish, In( 0.1f ) );
		}

		// The raise from empty is not cut by the first shell. Later shells then start from idle.
		machine.AddTransition( raise, one, shell, In( 0.08f ) );
		machine.AddTransition( one, two, shell, In( 0.08f ) );
		machine.AddTransition( two, one, shell, In( 0.08f ) );
		machine.AddTransition( raiseEmpty, idle, machine.Completed( raiseEmpty, 0.1f ), In( 0.1f ) );
		machine.AddTransition( idle, one, shell, In( 0.08f ) );
		machine.AddTransition( idle, end, finish, In( 0.1f ) );

		machine.AddTransition( end, draw, deploy, In( 0f ) );
		// A shot cuts the finish short.
		machine.AddTransition( end, idle, _b.Or( attack, machine.Completed( end, 0.2f ) ), In( 0.2f ) );

		// Only after the draw's own exits: a reload asked for while it ends still wins.
		machine.AddTransition( draw, idle, machine.Completed( draw, 0.15f ), In( 0.15f ) );

		// Aiming scales the kick and the dry pull down.
		var scale = Float( "ironsights_fire_scale" );
		return _b.Layers( machine.Build() )
			.AddLayer( Shot( attack, () => Once( "fire_01" ) ), Added( scale ) )
			.AddLayer( Shot( Bool( "b_attack_dry" ), () => Once( "dry" ) ), Added( scale ) );
	}
}
