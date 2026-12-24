using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sandbox;
using Sandbox.Modals;
using Sandbox.Network;

namespace Buildkit.Extender;

/// <summary>A lobby, as the engine lists it. It carries no address or id, so nothing can be joined from it.</summary>
public sealed class LobbyInfo
{
	internal LobbyInfo( LobbyInformation lobby )
	{
		Name = lobby.Name;
		Map = lobby.Map;
		Game = lobby.Game;
		Members = lobby.Members;
		MaxMembers = lobby.MaxMembers;
		Ping = lobby.Ping;
		IsPasswordProtected = lobby.Data is not null && lobby.IsPasswordProtected;
	}

	public string Name { get; }
	public string Map { get; }
	public string Game { get; }
	public int Members { get; }
	public int MaxMembers { get; }
	public bool IsFull => Members >= MaxMembers;
	public int Ping { get; }
	public bool IsPasswordProtected { get; }
}

/// <summary>A dedicated server, as the engine's ServerList lists it, without its address.</summary>
public sealed class ServerInfo
{
	internal ServerInfo( Sandbox.Services.ServerList.Entry entry )
	{
		Name = entry.Name;
		Map = entry.Map;
		Game = entry.Game;
		Players = entry.Players;
		MaxPlayers = entry.MaxPlayers;
		Ping = entry.Ping;
		HasPassword = entry.HasPassword;
		Tags = entry.Tags?.ToArray() ?? Array.Empty<string>();
	}

	public string Name { get; }
	public string Map { get; }
	public string Game { get; }
	public int Players { get; }
	public int MaxPlayers { get; }
	public int Ping { get; }
	public bool HasPassword { get; }
	public IReadOnlyList<string> Tags { get; }
}

/// <summary>Read the server browser. To join, a player clicks in the engine's own browser.</summary>
public static class Servers
{
	public const int QueriesPerMinute = 6;
	public const int QuerySeconds = 20;

	/// <summary>Lobbies of a game, this one when none is given. Empty when asked too often.</summary>
	public static async Task<LobbyInfo[]> QueryLobbies( string addon, string gameIdent = null )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.ServerBrowser || !ServiceGuard.Limits.Take( "lobbies", addon, QueriesPerMinute, QueriesPerMinute * 2 ) ) return Array.Empty<LobbyInfo>();

		var found = string.IsNullOrEmpty( gameIdent ) ? await Networking.QueryLobbies() : await Networking.QueryLobbies( gameIdent );
		return found.Where( x => x.Data is null || !x.IsHidden ).Select( x => new LobbyInfo( x ) ).ToArray();
	}

	/// <summary>Dedicated servers. Filters are Steam's server filters, as for the engine's ServerList.AddFilter.</summary>
	public static async Task<ServerInfo[]> QueryServers( string addon, Dictionary<string, string> filters = null )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.ServerBrowser || !ServiceGuard.Limits.Take( "servers", addon, QueriesPerMinute, QueriesPerMinute * 2 ) ) return Array.Empty<ServerInfo>();

		using var list = new Sandbox.Services.ServerList();
		foreach ( var (key, value) in filters?.Take( 16 ) ?? Enumerable.Empty<KeyValuePair<string, string>>() )
			list.AddFilter( key, value );

		list.Query();

		for ( var waited = 0; list.IsQuerying && waited < QuerySeconds * 10; waited++ )
			await GameTask.Delay( 100 );

		return list.ToArray().Select( x => new ServerInfo( x ) ).ToArray();
	}

	/// <summary>Open the engine's server browser for this player.</summary>
	public static void Show( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.ServerBrowser || Application.IsDedicatedServer || !ServiceGuard.Limits.Take( "browser", addon, 3, 6 ) ) return;

		Sandbox.Game.Overlay.ShowServerList( new ServerListConfig() );
	}
}

/// <summary>This player's party, or one from the public list. Read only.</summary>
public sealed class PartyInfo
{
	internal PartyInfo( string name, int members, int maxMembers, bool isPlaying, string gameTitle, string ownerName, string[] memberNames )
	{
		Name = name;
		Members = members;
		MaxMembers = maxMembers;
		IsPlaying = isPlaying;
		GameTitle = gameTitle;
		OwnerName = ownerName;
		MemberNames = memberNames;
	}

	public string Name { get; }
	public int Members { get; }
	public int MaxMembers { get; }
	public bool IsPlaying { get; }
	public string GameTitle { get; }

	/// <summary>Null for a party from the public list.</summary>
	public string OwnerName { get; }

	/// <summary>Empty for a party from the public list.</summary>
	public IReadOnlyList<string> MemberNames { get; }
}

/// <summary>The engine's PartyRoom, read only: nothing here creates, joins or leaves a party.</summary>
public static class Party
{
	/// <summary>This player's party, or null.</summary>
	public static PartyInfo Current => HostOptions.ServerBrowser && PartyRoom.Current is { } party
		? new PartyInfo( party.Name, party.MemberCount, party.MaxMembers, false, party.SelectedGameTitle, party.Owner.Name,
			party.Members.Select( x => x.Name ).ToArray() )
		: null;

	/// <summary>Public parties with room. Empty when asked too often.</summary>
	public static async Task<PartyInfo[]> Find( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		if ( !HostOptions.ServerBrowser || !ServiceGuard.Limits.Take( "parties", addon, Servers.QueriesPerMinute, Servers.QueriesPerMinute * 2 ) ) return Array.Empty<PartyInfo>();

		var found = await PartyRoom.Find();
		return found.Select( x => new PartyInfo( x.Name, x.Members, x.MaxMembers, x.IsPlaying, x.GameTitle, null, Array.Empty<string>() ) ).ToArray();
	}
}
