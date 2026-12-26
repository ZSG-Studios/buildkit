/// <summary>
/// What a Blueprint host hook answers: a refusal reason code, or what it did.
/// </summary>
public sealed class BlueprintResult
{
	/// <summary>
	/// A refusal reason code (phrase key), or null when the action went ahead.
	/// </summary>
	public string Reason { get; set; }

	/// <summary>
	/// How many objects the action is about: copied, held, pasted so far.
	/// </summary>
	public int Count { get; set; }

	/// <summary>
	/// The whole count where the action has one, such as the objects a paste will create.
	/// </summary>
	public int Total { get; set; }

	/// <summary>
	/// Blueprint JSON the action produced, such as a copy to send back to its player.
	/// </summary>
	public string Text { get; set; }

	/// <summary>
	/// True when the action started and carries on over the next steps, such as a copy being serialized
	/// in the Copy lane: <see cref="Count"/> of <see cref="Total"/> so far. The tool shows its progress.
	/// </summary>
	public bool Copying { get; set; }

	/// <summary>
	/// True when the action finished, such as the last chunk of an upload arriving.
	/// </summary>
	public bool Done { get; set; }

	/// <summary>
	/// True when the action was refused.
	/// </summary>
	public bool Refused => Reason is not null;

	/// <summary>
	/// A refusal with <paramref name="reason"/>.
	/// </summary>
	public static BlueprintResult Refuse( string reason ) => new() { Reason = reason };
}

/// <summary>
/// Host only. A refusal a player keeps running into is said once while its line is still on their screen.
/// </summary>
public static class BlueprintOnce
{
	/// <summary>
	/// How long a refusal line stays up, in seconds.
	/// </summary>
	public const float Seconds = 3f;

	static readonly Dictionary<string, double> sent = new();

	/// <summary>
	/// True if <paramref name="line"/> has not been said to <paramref name="player"/> within
	/// <see cref="Seconds"/>, and marks it said.
	/// </summary>
	public static bool Fresh( Connection player, string line )
	{
		if ( player is null ) return false;
		var key = player.Id + " " + line;
		double now = RealTime.Now;
		if ( sent.TryGetValue( key, out var at ) && now >= at && now - at < Seconds ) return false;
		sent[key] = now;
		return true;
	}

	/// <summary>
	/// <see cref="BlueprintRefuse.Send"/>, unless the same line is still up.
	/// </summary>
	public static void Refuse( Connection player, string reason, Dictionary<string, string> tokens = null )
	{
		var line = tokens is null ? reason : reason + " " + string.Join( " ", tokens.Values );
		if ( Fresh( player, line ) ) BlueprintRefuse.Send( player, reason, tokens ?? Numbers() );
	}

	/// <summary>
	/// What the refusal about to be sent counted: how many the build has or needs. Filled by the check
	/// that refused, just before its line goes out.
	/// </summary>
	public static readonly Dictionary<string, string> Counted = new();

	// The numbers the limit lines name.
	static Dictionary<string, string> Numbers()
	{
		var policy = BlueprintPolicy.Current();
		var tokens = new Dictionary<string, string>
		{
			{ "max", policy.MaxObjects.ToString() },
			{ "total", policy.MaxTotalObjects.ToString() },
			{ "packages", policy.MaxPackages.ToString() },
			{ "group", policy.MaxGroupObjects.ToString() },
			{ "megabytes", (policy.MaxChars / 1_000_000).ToString() }
		};
		foreach ( var pair in Counted ) tokens[pair.Key] = pair.Value;
		return tokens;
	}
}
