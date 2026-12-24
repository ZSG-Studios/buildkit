using System.Collections.Generic;

namespace Buildkit.Extender;

/// <summary>
/// Key bindings a game that compiles the Extender's source in gives to addons. Addons only read them.
/// The ids are the addon's own, such as "circuit.key.help".
/// </summary>
public static class GameKeys
{
	/// <summary>
	/// The game's own table, filled in code at startup on every machine: a key's name such as "g", or "" to turn the
	/// binding off. Only compiled game code fills it.
	/// </summary>
	internal static readonly Dictionary<string, string> Keys = new();

	/// <summary>Null when the game says nothing, so use your own default; "" when the game turned it off.</summary>
	public static string Get( string id ) => id is not null && Keys.TryGetValue( id, out var key ) ? key : null;
}