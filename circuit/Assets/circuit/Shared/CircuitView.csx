/// <summary>
/// Where Circuit draws its overlays (wire lines, screen text and pixels): only on machines with a
/// view, and only near the camera, so a server full of contraptions doesn't draw every wire and
/// pixel on every client each frame.
/// <para>
/// The view test is the scene's camera: no camera (a dedicated server, or an editor without a
/// camera) draws nothing. Scripts can't ask for <c>Application.IsDedicatedServer</c> — the name is
/// unavailable in script modules, and reading it from an engine callback threw (seen on every
/// screen and wire beam before this check) — so the camera is the whole answer.
/// </para>
/// </summary>
public static class CircuitView
{
	/// <summary>
	/// How far from the camera overlays are drawn, in units.
	/// </summary>
	public const float DrawDistance = 3000;

	/// <summary>
	/// Whether something at <paramref name="position"/> is worth drawing now: not on a machine
	/// without a view (a dedicated server), and within <see cref="DrawDistance"/> of the scene's
	/// camera (when there is one).
	/// </summary>
	public static bool Near( Vector3 position )
	{
		var camera = Game.ActiveScene?.Camera;
		return camera is not null && camera.WorldPosition.DistanceSquared( position ) <= DrawDistance * DrawDistance;
	}
}
