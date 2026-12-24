// Uses M4a1's Rifle(): timing follows Sandbox's m4a1.ag and m4a1_fire.ag (MIT, see LICENSE.sandbox).
using static Sandbox.Animation.GraphBuilder;

namespace Buildkit.Extender;

sealed partial class WeaponGraph
{
	/// <summary>
	/// The MP5: handled like the M4, with no pose for aiming and no trigger clip. Its grenade launcher pulses
	/// b_attack like any other shot.
	/// </summary>
	public Node Mp5() => Rifle();
}
