using System;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>What <see cref="Store.Load"/> found.</summary>
public sealed class StoreData
{
	internal StoreData( string text, int version, string error )
	{
		Text = text;
		Version = version;
		Error = error;
	}

	public bool Found => Text is not null;

	/// <summary>The saved text, or null when there is none.</summary>
	public string Text { get; }

	/// <summary>The version the text was saved with, so an addon can upgrade old data.</summary>
	public int Version { get; }

	/// <summary>Why nothing could be read, otherwise null. No save yet is not an error.</summary>
	public string Error { get; }
}

/// <summary>
/// Saved data for one addon, on the host. Turn your data into text with Json.Serialize.
/// A save that is cut off (crash, full disk) leaves the previous save readable.
/// Never keep secrets here, and treat what you load as untrusted.
/// Call from the main thread.
/// </summary>
public static class Store
{
	public const int MaxBytes = 256 * 1024;
	public const int MaxAddons = 64;
	public const int WritesPerMinute = 30;
	public const int ReadsPerMinute = 120;

	private const string Folder = "extender/store";
	private const string Magic = "BKXSTORE";

	// Replaceable so tests run without an engine.
	internal static Func<string, string> ReadFile = path => FileSystem.Data.FileExists( path ) ? FileSystem.Data.ReadAllText( path ) : null;
	internal static Action<string, string> WriteFile = ( path, text ) =>
	{
		FileSystem.Data.CreateDirectory( Folder );
		FileSystem.Data.WriteAllText( path, text );
	};
	internal static Action<string> DeleteFile = path =>
	{
		if ( FileSystem.Data.FileExists( path ) ) FileSystem.Data.DeleteFile( path );
	};
	internal static Func<int> CountAddons = () =>
	{
		if ( !FileSystem.Data.DirectoryExists( Folder ) ) return 0;

		var names = new System.Collections.Generic.HashSet<string>();
		foreach ( var file in FileSystem.Data.FindFile( Folder, "*.dat" ) ) names.Add( file[..file.IndexOf( '.' )] );
		return names.Count;
	};

	/// <summary>Save the addon's data. Returns null on success, otherwise the reason it was refused.</summary>
	public static string Save( string addon, string text, int version = 1 )
	{
		ExtenderIds.RequireAddon( addon );
		if ( text is null ) return "There is nothing to save. Use Delete to remove data.";
		if ( !HostOptions.SavedData ) return ServiceGuard.Off;
		if ( !ServiceGuard.IsHost() ) return ServiceGuard.NotHost;
		if ( System.Text.Encoding.UTF8.GetByteCount( text ) > MaxBytes ) return $"Saved data is limited to {MaxBytes / 1024} KB.";
		if ( !ServiceGuard.Limits.Take( "store.write", addon, WritesPerMinute, WritesPerMinute * 4 ) ) return ServiceGuard.TooFast;

		try
		{
			var a = Read( SlotPath( addon, 'a' ) );
			var b = Read( SlotPath( addon, 'b' ) );

			if ( a is null && b is null && CountAddons() >= MaxAddons ) return "Too many addons have saved data.";

			// Overwrite the older or broken slot, never the newest good one.
			var useA = a is null || (b is not null && a.Sequence < b.Sequence);
			var sequence = Math.Max( a?.Sequence ?? 0, b?.Sequence ?? 0 ) + 1;

			WriteFile( SlotPath( addon, useA ? 'a' : 'b' ), $"{Magic}|{version}|{sequence}|{text.Length}|{Hash( text )}\n{text}" );
			return null;
		}
		catch ( Exception e )
		{
			ExtenderLog.Warn( $"Saving data of '{addon}' failed: {e.Message}" );
			return "The data could not be written.";
		}
	}

	/// <summary>Read the addon's newest complete save.</summary>
	public static StoreData Load( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.SavedData ) return new StoreData( null, 0, ServiceGuard.Off );
		if ( !ServiceGuard.IsHost() ) return new StoreData( null, 0, ServiceGuard.NotHost );
		if ( !ServiceGuard.Limits.Take( "store.read", addon, ReadsPerMinute, ReadsPerMinute * 4 ) ) return new StoreData( null, 0, ServiceGuard.TooFast );

		try
		{
			var a = Read( SlotPath( addon, 'a' ) );
			var b = Read( SlotPath( addon, 'b' ) );
			var newest = a is null || (b is not null && b.Sequence > a.Sequence) ? b : a;
			return new StoreData( newest?.Text, newest?.Version ?? 0, null );
		}
		catch ( Exception e )
		{
			ExtenderLog.Warn( $"Loading data of '{addon}' failed: {e.Message}" );
			return new StoreData( null, 0, "The data could not be read." );
		}
	}

	/// <summary>Remove the addon's data. Returns null on success, otherwise the reason it was refused.</summary>
	public static string Delete( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.SavedData ) return ServiceGuard.Off;
		if ( !ServiceGuard.IsHost() ) return ServiceGuard.NotHost;
		if ( !ServiceGuard.Limits.Take( "store.write", addon, WritesPerMinute, WritesPerMinute * 4 ) ) return ServiceGuard.TooFast;

		try
		{
			DeleteFile( SlotPath( addon, 'a' ) );
			DeleteFile( SlotPath( addon, 'b' ) );
			return null;
		}
		catch ( Exception e )
		{
			ExtenderLog.Warn( $"Deleting data of '{addon}' failed: {e.Message}" );
			return "The data could not be deleted.";
		}
	}

	// The prefix keeps names like "con" usable as file names.
	private static string SlotPath( string addon, char slot ) => $"{Folder}/addon-{addon}.{slot}.dat";

	private sealed record Slot( int Version, long Sequence, string Text );

	private static Slot Read( string path )
	{
		var file = ReadFile( path );
		if ( file is null ) return null;

		var end = file.IndexOf( '\n' );
		if ( end < 0 ) return null;

		var head = file[..end].Split( '|' );
		var text = file[(end + 1)..];

		if ( head.Length != 5 || head[0] != Magic ) return null;
		if ( !int.TryParse( head[1], out var version ) || !long.TryParse( head[2], out var sequence ) ) return null;
		if ( !int.TryParse( head[3], out var length ) || length != text.Length ) return null;
		if ( head[4] != Hash( text ) ) return null;

		return new Slot( version, sequence, text );
	}

	private static string Hash( string text )
	{
		var hash = 14695981039346656037UL;
		foreach ( var c in text ) hash = unchecked((hash ^ c) * 1099511628211UL);
		return hash.ToString( "x16" );
	}
}
