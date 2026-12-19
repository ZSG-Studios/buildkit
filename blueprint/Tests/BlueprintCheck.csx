//
// Generated from shared/tests/Check.csx.tmpl by tools/Sync-Shared.ps1. Edit the template, not this file.
// Test-only: lives in Blueprint's Tests folder, which is never published.
//

/// <summary>
/// Collects failed checks for one Blueprint test. A test's Run() makes one, checks things, and
/// returns <see cref="Result"/>: empty when everything passed.
/// </summary>
public sealed class BlueprintCheck
{
	readonly List<string> failures = new();

	/// <summary>
	/// Records a failure unless <paramref name="condition"/> holds.
	/// </summary>
	public void True( bool condition, string what )
	{
		if ( !condition ) failures.Add( what );
	}

	/// <summary>
	/// Records a failure unless the two values are equal.
	/// </summary>
	public void Equal( object expected, object actual, string what )
	{
		if ( !Equals( expected, actual ) ) failures.Add( $"{what}: expected {expected ?? "null"}, got {actual ?? "null"}" );
	}

	/// <summary>
	/// Records a failure unless the two numbers are within <paramref name="tolerance"/>.
	/// </summary>
	public void Near( float expected, float actual, float tolerance, string what )
	{
		if ( MathF.Abs( expected - actual ) > tolerance ) failures.Add( $"{what}: expected {expected}, got {actual}" );
	}

	/// <summary>
	/// Records a failure unless the two vectors are within <paramref name="tolerance"/> of each other.
	/// </summary>
	public void Near( Vector3 expected, Vector3 actual, float tolerance, string what )
	{
		if ( expected.Distance( actual ) > tolerance ) failures.Add( $"{what}: expected {expected}, got {actual}" );
	}

	/// <summary>
	/// Every failure so far, or an empty string when there were none.
	/// </summary>
	public string Result() => string.Join( "; ", failures );
}
