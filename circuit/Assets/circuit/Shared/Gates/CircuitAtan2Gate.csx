/// <summary>
/// Out = the angle in degrees of the point (x = B, y = A), from -180 to 180.
/// </summary>
[Title( "#circuit.gate.atan2" ), Icon( "explore" )]
public sealed class CircuitAtan2Gate : CircuitBinaryNumberGate
{
	protected override double Compute( double a, double b ) => Math.Atan2( a, b ) * 180 / Math.PI;
}
