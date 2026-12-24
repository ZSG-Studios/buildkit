using System;
using System.Collections.Generic;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// What a <see cref="SpawnFilter"/> rule is asked about. Kinds: "prop" (model path or cloud ident), "entity" (.sent or
/// prefab path), "builder" (piece id), "mount", "mountprefab", "dupe" (see below), "tool", "tab" and "utility" (class
/// names of the menu pages; server settings pages are "server-settings:Group"). "shortcut" (tool) only moves a tool
/// from the buttons into the list. "mode" is a spawn menu mode's class name, "spawnlist" a built-in list's resource
/// path, "material" a builder material path, and "section" one of "spawnlists", "workshop", "games" and
/// "cleanup-others".
///
/// The id of a "dupe" says by which route it came, as the host saw it; no player's game is asked. The stored
/// dupe's own id: spawned by identifier (spawn menu or spawner tool), the player's own or from the Workshop.
/// "unknown": pasted by the Duplicator tool, whose text can be any file the player loaded. Null: made by other code on the host, such as
/// Blueprint's paste. The route is not the file's origin, which nobody can prove: Blueprint imports files too.
/// Whether "unknown" is allowed is the rule's choice.
///
/// Paths and piece ids arrive lower-case with "/", so compare them that way; class names arrive as written. A builder
/// piece of a custom size is asked by its shape's name, such as "box".
/// </summary>
public sealed class SpawnRequest
{
	internal SpawnRequest( string kind, string id, Connection player )
	{
		Kind = kind;
		Id = id;
		Player = player;
	}

	public string Kind { get; }
	public string Id { get; }

	/// <summary>
	/// Who it is for: this player in the menus, the one asking on the host. Null when the toolgun asks which tool modes
	/// to make ahead of time: refuse then only what nobody may have.
	/// </summary>
	public Connection Player { get; }
}

/// <summary>
/// Hide and refuse entries of the spawn menu, per player. A rule returns a reason to refuse, or null to allow; it can
/// only take away. The menus on a player's machine hide what is refused, and the host refuses the spawn or the tool,
/// so register the same rule on both. A rule that throws refuses. "tab" and "utility" only hide: they are pages, not
/// actions.
///
/// Spawning, choosing a tool and using one are checked. What a duplication contains is not: refuse "dupe" or use
/// <see cref="Rules"/> on "sandbox.spawn" for that. Cloud and mounted-game lists are not thinned, their spawns are
/// refused.
/// </summary>
public static class SpawnFilter
{
	public const int MaxRules = 256;

	private sealed class Entry : IDisposable
	{
		public string Id;
		public Func<SpawnRequest, string> Rule;
		public IValid Owner;
		public bool Failed;

		public void Dispose()
		{
			if ( _entries.Remove( this ) ) Revision++;
		}
	}

	private static readonly List<Entry> _entries = new();

	/// <summary>Changes when the menus should be made again.</summary>
	internal static int Revision { get; set; }

	/// <summary>
	/// Add a rule. Only the returned handle removes it; give your component as <paramref name="owner"/> so it also goes
	/// when the component does.
	/// </summary>
	public static IDisposable Deny( string id, Func<SpawnRequest, string> rule, IValid owner = null )
	{
		ExtenderIds.RequireId( id );
		if ( rule is null ) throw new ArgumentNullException( nameof( rule ) );

		Prune();
		if ( _entries.Count >= MaxRules ) throw new InvalidOperationException( $"Too many spawn rules ({MaxRules})." );

		var entry = new Entry { Id = id, Rule = rule, Owner = owner };
		_entries.Add( entry );
		Revision++;
		return entry;
	}

	/// <summary>The first reason to refuse, or null. With no player, this machine's.</summary>
	public static string Check( string kind, string id, Connection player = null )
	{
		if ( _entries.Count == 0 || !HostOptions.SpawnFilter ) return null;

		Prune();
		var request = new SpawnRequest( kind, Normal( kind, id ), player ?? Connection.Local );
		foreach ( var entry in _entries.ToArray() )
		{
			try
			{
				var reason = entry.Rule( request );
				if ( !string.IsNullOrEmpty( reason ) ) return reason;
			}
			catch ( Exception e )
			{
				// Once per rule: the menus ask for every entry they list.
				if ( !entry.Failed ) ExtenderLog.Warn( $"Spawn rule '{entry.Id}' failed: {e.Message}" );
				entry.Failed = true;
				return Rules.FailedReason;
			}
		}

		return null;
	}

	// Internal to the Extender, not part of the addon API.
	// One spelling for each thing, so a rule cannot be passed by writing the path or the id another way.
	private static readonly Func<string, string, string> Normal = ( kind, id ) =>
	{
		// A dupe is loaded by its number, which also reads "00123", "+123" and " 123 ".
		if ( kind == "dupe" ) return ulong.TryParse( id, out var file ) ? file.ToString() : id;

		if ( id is null || kind is not ("prop" or "entity" or "builder" or "mount" or "mountprefab" or "material" or "spawnlist") )
			return id;

		// A builder payload carries its material after the piece id.
		if ( kind == "builder" && id.IndexOf( '|' ) is >= 0 and var split ) id = id[..split];
		id = id.Replace( '\\', '/' ).ToLowerInvariant().TrimStart( '/' );

		// The engine loads a compiled file's name too: "x.vmdl_c" is "x.vmdl".
		return id.EndsWith( "_c" ) && id.LastIndexOf( '.' ) > id.LastIndexOf( '/' ) ? id[..^2] : id;
	};

	// Whether a rule names a reason with no player at all. A rule that throws for none has not refused anyone: choosing
	// and using are still asked for the player.
	internal static readonly Func<string, string, bool> RefusesForAll = ( kind, id ) =>
	{
		if ( _entries.Count == 0 || !HostOptions.SpawnFilter ) return false;

		Prune();
		var request = new SpawnRequest( kind, Normal( kind, id ), null );
		foreach ( var entry in _entries.ToArray() )
		{
			try
			{
				if ( !string.IsNullOrEmpty( entry.Rule( request ) ) ) return true;
			}
			catch ( Exception )
			{
			}
		}

		return false;
	};

	/// <summary>
	/// Make the menus again, after something your rule reads has changed (a job, a rank). Call it on the machine whose
	/// menus should change.
	/// </summary>
	public static void Refresh() => Revision++;

	// An ident such as "prop:models/x.vmdl", as rules see it. A null kind for anything else.
	internal static readonly Func<string, (string Kind, string Id)> Split = ident =>
	{
		var split = ident?.IndexOf( ':' ) ?? -1;
		if ( split < 0 ) return default;

		var kind = ident[..split];
		if ( kind.StartsWith( "dupe", StringComparison.Ordinal ) ) return ("dupe", ident[(split + 1)..]);
		if ( kind is "sent" or "prefab" ) kind = "entity";
		return (kind, ident[(split + 1)..]);
	};

	internal static bool Hides( string ident ) =>
		_entries.Count > 0 && Split( ident ) is { Kind: not null } entry && Check( entry.Kind, entry.Id ) is not null;

	internal static bool Hides( string kind, string id ) => Check( kind, id ) is not null;

	private static readonly Action Prune = () =>
	{
		if ( _entries.RemoveAll( x => x.Owner is not null && !x.Owner.IsValid ) > 0 ) Revision++;
	};
}
