//
// Host only: this file runs on the host and is never sent to clients.
// Every Stack rule and action is decided here.
//

StackHost.Current = new StackServerHost();

/// <summary>
/// The host side of Stack.
/// </summary>
public sealed class StackServerHost : IStackHost
{
	/// <inheritdoc />
	public string Probe( Connection caller, GameObject target )
	{
		if ( caller is null ) return "stack.refuse.unavailable";
		if ( !target.IsValid() ) return "stack.refuse.no_target";

		return null;
	}
}
