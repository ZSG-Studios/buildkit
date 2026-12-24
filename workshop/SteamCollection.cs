// Steam Workshop collections through ISteamUGC. Used after SteamPage.Open() has started Steam in this process.
using System;
using System.Runtime.InteropServices;
using System.Threading;

public static class SteamCollection
{
	const string Dll = "steam_api64";
	const CallingConvention Cdecl = CallingConvention.Cdecl;
	const uint App = 590830;

	[DllImport( Dll, CallingConvention = Cdecl )] static extern void SteamAPI_RunCallbacks();
	[DllImport( Dll, CallingConvention = Cdecl )] static extern IntPtr SteamAPI_SteamUGC_v021();
	[DllImport( Dll, CallingConvention = Cdecl )] static extern IntPtr SteamAPI_SteamUtils_v010();
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUtils_IsAPICallCompleted( IntPtr self, ulong call, [MarshalAs( UnmanagedType.I1 )] out bool failed );
	[DllImport( Dll, CallingConvention = Cdecl )] [return: MarshalAs( UnmanagedType.I1 )]
	static extern bool SteamAPI_ISteamUtils_GetAPICallResult( IntPtr self, ulong call, byte[] result, int size, int callback, [MarshalAs( UnmanagedType.I1 )] out bool failed );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_CreateItem( IntPtr self, uint app, int fileType );
	[DllImport( Dll, CallingConvention = Cdecl )] static extern ulong SteamAPI_ISteamUGC_RemoveDependency( IntPtr self, ulong item, ulong child );

	static byte[] Wait( ulong call, int size, int callback )
	{
		if ( call == 0 ) throw new InvalidOperationException( "Steam refused the request." );
		var utils = SteamAPI_SteamUtils_v010();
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

	/// <summary>Makes an empty collection. Steam keeps it private until its visibility is set.</summary>
	public static ulong Create()
	{
		// CreateItemResult_t: EResult, item number at 8, agreement flag at 16. 2 is k_EWorkshopFileTypeCollection.
		var result = Wait( SteamAPI_ISteamUGC_CreateItem( SteamAPI_SteamUGC_v021(), App, 2 ), 24, 3403 );
		var code = BitConverter.ToInt32( result, 0 );
		if ( code != 1 ) throw new InvalidOperationException( "Steam did not create the collection (EResult " + code + ")." );
		return BitConverter.ToUInt64( result, 8 );
	}

	public static void Remove( ulong collection, ulong child )
	{
		// RemoveUGCDependencyResult_t
		var code = BitConverter.ToInt32( Wait( SteamAPI_ISteamUGC_RemoveDependency( SteamAPI_SteamUGC_v021(), collection, child ), 24, 3413 ), 0 );
		if ( code != 1 ) throw new InvalidOperationException( "Steam did not take " + child + " out (EResult " + code + ")." );
	}
}
