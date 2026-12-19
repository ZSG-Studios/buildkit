//
// Host only: this file runs on the host and is never sent to clients.
// Every Stack rule and action is decided here. Startup code below plugs it into StackHost.
//

StackHost.Hooks().Probe = ( Connection caller, GameObject target ) => StackServerHost.Probe( caller, target );

/// <summary>
/// The host side of Stack.
/// </summary>
public static class StackServerHost
{
	/// <summary>
	/// Whether <paramref name="caller"/> may use Stack on <paramref name="target"/>: null, or a refusal reason code.
	/// </summary>
	public static string Probe( Connection caller, GameObject target )
	{
		if ( caller is null ) return "stack.refuse.unavailable";
		if ( !target.IsValid() ) return "stack.refuse.no_target";

		return null;
	}
}
