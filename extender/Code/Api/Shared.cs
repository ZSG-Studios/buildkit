using System;
using Sandbox.Diagnostics;

namespace Buildkit.Extender;

/// <summary>
/// Addon names are "sign"; ids and actions are "sign.something". Lower case letters, digits, '_' and '-'.
/// The names keep addons apart. They are not proof of who is calling.
/// </summary>
internal static class ExtenderIds
{
	public static void RequireAddon( string addon )
	{
		if ( !Valid( addon, false ) ) throw new ArgumentException( $"'{addon}' is not an addon name like \"myaddon\"." );
	}

	public static void RequireId( string id )
	{
		if ( !Valid( id, true ) ) throw new ArgumentException( $"'{id}' is not an id like \"myaddon.name\"." );
	}

	private static bool Valid( string text, bool dotted )
	{
		if ( string.IsNullOrEmpty( text ) || text.Length > 96 ) return false;
		if ( text[0] == '.' || text[^1] == '.' ) return false;

		var dot = false;
		foreach ( var c in text )
		{
			if ( c == '.' ) dot = true;
			else if ( !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-') ) return false;
		}

		return dot == dotted;
	}
}

internal static class ExtenderLog
{
	// Replaceable so tests can count warnings without an engine.
	internal static Action<string> Warn = message => new Logger( "Extender" ).Warning( message );
}
