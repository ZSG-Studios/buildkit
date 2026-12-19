/// <summary>
/// Where Circuit draws its overlays (wire beams, screen text and pixels): only on machines with a
/// view, and only near the camera, so a server full of contraptions doesn't draw every wire and
/// pixel on every client each frame.
/// </summary>
public static class CircuitView
{
	/// <summary>
	/// How far from the camera overlays are drawn, in units.
	/// </summary>
	public const float DrawDistance = 3000;

	/// <summary>
	/// Whether something at <paramref name="position"/> is worth drawing now: not on a dedicated
	/// server, and within <see cref="DrawDistance"/> of the scene's camera (when there is one).
	/// </summary>
	public static bool Near( Vector3 position )
	{
		if ( Application.IsDedicatedServer ) return false;

		var camera = Game.ActiveScene?.Camera;
		return camera is null || camera.WorldPosition.DistanceSquared( position ) <= DrawDistance * DrawDistance;
	}
}
