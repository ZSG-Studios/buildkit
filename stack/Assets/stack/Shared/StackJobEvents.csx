/// <summary>
/// What the host tells the tool while a queued stack is placed. Every member is optional.
/// </summary>
public sealed class StackJobEvents
{
	/// <summary>
	/// Whether the job should go on (the tool and its player still exist). Null means yes.
	/// </summary>
	public System.Func<bool> Alive { get; set; }

	/// <summary>
	/// A copy was placed: the copy, and how many copies are still to come.
	/// </summary>
	public System.Action<GameObject, int> Spawned { get; set; }

	/// <summary>
	/// The copies placed in one step (one tick), reported together after <see cref="Spawned"/> has run
	/// for each, so they can be handled in one go (one undo-history update, one limits count). The
	/// list is reused for the next step: read it, don't keep it.
	/// </summary>
	public System.Action<List<GameObject>> Placed { get; set; }

	/// <summary>
	/// The job is over, with every copy it placed (possibly fewer than asked if it was stopped).
	/// </summary>
	public System.Action<List<GameObject>> Finished { get; set; }
}
