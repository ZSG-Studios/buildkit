/// <summary>
/// Out = the angle in degrees whose cosine is A (A clamped to -1…1).
/// </summary>
[Title( "#circuit.gate.acos" ), Icon( "show_chart" )]
public sealed class CircuitAcosGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Acos( Math.Clamp( a, -1, 1 ) ) * 180 / Math.PI;
}
