/// <summary>
/// Host only. Measures what Align's requests cost the host. Align has no per-tick work: each
/// request is one pick, one average or one single-object move, run in the RPC that asked for it.
/// Every admitted request is timed into <see cref="Requests"/>, a measure-only lane (limit 0) whose
/// window is the step the request arrived in, and the slowest request of each kind is kept.
/// <see cref="AlignPolicy.MaxRequestsPerTickTotal"/> times the slowest request is Align's bound in
/// one step.
/// </summary>
public sealed class AlignRequestMeter
{
	readonly AlignTickBudget requests = new AlignTickBudget { Name = "Requests" };
	double window = double.NaN;

	/// <summary>
	/// The measure-only lane: this step's request time (<see cref="AlignTickBudget.Spent"/>), count
	/// and slowest request (<see cref="AlignTickBudget.LargestItemMs"/>).
	/// </summary>
	public AlignTickBudget Requests => requests;

	/// <summary>
	/// The slowest hit, bounds-centre, line, plane or multi-click pick, in milliseconds (lifetime).
	/// </summary>
	public double LargestPickMs { get; set; }

	/// <summary>
	/// The slowest bone or attachment pick, in milliseconds (lifetime). These read the model's
	/// bones or attachments, so they are the heaviest pick.
	/// </summary>
	public double LargestModelPointMs { get; set; }

	/// <summary>
	/// The slowest average, in milliseconds (lifetime).
	/// </summary>
	public double LargestAverageMs { get; set; }

	/// <summary>
	/// The slowest action (one move with its undo marker), in milliseconds (lifetime).
	/// </summary>
	public double LargestActMs { get; set; }

	/// <summary>
	/// The slowest request of any kind, in milliseconds (lifetime).
	/// </summary>
	public double LargestMs { get; set; }

	/// <summary>
	/// Requests measured (lifetime).
	/// </summary>
	public long Measured { get; set; }

	/// <summary>
	/// Starts timing a request that arrived in the step stamped <paramref name="step"/>. A new
	/// stamp opens a new window of <see cref="Requests"/>. Returns the mark for <see cref="Charge"/>.
	/// </summary>
	public double Mark( double step )
	{
		if ( step != window )
		{
			window = step;
			requests.Begin( 0, false );
		}

		return requests.Mark();
	}

	/// <summary>
	/// Charges the request that started at <paramref name="markedAt"/> to this step's window.
	/// Returns its milliseconds.
	/// </summary>
	public double Charge( double markedAt )
	{
		var before = requests.Spent;
		requests.Charge( markedAt );
		var ms = Math.Max( 0.0, requests.Spent - before );
		Measured++;
		if ( ms > LargestMs ) LargestMs = ms;
		return ms;
	}

	/// <summary>
	/// Forgets every measurement. Tests and admin commands only.
	/// </summary>
	public void Clear()
	{
		requests.Clear();
		window = double.NaN;
		LargestPickMs = 0;
		LargestModelPointMs = 0;
		LargestAverageMs = 0;
		LargestActMs = 0;
		LargestMs = 0;
		Measured = 0;
	}
}
