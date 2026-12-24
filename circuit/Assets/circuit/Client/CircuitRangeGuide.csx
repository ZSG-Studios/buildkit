/// <summary>Local Wire overlay for the aimed or pinned part: how far it reaches and which way.</summary>
public static class CircuitRangeGuide
{
	public static float Reach( CircuitComponent part ) => Reach( part, Networking.IsHost );

	/// <summary>The host works it out; everyone else draws what the host published.</summary>
	public static float Reach( CircuitComponent part, bool host ) =>
		!part.IsValid() ? 0 : host ? CircuitRangeSync.Local( part ) : part.GuideReach;

	public static bool Directional( CircuitComponent part ) =>
		part is CircuitRanger || part is CircuitForcer || part is CircuitWeldLatch ||
		(part is CircuitTargetFinder finder && finder.TraceOnly);

	public static void Draw( CircuitComponent part, CircuitDebugCover cover = null )
	{
		CircuitDebugView.Last().Cover = cover;
		CircuitDebugView.Draw( part, true );
		CircuitDebugView.Last().Cover = null;
	}
}
