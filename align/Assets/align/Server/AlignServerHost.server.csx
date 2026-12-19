//
// Host only: this file runs on the host and is never sent to clients.
// Every Align rule and action is decided here. Startup code below plugs it into AlignHost.
//

AlignHost.Hooks().Pick = ( Connection caller, AlignPickRequest request ) => AlignServerHost.Pick( caller, request );
AlignHost.Hooks().Average = ( Connection caller, AlignConstructSet set ) => AlignServerHost.Average( caller, set );
AlignHost.Hooks().Act = ( Connection caller, AlignActionRequest request ) => AlignServerHost.Act( caller, request );

/// <summary>
/// The host side of Align: the entry points behind <see cref="AlignHost.Hooks"/>, and the policy.
/// </summary>
public static class AlignServerHost
{
	static readonly AlignPolicy policy = new();

	/// <summary>
	/// Align's limits on this host. Change its properties to tighten them.
	/// </summary>
	public static AlignPolicy Policy() => policy;

	/// <summary>
	/// Turns a click into a construct. Returns null, or a refusal reason code.
	/// </summary>
	public static string Pick( Connection caller, AlignPickRequest request )
	{
		if ( caller is null ) return "align.refuse.unavailable";

		return AlignPicker.Pick( request );
	}

	/// <summary>
	/// Adds a point at the average of the set's points. Returns null, or a refusal reason code.
	/// </summary>
	public static string Average( Connection caller, AlignConstructSet set )
	{
		if ( caller is null ) return "align.refuse.unavailable";

		return AlignPicker.Average( set );
	}

	/// <summary>
	/// Performs an action. Never returns null.
	/// </summary>
	public static AlignActionResult Act( Connection caller, AlignActionRequest request )
	{
		if ( caller is null ) return AlignActionResult.Refuse( "align.refuse.unavailable" );

		return AlignActions.Act( caller, request );
	}
}
