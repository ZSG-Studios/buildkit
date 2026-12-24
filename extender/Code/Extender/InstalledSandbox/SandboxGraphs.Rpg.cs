using Sandbox.Animation;
using static Sandbox.Animation.GraphBuilder;

namespace Buildkit.Extender;

sealed partial class WeaponGraph
{
	/// <summary>Draw, idle, fire, dry fire and reload. It has no aim, and guiding a rocket moves nothing.</summary>
	public Node Rpg()
	{
		var deploy = Bool( "b_deploy" );
		var attack = Bool( "b_attack" );
		var reload = Bool( "b_reload" );
		var cancel = Bool( "b_reload_cancel" );

		var machine = _b.StateMachine();
		var draw = machine.AddState( Once( "deploy" ) );
		var idle = machine.AddState( Loop( "idle" ) );
		var full = machine.AddState( Timed( "reload" ) );

		machine.AddTransition( idle, draw, deploy, In( 0f ) );
		machine.AddTransition( idle, full, reload, In( 0.1f ) );
		machine.AddTransition( draw, full, reload, In( 0.1f ) );
		machine.AddTransition( full, draw, deploy, In( 0f ) );
		machine.AddTransition( full, idle, _b.Or( cancel, machine.Completed( full, 0.2f ) ), In( 0.2f ) );

		// Only after the draw's own exits: a reload asked for while it ends still wins.
		machine.AddTransition( draw, idle, machine.Completed( draw, 0.15f ), In( 0.15f ) );

		return _b.Layers( machine.Build() )
			.AddLayer( Shot( attack, () => Once( "fire_01" ) ), Added() )
			.AddLayer( Shot( Bool( "b_attack_dry" ), () => Once( "dry" ) ), Added() );
	}
}
