using System;
using System.Linq;
using System.Threading.Tasks;

namespace Buildkit.Extender;

/// <summary>
/// Friends and country leaderboards of the stats recorded with <see cref="Scores"/>. It takes the same
/// "addon.name" ids and shares their limit of reads per minute.
/// </summary>
public static class ScoreBoards
{
	public const int MaxEntries = 100;

	// Replaceable so tests run without Steam.
	internal static Func<string, int, bool, string, bool, Task<ScoreRow[]>> Query = async ( name, count, friends, country, lowestFirst ) =>
	{
		var board = Sandbox.Services.Leaderboards.GetFromStat( name );
		board.MaxEntries = count;
		board.SetFriendsOnly( friends );
		if ( country is not null ) board.SetCountryCode( country );

		if ( lowestFirst )
		{
			board.SetAggregationMin();
			board.SetSortAscending();
		}
		else
		{
			board.SetAggregationSum();
			board.SetSortDescending();
		}

		await board.Refresh();

		var me = (long)Sandbox.Utility.Steam.SteamId;
		return board.Entries.Select( x => new ScoreRow( x.Rank, x.DisplayName, x.SteamId, x.Value, x.SteamId == me ) ).ToArray();
	};

	/// <summary>The board of you and your Steam friends. Null when too many calls were made this minute.</summary>
	public static Task<ScoreRow[]> Friends( string id, int count = 20, bool lowestFirst = false ) =>
		Top( id, count, true, null, lowestFirst );

	/// <summary>
	/// The board of one country, given as two letters such as "GB", or your own country when left out.
	/// Null when too many calls were made this minute.
	/// </summary>
	public static Task<ScoreRow[]> Country( string id, string country = null, int count = 20, bool lowestFirst = false )
	{
		if ( country is not null && !(country.Length == 2 && country.All( char.IsAsciiLetter )) )
			throw new ArgumentException( $"'{country}' is not a two letter country code." );

		return Top( id, count, false, country?.ToUpperInvariant() ?? "auto", lowestFirst );
	}

	private static async Task<ScoreRow[]> Top( string id, int count, bool friends, string country, bool lowestFirst )
	{
		var name = Scores.Name( id, 0 );
		if ( !HostOptions.Stats ) return null;
		if ( !Scores.Gate.Allow( "leaderboard", id, Scores.ReadsPerMinute ) ) return null;

		return await Query( name, Math.Clamp( count, 1, MaxEntries ), friends, country, lowestFirst );
	}
}
