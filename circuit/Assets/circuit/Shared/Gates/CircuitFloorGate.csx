/// <summary>
/// Out = A rounded down.
/// </summary>
[Title( "#circuit.gate.floor" ), Icon( "vertical_align_bottom" )]
public sealed class CircuitFloorGate : CircuitUnaryNumberGate
{
	protected override double Compute( double a ) => Math.Floor( a );
}
