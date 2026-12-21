/// <summary>Host-only handlers. A client has neither an access table nor a verification function.</summary>
public sealed class CircuitKeypadHost
{
	static readonly CircuitKeypadHost hooks = new();
	public static CircuitKeypadHost Hooks() => hooks;
	public System.Action<CircuitKeypadRequest> Submit { get; set; }
	public System.Action<CircuitKeypad> Forget { get; set; }
}

public sealed class CircuitKeypadRequest
{
 public CircuitKeypad Pad { get; set; }
 public Connection Caller { get; set; }
 public bool FromWorld { get; set; }
 public int Action { get; set; }
 public int Entry { get; set; }
}
