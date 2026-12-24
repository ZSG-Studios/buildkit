using Sandbox.UI;

namespace Buildkit.Extender;

/// <summary>
/// The rope tool's row of materials. Its render is laid out against the nearest positioned panel, and Sandbox's row is
/// not one, so the render took the size of the whole menu and showed the wrong ropes.
/// </summary>
internal static class RopeSwatches
{
	private const string Done = "extender-rope-row";

	internal static void Place( Panel menu )
	{
		if ( menu.HasClass( Done ) ) return;

		menu.AddClass( Done );
		menu.StyleSheet.Parse( "RopeMaterialControl .swatches { position: relative; }" );
	}
}
