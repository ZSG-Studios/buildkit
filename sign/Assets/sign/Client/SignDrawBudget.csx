/// <summary>
/// What drawing screens may cost this client. At most <see cref="MaxDrawn"/> screens have panels,
/// nearest first, and at most <see cref="MaxAnimatedPerFrame"/> animated screens move in one frame:
/// with more, they take turns. Placeholders still refresh four times a second.
/// </summary>
public static class SignDrawBudget
{
	public const int MaxDrawn = 96;
	public const int MaxAnimatedPerFrame = 24;

	sealed class SignDrawState
	{
		public readonly List<SignView> Drawn = new();
		public float FrameTime = -1f;
		public int Frame;
		public int Asked;
		public int LastAsked;
		public int Orders;
	}

	static readonly SignDrawState state = new();

	public static int NextOrder() => state.Orders++;

	public static int Count() => state.Drawn.Count;

	/// <summary>Whether this view may have panels. A nearer one takes the farthest one's place when full.</summary>
	public static bool Admit( SignView view, float distance )
	{
		if ( state.Drawn.Contains( view ) ) return true;
		if ( state.Drawn.Count < MaxDrawn )
		{
			state.Drawn.Add( view );
			return true;
		}

		SignView farthest = null;
		foreach ( var other in state.Drawn )
			if ( farthest is null || other.Distance() > farthest.Distance() ) farthest = other;
		if ( farthest is null || farthest.Distance() <= distance + 32f ) return false;

		farthest.Close();
		state.Drawn.Add( view );
		return true;
	}

	public static void Release( SignView view ) => state.Drawn.Remove( view );

	/// <summary>Whether an animated view moves this frame.</summary>
	public static bool Turn( int order )
	{
		if ( state.FrameTime != Time.Now )
		{
			state.FrameTime = Time.Now;
			state.Frame++;
			state.LastAsked = state.Asked;
			state.Asked = 0;
		}
		state.Asked++;
		return Due( order, state.Frame, state.LastAsked );
	}

	/// <summary>The turn-taking rule: with more animated views than the limit, each moves every Nth frame.</summary>
	public static bool Due( int order, int frame, int animated )
	{
		var every = Math.Max( 1, (animated + MaxAnimatedPerFrame - 1) / MaxAnimatedPerFrame );
		return (order + frame) % every == 0;
	}

	/// <summary>Closes every drawn screen; tests use it to start clean.</summary>
	public static void Clear()
	{
		foreach ( var view in state.Drawn.ToList() ) view.Close();
		state.Drawn.Clear();
	}
}
