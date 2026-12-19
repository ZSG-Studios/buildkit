/// <summary>
/// Out is on when A equals B.
/// </summary>
[Title( "#circuit.gate.equal" ), Icon( "drag_handle" )]
public sealed class CircuitEqualGate : CircuitCompareGate
{
	protected override bool Compare( double a, double b ) => a == b;
}
