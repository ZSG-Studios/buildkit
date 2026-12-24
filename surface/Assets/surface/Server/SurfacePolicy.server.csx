/// <summary>
/// Surface's limits, decided on the host. Permissive defaults for Sandbox; a host game replaces the
/// values through <see cref="SurfaceServerHost.Policy"/>. For the counts, 0 or less means no limit.
/// </summary>
public sealed class SurfacePolicy
{
	/// <summary>The most props one player may have changed at once.</summary>
	public int MaxEditedPerPlayer { get; set; } = 200;

	/// <summary>How many requests one player may send in any second.</summary>
	public int MaxRequestsPerSecond { get; set; } = 10;

	/// <summary>Whether a prop's material may be swapped.</summary>
	public bool AllowMaterial { get; set; } = true;

	/// <summary>Whether the footstep and impact surface may be set.</summary>
	public bool AllowSurface { get; set; } = true;

	/// <summary>The widest values accepted; wider ones are clamped.</summary>
	public SurfaceRanges Ranges { get; set; } = new();

	public void Reset()
	{
		MaxEditedPerPlayer = 200;
		MaxRequestsPerSecond = 10;
		AllowMaterial = true;
		AllowSurface = true;
		Ranges = new SurfaceRanges();
	}
}
