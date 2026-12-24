using Sandbox.Animation;
using static Sandbox.Animation.GraphBuilder;

namespace Buildkit.Extender;

sealed partial class WeaponGraph
{
	/// <summary>
	/// Draw, idle and aim, fire, dry fire, the bolt after the trigger is let go, and reload. Sandbox hides the view
	/// model itself once the scope is up.
	/// </summary>
	public Node Sniper()
	{
		var deploy = Bool( "b_deploy" );
		var attack = Bool( "b_attack" );
		var reload = Bool( "b_reload" );
		var cancel = Bool( "b_reload_cancel" );

		var machine = _b.StateMachine();
		var draw = machine.AddState( Once( "deploy" ) );
		var idle = machine.AddState( Rest() );
		var full = machine.AddState( Timed( "reload" ) );
		var bolt = machine.AddState( Once( "bolt" ) );

		machine.AddTransition( idle, draw, deploy, In( 0f ) );
		// The last round's reload can come while the bolt is still moving.
		foreach ( var from in new[] { idle, draw, bolt } )
			machine.AddTransition( from, full, reload, In( 0.1f ) );
		machine.AddTransition( idle, bolt, Bool( "b_reload_bolt" ), In( 0.1f ) );

		machine.AddTransition( bolt, draw, deploy, In( 0f ) );
		machine.AddTransition( bolt, idle, machine.Completed( bolt, 0.2f ), In( 0.2f ) );
		machine.AddTransition( full, draw, deploy, In( 0f ) );
		machine.AddTransition( full, idle, _b.Or( cancel, machine.Completed( full, 0.2f ) ), In( 0.2f ) );

		// Only after the draw's own exits: a reload asked for while it ends still wins.
		machine.AddTransition( draw, idle, machine.Completed( draw, 0.15f ), In( 0.15f ) );

		// The shot only moves the gun; the trigger has a clip of its own.
		var scale = Float( "ironsights_fire_scale" );
		return _b.Layers( machine.Build() )
			.AddLayer( Shot( attack, () => Once( "fire_01" ) ), Added( scale ) )
			.AddLayer( Shot( attack, () => Once( "trigger" ), 0.05f ), Added() )
			.AddLayer( Shot( Bool( "b_attack_dry" ), () => Once( "dry" ) ), Added( scale ) );
	}
}
