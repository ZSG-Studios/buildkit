/// <summary>The values placeholders stand for, gathered on each client.</summary>
public sealed class SignContext
{
	public int Players { get; set; }
	public int MaxPlayers { get; set; }
	public int ClockSeconds { get; set; }
	public string Owner { get; set; } = "";
	public string Web { get; set; }
	public string Server { get; set; } = "";
	public string Map { get; set; } = "";
	public float Number { get; set; }
}
