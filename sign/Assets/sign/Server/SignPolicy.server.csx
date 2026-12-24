/// <summary>
/// Sign's limits, decided on the host. Permissive defaults for Sandbox; a host game replaces the
/// values through <see cref="SignServerHost.Policy"/>. A value of 0 or less means no limit.
/// </summary>
public sealed class SignPolicy
{
	/// <summary>Screens one player may have in the world.</summary>
	public int MaxScreensPerPlayer { get; set; } = 40;

	/// <summary>Screens all players together may have (0: no limit).</summary>
	public int MaxScreensServer { get; set; } = 0;

	/// <summary>Characters in one line.</summary>
	public int MaxCharsPerLine { get; set; } = 128;

	/// <summary>Largest text size a line may use.</summary>
	public float MaxFontSize { get; set; } = 64f;

	/// <summary>Largest screen scale.</summary>
	public float MaxScale { get; set; } = 8f;

	/// <summary>Widest finished screen, in world units.</summary>
	public float MaxWidth { get; set; } = 600f;

	/// <summary>Tallest finished screen, in world units.</summary>
	public float MaxHeight { get; set; } = 400f;

	/// <summary>Farthest view distance a screen may ask for.</summary>
	public float MaxViewDistance { get; set; } = 5000f;

	/// <summary>Characters one line may show once its placeholders are filled in.</summary>
	public int MaxShownChars { get; set; } = 192;

	/// <summary>Place and update requests one player may send in any second, refused ones included.</summary>
	public int MaxRequestsPerSecond { get; set; } = 5;

	/// <summary>Puts every limit back to its default.</summary>
	public void Reset()
	{
		MaxScreensPerPlayer = 40;
		MaxScreensServer = 0;
		MaxCharsPerLine = 128;
		MaxRequestsPerSecond = 5;
		MaxFontSize = 64f;
		MaxScale = 8f;
		MaxWidth = 600f;
		MaxHeight = 400f;
		MaxViewDistance = 5000f;
		MaxShownChars = 192;
	}
}
