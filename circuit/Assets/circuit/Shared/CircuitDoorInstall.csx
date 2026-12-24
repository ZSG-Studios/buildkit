/// <summary>The tool supplies a target and hardware. The host chooses the actual model.</summary>
public sealed class CircuitDoorRequest
{
	public GameObject Target { get; set; }
	public Connection Caller { get; set; }
	public string Hardware { get; set; }
	public string Label { get; set; }
	public int District { get; set; }
	public int UnlockSeconds { get; set; } = 5;
}

public class CircuitDoorInstallApi
{
	public virtual CircuitHostResult Apply( CircuitDoorRequest request ) => null;
	public virtual string EditFade( CircuitFadeEdit request ) => "circuit.refuse.unavailable";
}

public sealed class CircuitDoorInstall
{
	static readonly CircuitDoorInstall hooks = new();
	public static CircuitDoorInstall Hooks() => hooks;
	internal double LastRemove { get; set; } = -1;
	public CircuitDoorInstallApi Host { get; set; }
	System.Func<CircuitDoorRequest, CircuitHostResult> wrapper;
	bool wrapped;

	/// <summary>
	/// The older delegate form. Read it, then assign a wrapper that calls what you read. A reload can lose
	/// an assigned wrapper, and then every fitting is refused. Assigning null removes it. Null on a client.
	/// </summary>
	public System.Func<CircuitDoorRequest, CircuitHostResult> Apply
	{
		get => wrapped && wrapper is not null ? wrapper : Host is null ? null : Plain();
		set { wrapper = value; wrapped = value is not null; }
	}

	static System.Func<CircuitDoorRequest, CircuitHostResult> Plain() =>
		request => CircuitDoorInstall.Hooks().Host?.Apply( request );

	/// <summary>Fit one door, through the assigned wrapper if there is one. Null means refused.</summary>
	public CircuitHostResult Fit( CircuitDoorRequest request )
	{
		if ( Host is null ) return null;
		if ( !wrapped ) return Host.Apply( request );
		// Never fall back to the unwrapped fitting: the wrapper carries the game's own checks.
		try { return wrapper?.Invoke( request ); }
		catch ( System.Exception e )
		{
			Log.Warning( $"Circuit door wrapper refused a fitting: {e.Message}" );
			return null;
		}
	}
	public string EditFade( CircuitFadeEdit request ) => Host is null ? "circuit.refuse.unavailable" : Host.EditFade( request );

	public static bool ValidSeconds( int seconds ) => seconds >= 1 && seconds <= 60;
	public static bool Valid( string id ) => id == "handle" || id == "key" || id == "keypad" || id == "smart";
}

/// <summary>One existing attachment, with the settings seen at the time of the click.</summary>
public sealed class CircuitFadeEdit
{
	public Connection Caller { get; set; }
	public CircuitFadingDoor Door { get; set; }
	public CircuitDoorActivation Previous { get; set; }
	public float PreviousSeconds { get; set; }
	public string Settings { get; set; }
}
