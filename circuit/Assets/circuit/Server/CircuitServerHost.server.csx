//
// Host only: this file runs on the host and is never sent to clients.
// Every Circuit rule and action is decided here. Startup code below plugs it into CircuitHost.
//

CircuitHost.Hooks().Probe = ( Connection caller, GameObject target ) => CircuitServerHost.Probe( caller, target );

/// <summary>
/// The host side of Circuit.
/// </summary>
public static class CircuitServerHost
{
	/// <summary>
	/// Whether <paramref name="caller"/> may use Circuit on <paramref name="target"/>: null, or a refusal reason code.
	/// </summary>
	public static string Probe( Connection caller, GameObject target )
	{
		if ( caller is null ) return "circuit.refuse.unavailable";
		if ( !target.IsValid() ) return "circuit.refuse.no_target";

		return null;
	}
}
