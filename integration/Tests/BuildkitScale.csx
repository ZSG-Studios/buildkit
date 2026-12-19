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
	/// Records a series of per-tick timings as its count, average, 95th percentile and maximum.
	/// </summary>
	public void Series( string what, List<double> values )
	{
		if ( values.Count == 0 )
		{
			numbers.Add( $"{what}: none" );
			return;
		}

		var sorted = values.OrderBy( x => x ).ToList();
		var p95 = sorted[Math.Min( sorted.Count - 1, (int)Math.Ceiling( sorted.Count * 0.95 ) - 1 )];
		numbers.Add( $"{what}: n={values.Count} avg={values.Average():0.###} p95={p95:0.###} max={sorted[sorted.Count - 1]:0.###}" );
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
