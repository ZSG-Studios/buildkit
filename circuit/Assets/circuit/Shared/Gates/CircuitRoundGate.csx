/// <summary>
/// Out = A rounded to the nearest whole number (halves away from zero).
/// </summary>
[Title( "#circuit.gate.round" ), Icon( "vertical_align_center" )]
public sealed class CircuitRoundGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Round( a, MidpointRounding.AwayFromZero );
}
