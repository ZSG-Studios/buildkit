/// <summary>Pad-wide cooldown bounds attempts even when different players take turns.</summary>
public sealed class CircuitKeypadSession
{
	readonly int code;
	int failures;
	double next;
	public Guid Owner { get; private set; }
	/// <summary>A wired PIN, which stands in for the saved one. 0 is wired but unusable.</summary>
	public int? Wired { get; set; }
	int Code => Wired ?? code;
	/// <summary>Whether there is a PIN to match.</summary>
	public bool Usable => Valid( Code );

	public CircuitKeypadSession( Guid owner, int entry )
	{
		Owner = owner;
		code = entry;
	}

	// A leading sentinel digit preserves zeros in four to six decimal digits.
	public static bool Valid( int entry ) => (entry >= 10000 && entry <= 19999) ||
		(entry >= 100000 && entry <= 199999) || (entry >= 1000000 && entry <= 1999999);

	public int Attempt( int entry, double now )
	{
		return Valid( entry ) ? Record( entry == Code, now ) : 0;
	}

	// Only after physical verification and host approval. Share the pad-wide lockout.
	public int AttemptAuthorized( double now ) => Usable ? Record( true, now ) : 0;

	// A wired PIN that is empty or wrong still leaves the owner their own way in.
	public int AttemptOwner( double now ) => Record( true, now );

	int Record( bool accepted, double now )
	{
		if ( !double.IsFinite( now ) || now < next ) return 0;
		next = now + 1.0;
		if ( accepted )
		{
			failures = 0;
			return 1;
		}
		if ( ++failures >= 3 )
		{
			failures = 0;
			next = now + 15.0;
		}
		return -1;
	}
}
