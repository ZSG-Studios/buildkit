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
	/// The step this allowance was reset for: the runner stamps its budgets once per step and reuses the
	/// objects, so no step allocates them again.
	/// </summary>
	public int Stamp { get; set; }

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
	/// Do one item only: one batch of roots, or the constraint switch-on, or one re-send batch. The
	/// runner sets it so each turn is one timed item; a paste run by hand does everything it may.
	/// </summary>
	public bool OneItem { get; set; }

	/// <summary>
	/// The <see cref="BlueprintClock"/> time after which a batch stops early (after at least one root
	/// or re-send): the end of the paste lane's window. Infinity for no deadline.
	/// </summary>
	public double DeadlineMs { get; set; } = double.PositiveInfinity;

	/// <summary>
	/// The items done on this turn (a batch of roots, the switch-on, a re-send batch, a cancel).
	/// </summary>
	public int Items { get; set; }

	/// <summary>
	/// The roots brought in so far with this allowance (it may last several turns of one step).
	/// </summary>
	public int Rooted { get; set; }

	/// <summary>
	/// The roots re-sent so far with this allowance.
	/// </summary>
	public int Released { get; set; }

	/// <summary>
	/// The objects brought in so far with this allowance.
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
