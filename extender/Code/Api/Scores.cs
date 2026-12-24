using System;
using System.Linq;
using System.Threading.Tasks;
using Sandbox.Services;

namespace Buildkit.Extender;

/// <summary>One line of a leaderboard.</summary>
public sealed class ScoreRow
{
	internal ScoreRow( long rank, string name, long steamId, double value, bool me )
	{
		Rank = rank;
		Name = name;
		SteamId = steamId;
		Value = value;
		Me = me;
	}

	public long Rank { get; }
	public string Name { get; }
	public long SteamId { get; }
	public double Value { get; }
	public bool Me { get; }
}

/// <summary>
/// Stats, leaderboards and achievements of the local player. They are stored under the Extender's package, so
/// every name is an "addon.name" id, without '-', to keep addons apart. The player's own machine sends them: do
/// not treat a value as proof of anything. Calls are limited per minute; a refused call does nothing.
/// </summary>
public static class Scores
{
	public const int WritesPerMinute = 120;
	public const int ReadsPerMinute = 20;

	internal static readonly ScoreGate Gate = new();

	/// <summary>False when too many calls were made this minute.</summary>
	public static bool Increment( string id, double amount = 1 )
	{
		var name = Name( id, amount );
		if ( !Gate.Allow( "stat", id, WritesPerMinute ) ) return false;
		Stats.Increment( name, amount );
		return true;
	}

	public static bool Set( string id, double value )
	{
		var name = Name( id, value );
		if ( !Gate.Allow( "stat", id, WritesPerMinute ) ) return false;
		Stats.SetValue( name, value );
		return true;
	}

	public static bool Unlock( string id )
	{
		var name = Name( id, 0 );
		if ( !Gate.Allow( "stat", id, WritesPerMinute ) ) return false;
		Achievements.Unlock( name );
		return true;
	}

	/// <summary>The top of the leaderboard made from a stat. Null when too many calls were made this minute.</summary>
	public static async Task<ScoreRow[]> Top( string id, int count = 20 )
	{
		var name = Name( id, 0 );
		if ( !Gate.Allow( "leaderboard", id, ReadsPerMinute ) ) return null;

		var board = Leaderboards.Get( name );
		board.MaxEntries = Math.Clamp( count, 1, 100 );
		await board.Refresh();

		return board.Entries?.Select( x => new ScoreRow( x.Rank, x.DisplayName, x.SteamId, x.Value, x.Me ) ).ToArray()
			?? Array.Empty<ScoreRow>();
	}

	internal static string Name( string id, double value )
	{
		ExtenderIds.RequireId( id );

		// '.' becomes '-', so refusing '-' keeps two ids from ever sharing a stat.
		if ( id.Contains( '-' ) ) throw new ArgumentException( $"A score id cannot contain '-': '{id}'." );
		if ( !double.IsFinite( value ) ) throw new ArgumentException( "The value must be a number." );
		return id.Replace( '.', '-' );
	}
}

internal sealed class ScoreGate
{
	internal ScoreGate() { }

	// All addons together get five times one addon's share, because an addon name is not proof of who calls.
	internal bool Allow( string operation, string id, int perAddon ) =>
		HostOptions.Stats && ServiceGuard.Limits.Take( operation, id[..id.IndexOf( '.' )], perAddon, perAddon * 5 );
}
