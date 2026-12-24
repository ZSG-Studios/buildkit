public class CircuitKeypadHostApi
{
	public virtual void Submit( CircuitKeypadRequest request ) { }
	public virtual void Forget( CircuitKeypad pad ) { }
}

/// <summary>Host-only handlers. A client has neither an access table nor a verification function.</summary>
public sealed class CircuitKeypadHost
{
	static readonly CircuitKeypadHost hooks = new();
	public static CircuitKeypadHost Hooks() => hooks;
	public CircuitKeypadHostApi Host { get; set; }
	public void Submit( CircuitKeypadRequest request ) => Host?.Submit( request );
	public void Forget( CircuitKeypad pad ) => Host?.Forget( pad );
}

public sealed class CircuitKeypadRequest
{
 public CircuitKeypad Pad { get; set; }
 public Connection Caller { get; set; }
 public bool FromWorld { get; set; }
 public int Action { get; set; }
 public int Entry { get; set; }
}
