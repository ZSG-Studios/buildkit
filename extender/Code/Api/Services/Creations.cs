using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sandbox;
using Sandbox.Modals;

namespace Buildkit.Extender;

/// <summary>
/// The engine's creation storage (Sandbox.Storage, which scripts cannot reach): what this player has saved, such as
/// duplications, and what creators have put on the Workshop. All of it is on the machine that makes the call.
/// An addon changes and publishes only the creations it made; publishing opens the engine's own dialog, where the
/// player decides. Nothing here deletes.
/// </summary>
public static class Creations
{
	public const int MaxPerAddon = 200;
	public const int MaxFileBytes = 4 * 1024 * 1024;
	internal const string OwnerKey = "extender.addon";

	/// <summary>Every local creation of a type, such as "dupe" or "save", newest first.</summary>
	public static Creation[] GetAll( string addon, string type )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.Creations ) return Array.Empty<Creation>();
		return Storage.GetAll( type ).OrderByDescending( x => x.Created ).Select( x => new Creation( x, addon ) ).ToArray();
	}

	/// <summary>A new creation that is this addon's. Null when refused. The type is up to 16 letters.</summary>
	public static Creation CreateEntry( string addon, string type )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.Creations || !ServiceGuard.Limits.Take( "creation", addon, 10, 20 ) ) return null;
		if ( Storage.GetAll( type ).Count( x => new Creation( x, addon ).IsMine ) >= MaxPerAddon ) return null;

		var entry = Storage.CreateEntry( type );
		entry.SetMeta( OwnerKey, addon );
		return new Creation( entry, addon );
	}

	/// <summary>Creations of a type on the Workshop. Empty when refused or the search fails.</summary>
	public static async Task<WorkshopCreation[]> Query( string addon, string type, string search = null )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.Creations || !ServiceGuard.Limits.Take( "workshop-query", addon, 10, 20 ) ) return Array.Empty<WorkshopCreation>();

		var query = new Storage.Query { SearchText = search };
		query.KeyValues["type"] = type;
		query.KeyValues["source"] = "storage";

		var result = await query.Run();
		return result?.Items.Select( x => new WorkshopCreation( x, addon ) ).ToArray() ?? Array.Empty<WorkshopCreation>();
	}
}

/// <summary>One creation on this machine: the engine's Storage.Entry. Files are read and written by plain name.</summary>
public sealed class Creation
{
	private readonly Storage.Entry _entry;
	private readonly string _addon;

	internal Creation( Storage.Entry entry, string addon )
	{
		_entry = entry;
		_addon = addon;
	}

	public string Id => _entry.Id;
	public string Type => _entry.Type;
	public DateTimeOffset Created => _entry.Created;
	public Texture Thumbnail => _entry.Thumbnail;

	/// <summary>Made by this addon, and not a Workshop download. Only these can be changed or published.</summary>
	public bool IsMine => !_entry.Files.IsReadOnly && GetMeta( Creations.OwnerKey ) == _addon;

	/// <summary>A text value saved with the creation, or null.</summary>
	public string GetMeta( string key )
	{
		try { return _entry.GetMeta<string>( key ); }
		catch ( Exception ) { return null; }
	}

	/// <summary>Keys starting "_" or "extender." are the engine's and the Extender's.</summary>
	public bool SetMeta( string key, string value )
	{
		if ( string.IsNullOrEmpty( key ) || key.StartsWith( '_' ) || key.StartsWith( "extender.", StringComparison.OrdinalIgnoreCase ) ) return false;
		if ( value?.Length > 4096 || !CanChange() ) return false;

		_entry.SetMeta( key, value );
		return true;
	}

	public IReadOnlyList<string> Files => _entry.Files.FindFile( "/", "*" ).ToArray();
	public bool FileExists( string name ) => IsPlainName( name ) && _entry.Files.FileExists( name );

	public string ReadAllText( string name ) => CanRead( name ) ? _entry.Files.ReadAllText( name ) : null;
	public byte[] ReadAllBytes( string name ) => CanRead( name ) ? _entry.Files.ReadAllBytes( name ).ToArray() : null;

	public bool WriteAllText( string name, string text ) =>
		text is not null && WriteAllBytes( name, System.Text.Encoding.UTF8.GetBytes( text ) );

	/// <summary>Names starting "_" are the engine's own and cannot be written.</summary>
	public bool WriteAllBytes( string name, byte[] bytes )
	{
		if ( !IsPlainName( name ) || name.StartsWith( '_' ) || bytes is null || bytes.Length > Creations.MaxFileBytes || !CanChange() ) return false;

		_entry.Files.WriteAllBytes( name, bytes );
		return true;
	}

	public bool SetThumbnail( Bitmap bitmap )
	{
		if ( bitmap is null || !CanChange() ) return false;

		_entry.SetThumbnail( bitmap );
		return true;
	}

	/// <summary>Open the engine's publish dialog for this creation. Nothing is uploaded unless the player says so there.</summary>
	public bool Publish( string title )
	{
		if ( !HostOptions.Creations || Application.IsDedicatedServer || !IsMine || !ServiceGuard.Limits.Take( "publish", _addon, 2, 4 ) ) return false;

		_entry.Publish( new WorkshopPublishOptions { Title = title } );
		return true;
	}

	private bool CanChange() => IsMine && ServiceGuard.Limits.Take( "creation-write", _addon, 120, 240 );

	private bool CanRead( string name ) =>
		FileExists( name ) && _entry.Files.FileSize( name ) <= Creations.MaxFileBytes;

	// One file in the creation's own folder: no folders, no way out of it.
	private static bool IsPlainName( string name ) =>
		!string.IsNullOrEmpty( name ) && name.Length <= 64 && name[0] != '.'
		&& name.All( x => char.IsAsciiLetterOrDigit( x ) || x is '.' or '_' or '-' );
}

/// <summary>A creation on the Workshop, from <see cref="Creations.Query"/>.</summary>
public sealed class WorkshopCreation
{
	private readonly Storage.QueryItem _item;
	private readonly string _addon;

	internal WorkshopCreation( Storage.QueryItem item, string addon )
	{
		_item = item;
		_addon = addon;
	}

	public ulong Id => _item.Id;
	public string Title => _item.Title;
	public string Description => _item.Description;
	public string OwnerName => _item.OwnerName;

	/// <summary>Address of the preview picture.</summary>
	public string Preview => _item.Preview;

	public IReadOnlyList<string> Tags => _item.Tags.ToArray();
	public int VotesUp => _item.VotesUp;

	/// <summary>Download it. The result can only be read. Null when refused or it cannot be opened.</summary>
	public async Task<Creation> Install()
	{
		if ( !ServiceGuard.Limits.Take( "workshop-install", _addon, 5, 10 ) ) return null;

		var entry = await _item.Install();
		return entry is null ? null : new Creation( entry, _addon );
	}
}
