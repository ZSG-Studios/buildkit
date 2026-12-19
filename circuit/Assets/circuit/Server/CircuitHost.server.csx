//
// Host only: this file runs on the host and is never sent to clients.
// Every Circuit rule and action is decided here.
//

CircuitHost.Current = new CircuitServerHost();

/// <summary>
/// The host side of Circuit.
/// </summary>
public sealed class CircuitServerHost : ICircuitHost
{
	/// <inheritdoc />
	public string Probe( Connection caller, GameObject target )
	{
		if ( caller is null ) return "circuit.refuse.unavailable";
		if ( !target.IsValid() ) return "circuit.refuse.no_target";

		return null;
	}
}
