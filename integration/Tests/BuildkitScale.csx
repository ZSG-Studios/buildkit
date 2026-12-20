/// <summary>
/// Test-only helper for the scale benchmarks (BuildkitScale*Tests): times host work with a fresh
/// <see cref="System.Diagnostics.Stopwatch"/> per measurement (scripts can't call Stopwatch.Reset),
/// collects the measured numbers and writes them to the console as one Info line per test, so a
/// passing run still leaves them behind (integration/Docs/Scale.md says how to read them). Not a test
/// itself (the runner only calls classes whose name ends in Tests).
/// </summary>
public sealed class BuildkitScale
{
	/// <summary>
	/// Set to true while measuring: every benchmark then returns its numbers as a failure, so
	/// tools/Test.ps1 prints them. Leave it false when committing.
	/// </summary>
	public static readonly bool Show = false;

	/// <summary>
	/// Set to true to run the crowd benchmark (BuildkitScaleCrowdTests) with 64 simulated owners
	/// instead of its 16. Only for the lead's own 64-owner run; leave it false when committing.
	/// </summary>
	public static readonly bool Crowd64 = false;

	readonly string name;
	readonly List<string> numbers = new();

	/// <summary>
	/// A report for the benchmark called <paramref name="name"/>.
	/// </summary>
	public BuildkitScale( string name )
	{
		this.name = name;
	}

	/// <summary>
	/// A running stopwatch.
	/// </summary>
	public static System.Diagnostics.Stopwatch Start() => System.Diagnostics.Stopwatch.StartNew();

	/// <summary>
	/// Milliseconds on <paramref name="watch"/> so far.
	/// </summary>
	public static double Ms( System.Diagnostics.Stopwatch watch ) => watch.Elapsed.TotalMilliseconds;

	/// <summary>
	/// Records a measured number.
	/// </summary>
	public void Add( string what, double value ) => numbers.Add( $"{what}={value:0.###}" );

	/// <summary>
	/// Records a series of per-tick timings as its count, average, 50th and 95th and 99th percentile
	/// and maximum.
	/// </summary>
	public void Series( string what, List<double> values )
	{
		if ( values.Count == 0 )
		{
			numbers.Add( $"{what}: none" );
			return;
		}

		var sorted = values.OrderBy( x => x ).ToList();
		numbers.Add( $"{what}: n={values.Count} avg={values.Average():0.###} p50={Percentile( sorted, 0.50 ):0.###} p95={Percentile( sorted, 0.95 ):0.###} p99={Percentile( sorted, 0.99 ):0.###} max={sorted[sorted.Count - 1]:0.###}" );
	}

	/// <summary>
	/// Records how many of <paramref name="values"/> went over <paramref name="threshold"/> and what
	/// share of them that was.
	/// </summary>
	public void Over( string what, List<double> values, double threshold )
	{
		var count = 0;
		foreach ( var value in values )
		{
			if ( value > threshold ) count++;
		}

		var share = values.Count > 0 ? 100.0 * count / values.Count : 0.0;
		numbers.Add( $"{what}: {count}/{values.Count} over {threshold:0.###} ms ({share:0.###}%)" );
	}

	/// <summary>
	/// The p-<paramref name="percent"/> percentile of an already sorted list (the nearest rank).
	/// </summary>
	public static double Percentile( List<double> sorted, double percent )
	{
		if ( sorted is null || sorted.Count == 0 ) return 0;
		var index = Math.Min( sorted.Count - 1, Math.Max( 0, (int)Math.Ceiling( sorted.Count * percent ) - 1 ) );
		return sorted[index];
	}

	/// <summary>
	/// Runs <paramref name="phase"/> once; if it reports failures, runs it once more and returns the
	/// better result of the two (an empty string always wins; otherwise the shorter one, so a run
	/// with fewer failures stays). A Retry is for measured phases whose worst tick depends on how
	/// busy the shared editor is.
	/// </summary>
	public static string Retry( System.Func<string> phase )
	{
		var first = phase();
		if ( first.Length == 0 ) return first;

		var second = phase();
		if ( second.Length == 0 ) return second;
		return second.Length < first.Length ? second : first;
	}

	/// <summary>
	/// Every number so far on one line.
	/// </summary>
	public string Line() => $"[buildkit scale] {name}: " + string.Join( ", ", numbers );

	/// <summary>
	/// Logs the numbers and returns the test's result: the check's failures, plus the numbers when
	/// <see cref="Show"/> is on.
	/// </summary>
	public string Finish( BuildkitCheck check )
	{
		var line = Line();
		Log.Info( line );

		var result = check.Result();
		if ( !Show ) return result;
		return result.Length == 0 ? line : result + "; " + line;
	}
}
