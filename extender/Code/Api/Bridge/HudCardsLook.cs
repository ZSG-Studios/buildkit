using Sandbox;

namespace Buildkit.Extender;

public static partial class HudCards
{
	// Hidden with the rest of the HUD, as the camera and Photo Mode hide it.
	static HudCards()
	{
		Hidden = () => !Hud.IsVisible( HudElement.Vitals ) && !Hud.IsVisible( HudElement.Notices );
	}
}
