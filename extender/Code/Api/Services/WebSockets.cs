using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>A socket opened by <see cref="Web.Connect"/>. Text messages only.</summary>
public sealed class WebLink
{
	internal WebLink( string addon ) => Addon = addon;

	public string Addon { get; }
	public bool Open => !Closed && (IsOpen?.Invoke() ?? false);

	/// <summary>Why the socket was refused or dropped, otherwise null.</summary>
	public string Error { get; internal set; }

	internal bool Closed;
	internal Func<bool> IsOpen;
	internal Action<string> SendText;
	internal Action Shut;

	/// <summary>Send text. Returns null on success, otherwise the reason it was refused.</summary>
	public string Send( string text )
	{
		if ( !Open ) return "The socket is not open.";
		if ( text is null || System.Text.Encoding.UTF8.GetByteCount( text ) > Web.MaxMessageBytes ) return $"A message is limited to {Web.MaxMessageBytes / 1024} KB.";
		if ( !ServiceGuard.Limits.Take( "web.send", Addon, Web.MessagesPerMinute, Web.MessagesPerMinute * 2 ) ) return ServiceGuard.TooFast;

		SendText( text );
		return null;
	}

	public void Close()
	{
		if ( Closed ) return;
		Closed = true;
		Web.Links.Remove( this );
		Shut?.Invoke();
	}
}

public static partial class Web
{
	public const int MaxSocketsPerAddon = 2;
	public const int MaxSockets = 4;
	public const int MaxMessageBytes = 64 * 1024;
	public const int MessagesPerMinute = 600;

	internal static readonly List<WebLink> Links = new();

	// Replaceable so tests run without a network.
	internal static Func<WebLink, string, Action<string>, Task> Open = async ( link, url, received ) =>
	{
		var socket = new WebSocket( MaxMessageBytes );

		link.IsOpen = () => socket.IsConnected;
		link.SendText = text => _ = socket.Send( text );
		link.Shut = socket.Dispose;

		socket.OnMessageReceived += text => received( text );
		socket.OnDisconnected += ( status, reason ) =>
		{
			link.Error = string.IsNullOrEmpty( reason ) ? $"Disconnected ({status})." : reason;
			link.Close();
		};

		await socket.Connect( url );
	};

	/// <summary>
	/// Open a socket to "wss://..." and hear its text messages. The same owner permission as web requests
	/// applies. Check <see cref="WebLink.Error"/> when the returned socket is not open.
	/// </summary>
	public static async Task<WebLink> Connect( string addon, string url, Action<string> received )
	{
		ExtenderIds.RequireAddon( addon );
		var link = new WebLink( addon );

		if ( !HostOptions.Web ) return Failed( link, ServiceGuard.Off );
		if ( !ServiceGuard.IsHost() ) return Failed( link, ServiceGuard.NotHost );
		if ( !Uri.TryCreate( url, UriKind.Absolute, out var uri ) ) return Failed( link, "That is not a web address." );
		if ( !Allows( addon, uri, "ws", "wss" ) ) return Failed( link, NotAllowed( addon, uri ) );
		if ( Links.Count >= MaxSockets || Links.Count( x => x.Addon == addon ) >= MaxSocketsPerAddon ) return Failed( link, "Too many sockets are open." );
		if ( !ServiceGuard.Limits.Take( "web", addon, RequestsPerMinute, RequestsPerMinute * 2 ) ) return Failed( link, ServiceGuard.TooFast );

		Links.Add( link );

		try
		{
			await Open( link, uri.AbsoluteUri, text =>
			{
				if ( link.Closed ) return;

				try { received?.Invoke( text ); }
				catch ( Exception e ) { ExtenderLog.Warn( $"Socket handler of '{addon}' failed: {e.Message}" ); }
			} );
		}
		catch ( Exception e )
		{
			link.Close();
			return Failed( link, e.Message );
		}

		// Closed while connecting, for example because the owner took the permission back.
		if ( link.Closed ) link.Shut?.Invoke();

		return link;
	}

	/// <summary>Close every socket an addon has. Call it when your addon starts again or shuts down.</summary>
	public static void Close( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		foreach ( var link in Links.ToArray() )
		{
			if ( link.Addon == addon ) link.Close();
		}
	}

	private static WebLink Failed( WebLink link, string reason )
	{
		link.Closed = true;
		link.Error = reason;
		return link;
	}
}

/// <summary>Sockets never outlive the game's scene.</summary>
internal sealed class ServicesSystem : GameObjectSystem<ServicesSystem>
{
	public ServicesSystem( Scene scene ) : base( scene ) { }

	public override void Dispose()
	{
		// Only the game's going away closes the sockets, not any other scene's.
		if ( !Scene.IsEditor && (Game.ActiveScene is null || Game.ActiveScene == Scene) )
		{
			foreach ( var link in Web.Links.ToArray() ) link.Close();
		}

		base.Dispose();
	}
}
