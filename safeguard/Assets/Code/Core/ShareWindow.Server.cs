namespace Buildkit.Safeguard;

/// <summary>One host clock reading and the current validated settings for a decision.</summary>
public readonly record struct ShareWindow( double Now, int Seconds, int Limit )
{
	public bool Valid => double.IsFinite( Now ) && Now >= 0 && Seconds is >= 1 and <= 86_400
		&& Limit is >= 0 and <= 64 && Now + Seconds > Now;
}
