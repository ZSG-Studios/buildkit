/// <summary>
/// What the host remembers about one player's stacking: their running job, the copies they have
/// in the world and when they started recent stacks.
/// </summary>
public sealed class StackPlayerState
{
	/// <summary>
	/// The stack still being placed, or null.
	/// </summary>
	public StackJob Active { get; set; }

	/// <summary>
	/// Copies this player stacked (destroyed ones are dropped by <see cref="Alive"/>).
	/// </summary>
	public List<GameObject> Copies { get; set; } = new();

	/// <summary>
	/// When this player started stacks, for the rate limit.
	/// </summary>
	public List<float> Starts { get; set; } = new();

	/// <summary>
	/// When this player sent stack requests that were let through to the checks, for
	/// <see cref="StackPolicy.MaxRequestsPerSecond"/>.
	/// </summary>
	public List<float> Requests { get; set; } = new();

	/// <summary>
	/// Whether a stack of this player's is still being placed.
	/// </summary>
	public bool IsBusy() => Active is not null && !Active.Done;

	/// <summary>
	/// How many of this player's copies still exist.
	/// </summary>
	public int Alive()
	{
		Copies.RemoveAll( go => !go.IsValid() );
		return Copies.Count;
	}
}
