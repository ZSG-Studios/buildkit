using System;
using System.Collections.Generic;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// Chat commands that run on the host: a player types "!name some words". The message is hidden from chat.
/// Refuse a command for some players with a rule on "chat.command"; the target is the command name.
/// </summary>
public static class ChatCommands
{
	public const int MaxCommands = 128;
	public const int PerPlayerPerMinute = 30;

	internal static readonly CommandTable Table = new();

	/// <summary>
	/// Add "!name". The handler gets the player and the words after the name. A name belongs to the id that
	/// added it first: adding it again with that id replaces the handler, another id is refused.
	///
	/// Pass an <paramref name="owner"/>, such as your component: then only that owner can replace the command,
	/// <see cref="Off"/> leaves it alone, and it goes when the owner is destroyed or the handle is disposed. Without
	/// one, any script that names your addon can remove the command and take its name.
	///
	/// <paramref name="hostOnly"/>, rules and limits hold against players, not against other addons: a script on the
	/// host can fake a chat message from anyone. Do not treat a handler running as proof that the host asked.
	/// </summary>
	public static IDisposable Add( string id, string name, Action<Connection, string[]> run, bool hostOnly = false, IValid owner = null ) =>
		Table.Add( id, name, run, hostOnly, owner );

	/// <summary>Remove every command an addon added without an owner.</summary>
	public static void Off( string addon ) => Table.Off( addon );
}

internal sealed class CommandTable
{
	internal CommandTable() { }

	private sealed class Command : IDisposable
	{
		public Dictionary<string, Command> Commands;
		public string Id;
		public string Name;
		public bool HostOnly;
		public Action<Connection, string[]> Run;
		public IValid Owner;

		public bool Gone => Owner is not null && !Owner.IsValid;

		public void Dispose()
		{
			if ( Commands.TryGetValue( Name, out var current ) && current == this ) Commands.Remove( Name );
		}
	}

	private readonly Dictionary<string, Command> _commands = new();

	internal IDisposable Add( string id, string name, Action<Connection, string[]> run, bool hostOnly, IValid owner )
	{
		ExtenderIds.RequireId( id );
		ExtenderIds.RequireAddon( name );
		if ( run is null ) throw new ArgumentNullException( nameof( run ) );

		foreach ( var gone in new List<Command>( _commands.Values ) )
		{
			if ( gone.Gone ) gone.Dispose();
		}

		// An id is only a name anyone can pass, so an owned command also needs its owner to be replaced.
		if ( _commands.TryGetValue( name, out var taken ) && (taken.Id != id || (taken.Owner is not null && !ReferenceEquals( taken.Owner, owner ))) )
			throw new InvalidOperationException( $"!{name} already belongs to '{taken.Id}'." );
		if ( taken is null && _commands.Count >= ChatCommands.MaxCommands )
			throw new InvalidOperationException( $"Too many chat commands ({ChatCommands.MaxCommands})." );

		var command = new Command { Commands = _commands, Id = id, Name = name, HostOnly = hostOnly, Run = run, Owner = owner };
		_commands[name] = command;
		return command;
	}

	internal void Off( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		foreach ( var command in new List<Command>( _commands.Values ) )
		{
			if ( command.Owner is null && command.Id.StartsWith( addon + ".", StringComparison.Ordinal ) ) command.Dispose();
		}
	}

	/// <summary>True when the message was one of our commands, so chat should not show it.</summary>
	internal bool Handle( Connection sender, bool senderIsHost, string playerKey, string message )
	{
		if ( message is null || message.Length < 2 || message[0] != '!' ) return false;

		var words = message.Substring( 1 ).Split( ' ', StringSplitOptions.RemoveEmptyEntries );
		if ( words.Length == 0 || !_commands.TryGetValue( words[0].ToLowerInvariant(), out var command ) || command.Gone ) return false;

		if ( command.HostOnly && !senderIsHost ) return true;
		if ( !ServiceGuard.Limits.Take( "chat", playerKey, ChatCommands.PerPlayerPerMinute, ChatCommands.PerPlayerPerMinute * 16 ) ) return true;
		if ( Rules.Check( "chat.command", sender, command.Name ) is not null ) return true;

		var rest = new string[words.Length - 1];
		for ( var i = 1; i < words.Length; i++ ) rest[i - 1] = words[i];

		try { command.Run( sender, rest ); }
		catch ( Exception e ) { ExtenderLog.Warn( $"Chat command '{command.Id}' failed: {e.Message}" ); }

		return true;
	}

	internal void Reset() => _commands.Clear();
}
