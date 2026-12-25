// Steam's Workshop interface (ISteamUGC, flat API) for workshop/Workshop.ps1, through the signed-in
// Steam client and the steam_api64.dll that ships with the engine. It reads an item's page and can change
// its title, description, thumbnail, gallery and visibility, and add or remove a required item. Content, tags and key values are never set here:
// content goes up through the editor's own publisher.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

public class SteamPreview
{
	public uint Index;
	public int Type; // 0 is an image
	public string Url;
	public string FileName;
}

public class SteamPageInfo
{
	public int Result;
	public uint ConsumerApp;
	public ulong Owner;
	public int Visibility;
	public uint Updated; // Unix seconds
	public List<string> Tags = new List<string>();
	public string Title;
	public string Description;
	public string PreviewUrl;
	public List<SteamPreview> Previews = new List<SteamPreview>();
	public List<ulong> Required = new List<ulong>(); // Steam's "Required items"
}

public static class SteamPage
{
	const string Dll = "steam_api64";
	const CallingConvention Cdecl = CallingConvention.Cdecl;

	[DllImport( "kernel32", CharSet = CharSet.Unicode )] static extern bool SetDllDirectory( string path );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern int SteamAPI_InitFlat( byte[] error );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern void SteamAPI_Shutdown();
	[DllImport( Dll, CallingConvention = Cdecl )] static extern void SteamAPI_RunCallbacks();
	[DllImport( Dll, CallingConvention = Cdecl )] static extern IntPtr SteamAPI_SteamUGC_v021();
	[DllImport( Dll, CallingConvention = Cdecl )] static extern IntPtr SteamAPI_SteamUser_v023();
	[DllImport( Dll, CallingConvention = Cdecl )] static extern IntPtr SteamAPI_SteamUtils_v010();
	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUser_GetSteamID( IntPtr self );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUtils_IsAPICallCompleted( IntPtr self, ulong call, [MarshalAs( UnmanagedType.I1 )] out bool failed );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUtils_GetAPICallResult( IntPtr self, ulong call, byte[] result, int size, int callback, [MarshalAs( UnmanagedType.I1 )] out bool failed );

	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_CreateQueryUGCDetailsRequest( IntPtr self, ulong[] ids, uint count );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_SetReturnLongDescription( IntPtr self, ulong query, [MarshalAs( UnmanagedType.I1 )] bool on );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_SetReturnAdditionalPreviews( IntPtr self, ulong query, [MarshalAs( UnmanagedType.I1 )] bool on );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_SendQueryUGCRequest( IntPtr self, ulong query );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_SetReturnChildren( IntPtr self, ulong query, [MarshalAs( UnmanagedType.I1 )] bool on );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_GetQueryUGCChildren( IntPtr self, ulong query, uint index, [Out] ulong[] children, uint max );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_AddDependency( IntPtr self, ulong item, ulong required );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_RemoveDependency( IntPtr self, ulong item, ulong required );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_SubscribeItem( IntPtr self, ulong item );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern uint SteamAPI_ISteamUGC_GetItemState( IntPtr self, ulong item );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_DownloadItem( IntPtr self, ulong item, [MarshalAs( UnmanagedType.I1 )] bool highPriority );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_GetQueryUGCResult( IntPtr self, ulong query, uint index, byte[] details );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_GetQueryUGCPreviewURL( IntPtr self, ulong query, uint index, byte[] url, uint size );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern uint SteamAPI_ISteamUGC_GetQueryUGCNumTags( IntPtr self, ulong query, uint index );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_GetQueryUGCTag( IntPtr self, ulong query, uint index, uint tag, byte[] value, uint size );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern uint SteamAPI_ISteamUGC_GetQueryUGCNumAdditionalPreviews( IntPtr self, ulong query, uint index );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_GetQueryUGCAdditionalPreview( IntPtr self, ulong query, uint index, uint preview, byte[] url, uint urlSize, byte[] name, uint nameSize, out int type );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_ReleaseQueryUGCRequest( IntPtr self, ulong query );

	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_StartItemUpdate( IntPtr self, uint app, ulong item );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_SetItemDescription( IntPtr self, ulong update, byte[] text );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_SetItemPreview( IntPtr self, ulong update, byte[] file );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_AddItemPreviewFile( IntPtr self, ulong update, byte[] file, int type );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_UpdateItemPreviewFile( IntPtr self, ulong update, uint index, byte[] file );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_RemoveItemPreview( IntPtr self, ulong update, uint index );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_SetItemTitle( IntPtr self, ulong update, byte[] text );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUGC_SetItemVisibility( IntPtr self, ulong update, int visibility );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_SubmitItemUpdate( IntPtr self, ulong update, byte[] note );

	const uint App = 590830;
	static IntPtr ugc, utils, user;

	static byte[] Utf8( string text ) { return Encoding.UTF8.GetBytes( text + "\0" ); }

	static string Text( byte[] data, int start, int length )
	{
		var end = Array.IndexOf( data, (byte)0, start, length );
		return Encoding.UTF8.GetString( data, start, (end < 0 ? start + length : end) - start );
	}

	public static void Open( string dllFolder )
	{
		SetDllDirectory( dllFolder );
		Environment.SetEnvironmentVariable( "SteamAppId", App.ToString() );
		Environment.SetEnvironmentVariable( "SteamGameId", App.ToString() );
		var error = new byte[1024];
		if ( SteamAPI_InitFlat( error ) != 0 )
			throw new InvalidOperationException( "Steam did not start the Workshop interface (is Steam running and signed in?): " + Text( error, 0, 1024 ) );
		ugc = SteamAPI_SteamUGC_v021();
		utils = SteamAPI_SteamUtils_v010();
		user = SteamAPI_SteamUser_v023();
	}

	public static void Close() { SteamAPI_Shutdown(); }

	public static ulong SignedInUser() { return SteamAPI_ISteamUser_GetSteamID( user ); }

	static byte[] Wait( ulong call, int size, int callback )
	{
		if ( call == 0 ) throw new InvalidOperationException( "Steam refused the request." );
		var started = DateTime.UtcNow;
		bool failed;
		while ( true )
		{
			SteamAPI_RunCallbacks();
			if ( SteamAPI_ISteamUtils_IsAPICallCompleted( utils, call, out failed ) ) break;
			if ( (DateTime.UtcNow - started).TotalSeconds > 120 ) throw new TimeoutException( "Steam did not answer in two minutes." );
			Thread.Sleep( 100 );
		}

		var result = new byte[size];
		if ( !SteamAPI_ISteamUtils_GetAPICallResult( utils, call, result, size, callback, out failed ) || failed )
			throw new InvalidOperationException( "Steam's request failed." );
		return result;
	}

	public static SteamPageInfo Read( ulong item )
	{
		var query = SteamAPI_ISteamUGC_CreateQueryUGCDetailsRequest( ugc, new[] { item }, 1 );
		try
		{
			SteamAPI_ISteamUGC_SetReturnLongDescription( ugc, query, true );
			SteamAPI_ISteamUGC_SetReturnAdditionalPreviews( ugc, query, true );
			Check( SteamAPI_ISteamUGC_SetReturnChildren( ugc, query, true ), "listing the required items" );
			// SteamUGCQueryCompleted_t
			Wait( SteamAPI_ISteamUGC_SendQueryUGCRequest( ugc, query ), 280, 3401 );

			// SteamUGCDetails_t, with room to spare; only the fields named here are read
			var details = new byte[16384];
			if ( !SteamAPI_ISteamUGC_GetQueryUGCResult( ugc, query, 0, details ) ) throw new InvalidOperationException( "Steam returned nothing for item " + item + "." );
			var page = new SteamPageInfo
			{
				Result = BitConverter.ToInt32( details, 8 ),
				ConsumerApp = BitConverter.ToUInt32( details, 20 ),
				Title = Text( details, 24, 129 ),
				Description = Text( details, 153, 8000 ),
				Owner = BitConverter.ToUInt64( details, 8160 ),
				Visibility = BitConverter.ToInt32( details, 8180 ),
				Updated = BitConverter.ToUInt32( details, 8172 )
			};


			var tags = SteamAPI_ISteamUGC_GetQueryUGCNumTags( ugc, query, 0 );
			for ( uint i = 0; i < tags; i++ )
			{
				var tag = new byte[256];
				if ( SteamAPI_ISteamUGC_GetQueryUGCTag( ugc, query, 0, i, tag, (uint)tag.Length ) ) page.Tags.Add( Text( tag, 0, tag.Length ) );
			}

			// The number of required items is in the details, but further on; the zeroed list says it just as well.
			var children = new ulong[100];
			if ( SteamAPI_ISteamUGC_GetQueryUGCChildren( ugc, query, 0, children, (uint)children.Length ) )
				foreach ( var child in children ) if ( child != 0 ) page.Required.Add( child );

			var url = new byte[2048];
			if ( SteamAPI_ISteamUGC_GetQueryUGCPreviewURL( ugc, query, 0, url, (uint)url.Length ) ) page.PreviewUrl = Text( url, 0, url.Length );

			var count = SteamAPI_ISteamUGC_GetQueryUGCNumAdditionalPreviews( ugc, query, 0 );
			for ( uint i = 0; i < count; i++ )
			{
				var address = new byte[2048];
				var name = new byte[1024];
				int type;
				if ( !SteamAPI_ISteamUGC_GetQueryUGCAdditionalPreview( ugc, query, 0, i, address, (uint)address.Length, name, (uint)name.Length, out type ) )
					throw new InvalidOperationException( "Steam did not list gallery picture " + i + "." );
				page.Previews.Add( new SteamPreview { Index = i, Type = type, Url = Text( address, 0, address.Length ), FileName = Text( name, 0, name.Length ) } );
			}

			return page;
		}
		finally { SteamAPI_ISteamUGC_ReleaseQueryUGCRequest( ugc, query ); }
	}

	static void Check( bool accepted, string what )
	{
		if ( !accepted ) throw new InvalidOperationException( "Steam refused " + what + "; nothing was submitted." );
	}

	/// <summary>Steam's ItemState flags for this account and PC.</summary>
	public static uint ItemState( ulong item ) { return SteamAPI_ISteamUGC_GetItemState( ugc, item ); }

	public static void Subscribe( ulong item )
	{
		// RemoteStorageSubscribePublishedFileResult_t
		var result = Wait( SteamAPI_ISteamUGC_SubscribeItem( ugc, item ), 16, 1313 );
		var code = BitConverter.ToInt32( result, 0 );
		if ( code != 1 ) throw new InvalidOperationException( "Steam did not subscribe to " + item + " (EResult " + code + ")." );
	}

	public static bool Download( ulong item ) { return SteamAPI_ISteamUGC_DownloadItem( ugc, item, true ); }

	public static void Pump() { SteamAPI_RunCallbacks(); }

	/// <summary>Takes one of the item's "Required items" off; in a collection, one of its items out.</summary>
	public static void RemoveRequired( ulong item, ulong required )
	{
		// RemoveUGCDependencyResult_t
		var code = BitConverter.ToInt32( Wait( SteamAPI_ISteamUGC_RemoveDependency( ugc, item, required ), 24, 3413 ), 0 );
		if ( code != 1 ) throw new InvalidOperationException( "Steam did not take " + required + " off " + item + " (EResult " + code + ")." );
	}

	/// <summary>Adds one of the item's "Required items". Removes nothing.</summary>
	public static void AddRequired( ulong item, ulong required )
	{
		// AddUGCDependencyResult_t
		var result = Wait( SteamAPI_ISteamUGC_AddDependency( ugc, item, required ), 24, 3412 );
		var code = BitConverter.ToInt32( result, 0 );
		if ( code != 1 ) throw new InvalidOperationException( "Steam did not add the required item " + required + " to " + item + " (EResult " + code + ")." );
	}

	/// <summary>
	/// Writes one item. A null title, description or thumbnail and a visibility of -1 are left as they are. replace holds gallery indices with
	/// their new files, remove gallery indices, add new files. Returns true when Steam asks for its agreement.
	/// </summary>
	public static bool Write( ulong item, string title, string description, int visibility, string thumbnail, uint[] replaceAt, string[] replaceWith, uint[] remove, string[] add, string note )
	{
		var update = SteamAPI_ISteamUGC_StartItemUpdate( ugc, App, item );
		if ( title != null ) Check( SteamAPI_ISteamUGC_SetItemTitle( ugc, update, Utf8( title ) ), "the title" );
		if ( visibility >= 0 ) Check( SteamAPI_ISteamUGC_SetItemVisibility( ugc, update, visibility ), "the visibility" );
		if ( description != null ) Check( SteamAPI_ISteamUGC_SetItemDescription( ugc, update, Utf8( description ) ), "the description" );
		if ( thumbnail != null ) Check( SteamAPI_ISteamUGC_SetItemPreview( ugc, update, Utf8( thumbnail ) ), "the thumbnail" );
		for ( var i = 0; i < replaceAt.Length; i++ ) Check( SteamAPI_ISteamUGC_UpdateItemPreviewFile( ugc, update, replaceAt[i], Utf8( replaceWith[i] ) ), replaceWith[i] );
		var order = (uint[])remove.Clone();
		Array.Sort( order );
		Array.Reverse( order );
		foreach ( var index in order ) Check( SteamAPI_ISteamUGC_RemoveItemPreview( ugc, update, index ), "removing gallery picture " + index );
		foreach ( var file in add ) Check( SteamAPI_ISteamUGC_AddItemPreviewFile( ugc, update, Utf8( file ), 0 ), file );

		// SubmitItemUpdateResult_t
		var result = Wait( SteamAPI_ISteamUGC_SubmitItemUpdate( ugc, update, Utf8( note ) ), 16, 3404 );
		var code = BitConverter.ToInt32( result, 0 );
		if ( code != 1 ) throw new InvalidOperationException( "Steam did not accept the update (EResult " + code + ")." );
		return result[4] != 0;
	}
}
