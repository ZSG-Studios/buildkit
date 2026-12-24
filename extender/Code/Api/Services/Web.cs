using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>The answer to a web request. A refused or failed request has Status 0 and says why in Error.</summary>
public sealed class WebResponse
{
	internal WebResponse( int status, string body, string error )
	{
		Status = status;
		Body = body;
		Error = error;
	}

	public bool Ok => Status is >= 200 and < 300 && Error is null;
	public int Status { get; }
	public string Body { get; }
	public string Error { get; }
}

/// <summary>
/// Web requests and sockets, on the host only; <see cref="Media"/> loads on each player's PC under the same list.
/// Off until the server owner allows a domain for an addon by typing
/// extender_web_allow "myaddon example.com" in the console; scripts cannot. The permission lasts until the game
/// closes; a server can put it on its command line. IP addresses and private networks are refused.
/// Only allow sites you trust fully: the list cannot guarantee where a site sends a request on to, and every addon
/// should be treated as able to use an allowed site. Call from the main thread.
/// </summary>
public static partial class Web
{
	public const int MaxRequestBytes = 64 * 1024;
	public const int MaxResponseBytes = 256 * 1024;
	public const int RequestsPerMinute = 30;
	public const int MaxWaitingPerAddon = 4;
	public const int MaxWaiting = 8;
	public const int MaxHeaders = 16;
	public const int TimeoutSeconds = 15;

	// The owner's list, for this run. Only the setters below change it: game code cannot set a protected convar.
	private static readonly Dictionary<string, List<string>> _allowed = new();

	[ConVar( "extender_web_allow", ConVarFlags.Protected )]
	private static string AllowInput
	{
		get => "";
		set
		{
			var words = (value ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries );
			if ( words.Length != 2 || CleanDomain( words[1] ) is not { } domain )
			{
				ServiceGuard.Info( "Type it as: extender_web_allow \"myaddon example.com\" (or *.example.com)" );
				return;
			}

			ExtenderIds.RequireAddon( words[0] );
			if ( !_allowed.TryGetValue( words[0], out var domains ) ) _allowed[words[0]] = domains = new List<string>();
			if ( !domains.Contains( domain ) ) domains.Add( domain );
			Share();
			ServiceGuard.Info( $"[Extender] '{words[0]}' may reach {domain} until the game closes." );
		}
	}

	/// <summary>"myaddon" takes back everything, "myaddon example.com" one domain. Its sockets close.</summary>
	[ConVar( "extender_web_deny", ConVarFlags.Protected )]
	private static string DenyInput
	{
		get => "";
		set
		{
			var words = (value ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries );
			if ( words.Length is < 1 or > 2 || !_allowed.TryGetValue( words[0], out var domains ) ) return;

			if ( words.Length == 1 ) domains.Clear();
			else domains.Remove( CleanDomain( words[1] ) );
			if ( domains.Count == 0 ) _allowed.Remove( words[0] );

			Share();
			Close( words[0] );
			ServiceGuard.Info( $"[Extender] Web access of '{words[0]}' removed." );
		}
	}

	// The host's list as players' PCs see it, to check what Media loads there. The engine sends a replicated
	// convar to everyone, late joiners too, and only the host's value counts.
	[ConVar( "extender_web_sites", ConVarFlags.Replicated | ConVarFlags.Protected )]
	private static string SharedSites { get; set; } = "";

	// Only the host's list is worth sending.
	private static void Share()
	{
		if ( !ServiceGuard.IsHost() ) return;
		SharedSites = string.Join( ";", _allowed.Select( x => $"{x.Key}={string.Join( ",", x.Value )}" ) );
	}

	/// <summary>Why this machine may not load an address for an addon's screen or stream, or null when it may.</summary>
	internal static string MediaRefusal( string addon, string url )
	{
		if ( !HostOptions.Web ) return ServiceGuard.Off;

		if ( !Uri.TryCreate( url, UriKind.Absolute, out var uri ) || uri.Scheme is not ("http" or "https") )
			return "That is not an http or https address.";

		if ( ServiceGuard.IsHost() ) return Allows( addon, uri, "http", "https" ) ? null : NotAllowed( addon, uri );

		var domains = SharedSites.Split( ';' )
			.Select( x => x.Split( '=' ) )
			.Where( x => x.Length == 2 && x[0] == addon )
			.SelectMany( x => x[1].Split( ',' ) );

		return Matches( domains, uri ) ? null : NotAllowed( addon, uri );
	}

	private static string NotAllowed( string addon, Uri uri ) =>
		$"The server owner has not allowed '{addon}' to reach {uri.Host}. The owner types this in the server console: extender_web_allow \"{addon} {uri.Host}\"";

	private static readonly Dictionary<string, int> _waiting = new();

	// Replaceable so tests run without a network.
	internal static Func<string, string, string, string, Dictionary<string, string>, Task<(int Status, string Body)>> Send = async ( method, url, body, contentType, headers ) =>
	{
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( TimeoutSeconds ) );
		var content = body is null ? null : new StringContent( body, System.Text.Encoding.UTF8, contentType );

		using var response = await Http.RequestAsync( url, method, content, headers, timeout.Token );
		var text = await response.Content.ReadAsStringAsync( timeout.Token );
		return ((int)response.StatusCode, text);
	};

	public static Task<WebResponse> Get( string addon, string url, Dictionary<string, string> headers = null ) =>
		Request( addon, "GET", url, null, null, headers );

	public static Task<WebResponse> Post( string addon, string url, string body, string contentType = "application/json", Dictionary<string, string> headers = null ) =>
		Request( addon, "POST", url, body ?? "", contentType, headers );

	/// <summary>Whether the owner allows this addon to reach this address.</summary>
	public static bool IsAllowed( string addon, string url )
	{
		ExtenderIds.RequireAddon( addon );
		return HostOptions.Web && Uri.TryCreate( url, UriKind.Absolute, out var uri ) && Allows( addon, uri, "http", "https", "ws", "wss" );
	}

	private static async Task<WebResponse> Request( string addon, string method, string url, string body, string contentType, Dictionary<string, string> headers )
	{
		ExtenderIds.RequireAddon( addon );

		if ( !HostOptions.Web ) return Refused( ServiceGuard.Off );
		if ( !ServiceGuard.IsHost() ) return Refused( ServiceGuard.NotHost );
		if ( !Uri.TryCreate( url, UriKind.Absolute, out var uri ) ) return Refused( "That is not a web address." );
		if ( !Allows( addon, uri, "http", "https" ) )
		{
			if ( ServiceGuard.Limits.Take( "refused", addon, 3, 10 ) ) ServiceGuard.Info( "[Extender] " + NotAllowed( addon, uri ) );
			return Refused( NotAllowed( addon, uri ) );
		}

		if ( body is not null && System.Text.Encoding.UTF8.GetByteCount( body ) > MaxRequestBytes ) return Refused( $"A request body is limited to {MaxRequestBytes / 1024} KB." );
		if ( !TryCopy( headers, out var copy ) ) return Refused( "Too many or too long headers." );

		_waiting.TryGetValue( addon, out var own );
		if ( own >= MaxWaitingPerAddon || _waiting.Values.Sum() >= MaxWaiting ) return Refused( "Too many requests are still waiting." );
		if ( !ServiceGuard.Limits.Take( "web", addon, RequestsPerMinute, RequestsPerMinute * 2 ) ) return Refused( ServiceGuard.TooFast );

		_waiting[addon] = own + 1;

		try
		{
			var (status, text) = await Send( method, uri.AbsoluteUri, body, contentType, copy );

			if ( text is not null && System.Text.Encoding.UTF8.GetByteCount( text ) > MaxResponseBytes )
				return Refused( $"The answer is larger than {MaxResponseBytes / 1024} KB." );

			return new WebResponse( status, text, null );
		}
		catch ( Exception e )
		{
			return Refused( e.Message );
		}
		finally
		{
			_waiting[addon]--;
		}
	}

	private static bool TryCopy( Dictionary<string, string> headers, out Dictionary<string, string> copy )
	{
		copy = null;
		if ( headers is null ) return true;
		if ( headers.Count > MaxHeaders ) return false;
		if ( headers.Any( x => x.Value is null || x.Key.Length + x.Value.Length > 4096 ) ) return false;

		copy = new Dictionary<string, string>( headers );
		return true;
	}

	private static bool Allows( string addon, Uri uri, params string[] schemes )
	{
		if ( !schemes.Contains( uri.Scheme ) ) return false;
		return _allowed.TryGetValue( addon, out var domains ) && Matches( domains, uri );
	}

	private static bool Matches( IEnumerable<string> domains, Uri uri )
	{
		var host = uri.Host.TrimEnd( '.' ).ToLowerInvariant();

		return domains.Any( domain => domain.StartsWith( "*.", StringComparison.Ordinal )
			? host.EndsWith( domain[1..], StringComparison.Ordinal )
			: host == domain );
	}

	/// <summary>"example.com", or "*.example.com" for its subdomains. Null when it is neither.</summary>
	internal static string CleanDomain( string domain )
	{
		domain = domain?.Trim().TrimEnd( '.' ).ToLowerInvariant() ?? "";
		var name = domain.StartsWith( "*.", StringComparison.Ordinal ) ? domain[2..] : domain;

		if ( name.Length == 0 || name.Length > 253 ) return null;
		if ( name.Any( c => !(c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '.') ) ) return null;
		if ( name.Split( '.' ).Any( x => x.Length == 0 ) ) return null;

		// "*.com" would allow almost anything.
		if ( name != domain && !name.Contains( '.' ) ) return null;

		return domain;
	}

	[ConCmd( "extender_web_list", ConVarFlags.Protected )]
	private static void ListCommand()
	{
		var all = _allowed;
		if ( all.Count == 0 ) ServiceGuard.Info( "[Extender] No addon may use the web." );
		foreach ( var (addon, domains) in all ) ServiceGuard.Info( $"[Extender] {addon}: {string.Join( ", ", domains )}" );
	}

	private static WebResponse Refused( string reason ) => new( 0, null, reason );
}
