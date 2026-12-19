/// <summary>
/// The caps on what Circuit components may do to the world: how hard they push, how far they
/// see, how heavy they make things and how loud they are. The host's CircuitPolicy holds the
/// values in force (<c>CircuitPolicy.Current().Components</c>); components read them through
/// <see cref="CircuitHost.Limits"/>, and every client value is clamped to them before use.
/// </summary>
public sealed class CircuitComponentLimits
{
	/// <summary>
	/// The strongest push a forcer, thruster or hoverball may give, as an acceleration in units
	/// per second squared (the force is this times the pushed body's mass). Gravity is about 800.
	/// </summary>
	public float MaxAcceleration { get; set; } = 10000;

	/// <summary>
	/// The farthest a ranger, forcer, target finder or socket may reach, in units.
	/// </summary>
	public float MaxRange { get; set; } = 4096;

	/// <summary>
	/// The lightest mass a weight may set, in kilograms.
	/// </summary>
	public float MinMass { get; set; } = 0.1f;

	/// <summary>
	/// The heaviest mass a weight may set, in kilograms.
	/// </summary>
	public float MaxMass { get; set; } = 50000;

	/// <summary>
	/// The fastest a hoverball's target height may climb or sink, in units per second.
	/// </summary>
	public float MaxHoverSpeed { get; set; } = 1000;

	/// <summary>
	/// How far from its camera controller a view may be put, in units.
	/// </summary>
	public float MaxCameraDistance { get; set; } = 4096;

	/// <summary>
	/// How many sounds one sound emitter may start per second.
	/// </summary>
	public int SoundsPerSecond { get; set; } = 4;

	/// <summary>
	/// How many sounds all of one player's sound emitters together may start per second.
	/// 0 or less: no limit.
	/// </summary>
	public int SoundsPerPlayerPerSecond { get; set; } = 20;

	/// <summary>
	/// How many times per second a target finder looks for targets (each look is a physics query
	/// over its whole range). 0 or less: every tick.
	/// </summary>
	public int FinderScansPerSecond { get; set; } = 10;

	/// <summary>
	/// Puts every cap back to its default.
	/// </summary>
	public void Reset()
	{
		var fresh = new CircuitComponentLimits();
		MaxAcceleration = fresh.MaxAcceleration;
		MaxRange = fresh.MaxRange;
		MinMass = fresh.MinMass;
		MaxMass = fresh.MaxMass;
		MaxHoverSpeed = fresh.MaxHoverSpeed;
		MaxCameraDistance = fresh.MaxCameraDistance;
		SoundsPerSecond = fresh.SoundsPerSecond;
		SoundsPerPlayerPerSecond = fresh.SoundsPerPlayerPerSecond;
		FinderScansPerSecond = fresh.FinderScansPerSecond;
	}
}
