//
// Host only: this file runs on the host and is never sent to clients.
// Every Blueprint rule and action is decided here.
//

BlueprintHost.Current = new BlueprintServerHost();

/// <summary>
/// The host side of Blueprint.
/// </summary>
public sealed class BlueprintServerHost : IBlueprintHost
{
	/// <inheritdoc />
	public string Probe( Connection caller, GameObject target )
	{
		if ( caller is null ) return "blueprint.refuse.unavailable";
		if ( !target.IsValid() ) return "blueprint.refuse.no_target";

		return null;
	}
}
