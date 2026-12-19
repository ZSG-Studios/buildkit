//
// Host only: this file runs on the host and is never sent to clients.
// Every Blueprint rule and action is decided here. Startup code below plugs it into BlueprintHost.
//

BlueprintHost.Hooks().Probe = ( Connection caller, GameObject target ) => BlueprintServerHost.Probe( caller, target );

/// <summary>
/// The host side of Blueprint.
/// </summary>
public static class BlueprintServerHost
{
	/// <summary>
	/// Whether <paramref name="caller"/> may use Blueprint on <paramref name="target"/>: null, or a refusal reason code.
	/// </summary>
	public static string Probe( Connection caller, GameObject target )
	{
		if ( caller is null ) return "blueprint.refuse.unavailable";
		if ( !target.IsValid() ) return "blueprint.refuse.no_target";

		return null;
	}
}
