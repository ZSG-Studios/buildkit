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

public sealed class CircuitDoorInstall
{
	static readonly CircuitDoorInstall hooks = new();
	public static CircuitDoorInstall Hooks() => hooks;
	internal double LastRemove { get; set; } = -1;
	public System.Func<CircuitDoorRequest, CircuitHostResult> Apply { get; set; }

	public System.Func<CircuitFadeEdit, string> EditFade { get; set; }

	public static bool ValidSeconds( int seconds ) => seconds >= 1 && seconds <= 60;
	public static bool Valid( string id ) => id == "key" || id == "keypad" || id == "smart";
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
