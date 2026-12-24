/// <summary>What the host did: the screen placed or updated, or why it refused.</summary>
public sealed class SignResult
{
	public GameObject Screen { get; private set; }
	public string Reason { get; private set; }
	public Dictionary<string, string> Tokens { get; private set; }

	/// <summary>Whether the action happened.</summary>
	public bool Ok() => Reason is null && Screen is not null;

	public static SignResult Done( GameObject screen ) => new SignResult { Screen = screen };

	public static SignResult Refuse( string reason ) => new SignResult { Reason = reason };

	public static SignResult Limit( string reason, int max )
		=> new SignResult { Reason = reason, Tokens = new Dictionary<string, string> { ["max"] = max.ToString() } };

	/// <summary>Cancelled by a listener, which says its own line.</summary>
	public static SignResult Quiet() => new SignResult { Reason = "" };
}
