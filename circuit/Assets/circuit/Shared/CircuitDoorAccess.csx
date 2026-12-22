/// <summary>The host derives the verb from the mounted hardware and the caller's actual aim.</summary>
public sealed class CircuitDoorAccess
{
	static readonly CircuitDoorAccess hooks = new();
	public static CircuitDoorAccess Hooks() => hooks;
	public System.Action<CircuitDoorPress> Submit { get; set; }
	public System.Action<CircuitDoorDevice> Tick { get; set; }
	public System.Action<Component> Forget { get; set; }
}

public sealed class CircuitDoorPress
{
	public Component Device { get; set; }
	public Connection Caller { get; set; }
	public int Key { get; set; }
	public int Entry { get; set; }
}
