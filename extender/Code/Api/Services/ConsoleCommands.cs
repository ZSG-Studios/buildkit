using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// Addon console commands, since scripts cannot declare [ConCmd]. The host types bk "name some words"; a joined
/// player types bk_ask name some words and can only run commands added for players. The handler runs on the
/// host and its answer is printed in that player's console only; "list" shows the commands. Refuse a command for
/// some players with a rule on "console.command"; the target is the command name.
/// </summary>
public static class ConsoleCommands
{
	public const int MaxCommands = 128;
	public const int PerPlayerPerMinute = 30;
	public const int MaxReply = 2000;
	public const int PrintsPerMinute = 60;

	private static readonly Table _table = new();
	private static readonly RateWindow _prints = new( PrintsPerMinute );

	/// <summary>
	/// Add the command <paramref name="name"/>. The handler gets the player and the words after the name, and
	/// returns the answer or null. Only the host may run it unless <paramref name="hostOnly"/> is false. A taken
	/// name is refused until it is freed: by disposing what this returns, losing the <paramref name="owner"/>, or, for a
	/// command with no owner, <see cref="Off"/>. Pass an owner, so the command stays yours.
	/// </summary>
	public static IDisposable Add( string id, string name, Func<Connection, string[], string> run, bool hostOnly = true, IValid owner = null )
	{
		ExtenderIds.RequireId( id );
		ExtenderIds.RequireAddon( name );
		if ( run is null ) throw new ArgumentNullException( nameof( run ) );

		return _table.Add( new Command { Id = id, Name = name, HostOnly = hostOnly, Run = run, Owner = owner } );
	}

	/// <summary>
	/// Remove the commands an addon added without an owner, so it can add them again. <see cref="Addons.Release"/>
	/// calls it. A command with an owner stays.
	/// </summary>
	public static void Off( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		_table.Off( addon );
	}

	private sealed class Command : IDisposable
	{
		public string Id;
		public string Name;
		public bool HostOnly;
		public Func<Connection, string[], string> Run;
		public IValid Owner;

		public bool Gone => Owner is not null && !Owner.IsValid;
		public void Dispose() => _table.Remove( this );
	}

	private sealed class Table
	{
		private readonly Dictionary<string, Command> _commands = new();

		public Command Add( Command command )
		{
			foreach ( var gone in _commands.Values.Where( x => x.Gone ).ToArray() ) _commands.Remove( gone.Name );

			if ( command.Name == "list" || _commands.ContainsKey( command.Name ) )
				throw new InvalidOperationException( $"The command '{command.Name}' is taken." );
			if ( _commands.Count >= MaxCommands )
				throw new InvalidOperationException( $"Too many console commands ({MaxCommands})." );

			_commands[command.Name] = command;
			return command;
		}

		public void Off( string addon )
		{
			foreach ( var command in _commands.Values.Where( x => x.Owner is null && x.Id.StartsWith( addon + ".", StringComparison.Ordinal ) ).ToArray() )
				_commands.Remove( command.Name );
		}

		public void Remove( Command command )
		{
			if ( _commands.TryGetValue( command.Name, out var current ) && current == command ) _commands.Remove( command.Name );
		}

		/// <summary>Run what was typed and return the answer for that player, or null when there is nothing to say.</summary>
		public string Handle( Connection caller, bool asHost, string playerKey, string[] words )
		{
			if ( !asHost && !ServiceGuard.Limits.Take( "console", playerKey, PerPlayerPerMinute, PerPlayerPerMinute * 16 ) )
				return ServiceGuard.TooFast;

			if ( words is null || words.Length == 0 || words[0] == "list" )
			{
				var names = _commands.Values.Where( x => !x.Gone && (asHost || !x.HostOnly) ).Select( x => x.Name ).Order( StringComparer.Ordinal ).ToArray();
				return names.Length == 0 ? "There are no commands." : "Commands: " + string.Join( ", ", names );
			}

			if ( !_commands.TryGetValue( words[0].ToLowerInvariant(), out var command ) || command.Gone ) return $"There is no command '{words[0]}'.";
			if ( command.HostOnly && !asHost ) return "Only the host can run that command, with bk.";

			var refused = Rules.Check( "console.command", caller, command.Name );
			if ( refused is not null ) return refused;

			try
			{
				var reply = command.Run( caller, words[1..] );
				return reply?.Length > MaxReply ? reply[..MaxReply] : reply;
			}
			catch ( Exception e )
			{
				ExtenderLog.Warn( $"Console command '{command.Id}' failed: {e.Message}" );
				return "The command failed.";
			}
		}
	}

	// The host's own console.
	[ConVar( "bk", ConVarFlags.Protected )]
	private static string HostInput
	{
		get => "";
		set
		{
			if ( !HostOptions.ConsoleCommands ) return;

			if ( !Networking.IsHost )
			{
				ServiceGuard.Info( "Only the host has bk. Type bk_ask name." );
				return;
			}

			var words = (value ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries );
			var reply = _table.Handle( Connection.Local, true, "host", words );
			if ( !string.IsNullOrEmpty( reply ) ) ServiceGuard.Info( reply );
		}
	}

	// From a joined player: never with host rights.
	[ConCmd( "bk_ask", ConVarFlags.Server | ConVarFlags.Protected )]
	private static void Asked( Connection caller, params string[] words )
	{
		if ( !HostOptions.ConsoleCommands || !Networking.IsHost || caller is null ) return;

		var reply = _table.Handle( caller, false, caller.Id.ToString( "N" ), words );
		if ( string.IsNullOrEmpty( reply ) ) return;

		using ( Rpc.FilterInclude( caller ) )
		{
			Print( reply );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Reliable )]
	internal static void Print( string text )
	{
		if ( !_prints.Take() ) return;
		ServiceGuard.Info( text?.Length > MaxReply ? text[..MaxReply] : text );
	}
}
