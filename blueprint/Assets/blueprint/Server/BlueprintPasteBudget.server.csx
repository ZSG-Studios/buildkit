//
// Host only. What one paste may do on its turn: the driver hands each running paste one, cut from the
// server-wide budget for the tick, and takes back what it spent.
//

/// <summary>
/// One paste's allowance for one turn.
/// </summary>
public sealed class BlueprintPasteBudget
{
	/// <summary>
	/// The most roots it may bring in.
	/// </summary>
	public int Roots { get; set; }

	/// <summary>
	/// The objects, children included, it may still bring in. Spending can take it below zero once,
	/// for the one root a turn always brings in.
	/// </summary>
	public int Objects { get; set; }

	/// <summary>
	/// The most constrained roots it may re-send after switching its constraints on; 0 for all.
	/// </summary>
	public int Release { get; set; }

	/// <summary>
	/// Bring in one root even if it is bigger than <see cref="Objects"/>, so a huge root still comes in.
	/// </summary>
	public bool AtLeastOne { get; set; }

	/// <summary>
	/// The objects brought in so far this turn.
	/// </summary>
	public int Spent { get; set; }

	/// <summary>
	/// Records <paramref name="objects"/> brought in.
	/// </summary>
	public void Spend( int objects )
	{
		Spent += objects;
		Objects = Objects == int.MaxValue ? int.MaxValue : Objects - objects;
	}
}
