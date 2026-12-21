/// <summary>The tool supplies a target and a mount recipe. The host chooses the actual model.</summary>
public sealed class CircuitDoorRequest
{
	public GameObject Target { get; set; }
	public Connection Caller { get; set; }
	public string Hardware { get; set; }
	public int District { get; set; }
	public float Height { get; set; }
	public float Offset { get; set; }
	public int Side { get; set; } = 1;
}

public sealed class CircuitDoorInstall
{
	static readonly CircuitDoorInstall hooks = new();
	public static CircuitDoorInstall Hooks() => hooks;
	public System.Func<CircuitDoorRequest, CircuitHostResult> Apply { get; set; }

	public System.Func<CircuitFadeEdit, string> EditFade { get; set; }

	public static bool Valid( string hardware, float height, float offset, int side )
	{
		if ( side != 1 && side != -1 ) return false;
		if ( !float.IsFinite( height ) || !float.IsFinite( offset ) || MathF.Abs( height ) > 512f || MathF.Abs( offset ) > 512f ) return false;
		return hardware == "bare" || hardware == "handle" || hardware == "key" || hardware == "keypad" || hardware == "smart";
	}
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
