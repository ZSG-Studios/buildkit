using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>Raised when the server owner changes an addon setting. Listen with <see cref="Events.On{T}"/>.</summary>
public sealed class SettingChangedEvent : ExtenderEvent
{
	internal SettingChangedEvent( string id, string value )
	{
		Id = id;
		Value = value;
	}

	public string Id { get; }

	/// <summary>The owner's value, or null when the setting went back to its default.</summary>
	public string Value { get; }
}

/// <summary>An addon's own view of one setting: the owner's value, otherwise the default it declared.</summary>
public sealed class Setting
{
	internal Setting( string id, string fallback )
	{
		Id = id;
		Default = fallback;
	}

	public string Id { get; }
	public string Default { get; }
	public string Value => Settings.Get( Id ) ?? Default;

	public float Number( float fallback = 0f ) =>
		float.TryParse( Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value ) && float.IsFinite( value ) ? value : fallback;

	public bool Bool( bool fallback = false ) => Value.ToLowerInvariant() switch
	{
		"1" or "true" or "on" or "yes" => true,
		"0" or "false" or "off" or "no" => false,
		_ => fallback
	};
}

/// <summary>
/// Addon settings the server owner can override. An addon declares a setting with its default and reads it
/// through what it gets back. Only the owner changes it, by typing extender_set "myaddon.name value" in the
/// console; scripts cannot. Values are those of this machine, so read them on the host. Never keep secrets in a
/// setting, and treat every value as untrusted. Call from the main thread.
/// </summary>
public static class Settings
{
	public const int MaxLength = 256;

	[ConVar( "extender_settings_data", ConVarFlags.Protected | ConVarFlags.Saved | ConVarFlags.Hidden )]
	private static string Saved { get; set; } = "";

	// For a game that compiles the Extender in.
	internal static readonly SettingsOwner Owner = new();

	/// <summary>
	/// Every setting addons have declared or read so far, with the declared default: null for one that is only read,
	/// whose default is the addon's own.
	/// </summary>
	internal static IReadOnlyList<(string Id, string Default)> Declared => Owner.Declared;

	[ConVar( "extender_set", ConVarFlags.Protected )]
	private static string SetInput
	{
		get => "";
		set
		{
			if ( !HostOptions.SavedData )
			{
				ServiceGuard.Info( "[Extender] " + ServiceGuard.Off );
				return;
			}

			var split = value?.Trim().IndexOf( ' ' ) ?? -1;
			if ( split <= 0 )
			{
				ServiceGuard.Info( "Type it as: extender_set \"myaddon.name value\"" );
				return;
			}

			var id = value.Trim()[..split];
			ExtenderIds.RequireId( id );
			Owner.Save( id, value.Trim()[(split + 1)..] );
		}
	}

	[ConVar( "extender_unset", ConVarFlags.Protected )]
	private static string UnsetInput
	{
		get => "";
		set
		{
			if ( HostOptions.SavedData ) Owner.Remove( value?.Trim() );
		}
	}

	internal sealed class SettingsOwner
	{
		private const int MaxKnown = 1024;

		private readonly List<(string Id, string Default)> _known = new();

		internal SettingsOwner() { }

		internal IReadOnlyList<(string Id, string Default)> Declared => _known.ToArray();

		/// <summary>
		/// What extender_set does, or extender_unset when <paramref name="value"/> is null. Host only. False
		/// anywhere else, with saved data switched off, for a setting no addon declared or read, or for an empty value.
		/// </summary>
		internal bool Set( string id, string value )
		{
			if ( !HostOptions.SavedData || !ServiceGuard.IsHost() ) return false;
			if ( id is null || (IndexOf( id ) < 0 && !Pairs.Read( Saved ).ContainsKey( id )) ) return false;

			if ( value is null )
			{
				Remove( id );
				return true;
			}

			if ( string.IsNullOrWhiteSpace( value ) ) return false;

			Save( id, value.Trim() );
			return true;
		}

		internal void Save( string id, string text )
		{
			if ( text.Length > MaxLength ) text = text[..MaxLength];

			var all = Pairs.Read( Saved );
			all[id] = text;
			Saved = Pairs.Write( all );

			ServiceGuard.Info( $"[Extender] {id} = {text}" );
			Events.Hub.Raise( new SettingChangedEvent( id, text ) );
		}

		internal void Remove( string id )
		{
			var all = Pairs.Read( Saved );
			if ( id is null || !all.Remove( id ) ) return;

			Saved = Pairs.Write( all );
			ServiceGuard.Info( $"[Extender] {id} uses its default." );
			Events.Hub.Raise( new SettingChangedEvent( id, null ) );
		}

		// A declared default replaces what is listed; reading only adds the name.
		internal void Note( string id, string fallback )
		{
			var at = IndexOf( id );
			if ( at < 0 )
			{
				if ( _known.Count < MaxKnown ) _known.Add( (id, fallback) );
			}
			else if ( fallback is not null ) _known[at] = (id, fallback);
		}

		private int IndexOf( string id ) => _known.FindIndex( x => x.Id == id );
	}

	/// <summary>
	/// Declare the setting "addon.name". Read it through what this returns: it keeps the default.
	/// </summary>
	public static Setting Declare( string id, string defaultValue )
	{
		ExtenderIds.RequireId( id );
		if ( defaultValue is null || defaultValue.Length > MaxLength )
			throw new ArgumentException( $"A default must be text of at most {MaxLength} characters." );

		Owner.Note( id, defaultValue );
		return new Setting( id, defaultValue );
	}

	/// <summary>The owner's value, or null when the owner has set none.</summary>
	public static string Get( string id )
	{
		ExtenderIds.RequireId( id );
		Owner.Note( id, null );
		return HostOptions.SavedData && Pairs.Read( Saved ).TryGetValue( id, out var value ) ? value : null;
	}

	[ConCmd( "extender_settings", ConVarFlags.Protected )]
	private static void ListCommand()
	{
		if ( !HostOptions.SavedData ) return;

		foreach ( var (id, value) in Pairs.Read( Saved ).OrderBy( x => x.Key ) )
			ServiceGuard.Info( $"[Extender] {id} = {value}" );
	}
}

/// <summary>Key and value pairs as one line of text, safe to keep in a saved console variable.</summary>
internal static class Pairs
{
	public static Dictionary<string, string> Read( string text )
	{
		var result = new Dictionary<string, string>();

		foreach ( var part in (text ?? "").Split( '&', StringSplitOptions.RemoveEmptyEntries ) )
		{
			var split = part.IndexOf( '=' );
			if ( split <= 0 ) continue;
			result[Uri.UnescapeDataString( part[..split] )] = Uri.UnescapeDataString( part[(split + 1)..] );
		}

		return result;
	}

	public static string Write( Dictionary<string, string> pairs ) =>
		string.Join( "&", pairs.Select( x => $"{Uri.EscapeDataString( x.Key )}={Uri.EscapeDataString( x.Value )}" ) );
}
