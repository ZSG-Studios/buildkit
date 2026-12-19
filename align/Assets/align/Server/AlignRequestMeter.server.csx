/// <summary>
/// Host only. Measures what Align's requests cost the host and, with the time cap on, bounds it.
/// Align has no per-tick work: each request is one pick, one average or one single-object move, run
/// in the RPC that asked for it. Every admitted request is timed into <see cref="Requests"/>, whose
/// window is the step the request arrived in (the host time stamp, <c>Time.NowDouble</c>). The
/// window opens with <see cref="AlignPolicy.RequestsMsPerTick"/> as its limit, so once a step has
/// spent the cap, <see cref="HasTime"/> says it is full and its next requests are refused
/// ("server_busy"); at 0 the lane only measures. The slowest request of each kind is kept. With the
/// time cap on, Align's worst step is the cap plus one request; with it off,
/// <see cref="AlignPolicy.MaxRequestsPerTickTotal"/> times the slowest request.
/// </summary>
public sealed class AlignRequestMeter
{
	readonly AlignTickBudget requests = new AlignTickBudget { Name = "Requests" };
	double window = double.NaN;

	/// <summary>
	/// The request lane: this step's request time (<see cref="AlignTickBudget.Spent"/>), count and
	/// slowest request (<see cref="AlignTickBudget.LargestItemMs"/>). Limited by
	/// <see cref="AlignPolicy.RequestsMsPerTick"/>; 0 measures only.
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
	/// Whether another request arriving in the step stamped <paramref name="step"/> may run when the
	/// lane is limited to <paramref name="limitMs"/> milliseconds: always without a limit, otherwise
	/// while this step's window has time left — the window's first request always runs, and a step
	/// whose window hasn't opened yet has all of its time. A window answers for the limit it was
	/// opened with (<see cref="Mark"/>), not for the one passed here.
	/// </summary>
	public bool HasTime( double step, double limitMs )
	{
		if ( limitMs <= 0 ) return true;
		if ( step != window ) return true;

		return requests.Has();
	}

	/// <summary>
	/// Starts timing a request that arrived in the step stamped <paramref name="step"/>. A new
	/// stamp opens a new window of <see cref="Requests"/>, limited to <paramref name="limitMs"/>
	/// (0 or less: measure only); a stamp whose window is already open keeps the limit it was opened
	/// with. Returns the mark for <see cref="Charge"/>.
	/// </summary>
	public double Mark( double step, double limitMs )
	{
		if ( step != window )
		{
			window = step;
			requests.Begin( limitMs, false );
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
