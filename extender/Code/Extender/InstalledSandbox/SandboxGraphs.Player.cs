// The slot, its mask and the bend with the view follow Sandbox's sandbox_player.ag (MIT, see LICENSE.sandbox).
using Sandbox.Animation;
using static Sandbox.Animation.GraphBuilder;

namespace Buildkit.Extender;

/// <summary>
/// The player body's graph: the engine's own for people, with a slot named "hold_pose" on top. A weapon can put a pose
/// for the upper body there, as Access does for its keys, hackpad and tablet.
/// </summary>
internal static class PlayerGraph
{
	const string Skeleton = "models/citizen_human/animgraphs/human.skel";

	// The engine doesn't tell what a parameter starts at. Every number and switch not named here starts at zero or off,
	// and every choice at its first option.
	static readonly HashSet<string> StartAtOne = new()
	{
		"aim_body_weight", "aim_head_weight", "b_grounded", "scale_height", "speed_reload", "speed_scale",
	};

	internal static Graph Build( Graph people )
	{
		var b = Graph.Builder;
		b.Skeleton = Skeleton;

		// The inner graph follows parameters of the same name out here.
		Node pitch = null;
		foreach ( var parameter in people.Parameters )
		{
			var one = StartAtOne.Contains( parameter.Name );
			var node = b.AddControlParameter( parameter.Name, KindOf( parameter.Type ), new ControlParameterSettings
			{
				Min = parameter.MinValue,
				Max = parameter.MaxValue,
				Options = parameter.Options,
				DefaultFloat = one ? 1f : 0f,
				DefaultBool = one,
				DefaultID = parameter.Options.FirstOrDefault() ?? "",
			} );

			if ( parameter.Name == "aim_body_pitch" ) pitch = node;
		}

		if ( pitch is null ) throw new Exception( "the engine's graph has no aim_body_pitch" );
		var bend = b.AddControlParameter( "hold_pose_pitch_weight", NodeKind.Float, new ControlParameterSettings { Max = 1f, DefaultFloat = 1f } );

		var slot = b.ExternalGraphSlot( "hold_pose", b.ReferencePose() );
		var filled = b.Switch( b.IsExternalGraphSlotFilled( slot ), 1f, 0f );

		var held = b.Layers( b.ReferencedGraph( people ) ).AddLayer( slot, new LayerSettings
		{
			Weight = filled,
			BoneMask = b.BoneMask( "upper_body" ),
			BlendMode = LayerBlendMode.ModelSpace,
		} );

		// The pose replaces the body's own aiming, so the back bends with the view instead.
		var root = b.LookAt( held, b.Clamp( pitch, -60f, 60f ), b.Constant( 0f ), new LookAtSettings
		{
			ReferenceBone = "root_IK",
			Bones = new LookAtBone[] { new( "spine_2", 1f ), new( "spine_1", 1f ), new( "spine_0", 1f ) },
			Weight = b.Multiply( filled, bend ),
			PitchLimit = 60f,
		} );

		return b.Create( root, "extender_player" );
	}

	static NodeKind KindOf( Type type ) =>
		type == typeof( bool ) ? NodeKind.Bool :
		type == typeof( string ) ? NodeKind.Id :
		type == typeof( Vector3 ) ? NodeKind.Vector :
		type == typeof( Transform ) ? NodeKind.Target :
		NodeKind.Float;
}
