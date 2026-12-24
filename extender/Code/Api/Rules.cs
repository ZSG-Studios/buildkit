using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>What a rule is asked about.</summary>
public sealed class RuleRequest
{
	public RuleRequest( string action, Connection player, object target )
	{
		Action = action;
		Player = player;
		Target = target;
	}

	public string Action { get; }
	public Connection Player { get; }
	public object Target { get; }
}

/// <summary>
/// Deny rules: any addon can refuse an action and say why. A rule can only take permission away, never
/// grant it, so host checks and prop protection still apply on top.
///
/// A rule may protect a server, and scripts cannot be told apart, so adding never replaces a rule and there is
/// no removal by name. Only whoever holds the returned handle can remove it. Give your component as
/// <c>owner</c> so a rule from before a hotload goes away with the old component.
/// </summary>
public static class Rules
{
	public const string FailedReason = "A rule could not be checked.";
	public const int MaxRules = 1024;

	internal static readonly RuleBook Book = new();

	/// <summary>
	/// Add a rule for an action. <paramref name="rule"/> returns a reason to refuse, or null to allow.
	/// </summary>
	public static IDisposable Deny( string id, string action, Func<RuleRequest, string> rule, int order = 0, IValid owner = null ) =>
		Book.Add( id, action, rule, order, owner );

	/// <summary>
	/// Ask the rules about an action. Returns null when nobody objects, otherwise the first reason.
	/// A rule that throws refuses the action.
	/// </summary>
	public static string Check( string action, Connection player = null, object target = null ) =>
		Book.Ask( action, player, target )?.Reason;

	/// <summary>Like Check, but also says which rule refused.</summary>
	public static RuleDenial Ask( string action, Connection player = null, object target = null ) =>
		Book.Ask( action, player, target );
}

internal sealed class RuleBook
{
	internal RuleBook() { }

	private sealed class Rule : IDisposable
	{
		public List<Rule> List;
		public string Id;
		public string Action;
		public int Order;
		public Func<RuleRequest, string> Check;
		public IValid Owner;
		public bool Failed;

		public void Dispose() => List.Remove( this );
	}

	private readonly List<Rule> _rules = new();
	private readonly List<Rule> _game = new();
	private bool _telling;

	internal IDisposable Add( string id, string action, Func<RuleRequest, string> rule, int order, IValid owner )
	{
		ExtenderIds.RequireId( id );
		ExtenderIds.RequireId( action );
		if ( rule is null ) throw new ArgumentNullException( nameof( rule ) );

		Prune();
		if ( _rules.Count >= Rules.MaxRules ) throw new InvalidOperationException( $"Too many rules ({Rules.MaxRules})." );

		var added = new Rule { List = _rules, Id = id, Action = action, Order = order, Check = rule, Owner = owner };
		var at = _rules.FindIndex( x => x.Order > order );
		if ( at < 0 ) _rules.Add( added );
		else _rules.Insert( at, added );
		return added;
	}

	/// <summary>The host game's own rules, through <see cref="HostGame"/>: asked first and out of addons' limit.</summary>
	internal IDisposable AddGame( string id, string action, Func<RuleRequest, string> rule, int order, IValid owner )
	{
		ExtenderIds.RequireId( id );
		ExtenderIds.RequireId( action );
		if ( rule is null ) throw new ArgumentNullException( nameof( rule ) );

		_game.RemoveAll( x => x.Id == id && x.Action == action );
		var added = new Rule { List = _game, Id = id, Action = action, Order = order, Check = rule, Owner = owner };
		var at = _game.FindIndex( x => x.Order > order );
		if ( at < 0 ) _game.Add( added );
		else _game.Insert( at, added );
		return added;
	}

	internal RuleDenial Ask( string action, Connection player, object target )
	{
		ExtenderIds.RequireId( action );
		var request = new RuleRequest( action, player, target );
		Prune();

		var addons = HostOptions.SandboxRules || !action.StartsWith( "sandbox.", StringComparison.Ordinal );

		foreach ( var rule in addons ? _game.Concat( _rules ).ToArray() : _game.ToArray() )
		{
			if ( rule.Action != action ) continue;

			try
			{
				var reason = rule.Check( request );
				if ( !string.IsNullOrEmpty( reason ) ) return Denied( request, rule.Id, reason );
			}
			catch ( Exception e )
			{
				// Once per rule: the physgun asks every physics step.
				if ( !rule.Failed ) ExtenderLog.Warn( $"Rule '{rule.Id}' failed: {e.Message}" );
				rule.Failed = true;
				return Denied( request, rule.Id, Rules.FailedReason );
			}
		}

		return null;
	}

	internal void Reset()
	{
		_rules.Clear();
		_game.Clear();
	}

	private void Prune()
	{
		_rules.RemoveAll( x => x.Owner is not null && !x.Owner.IsValid );
		_game.RemoveAll( x => x.Owner is not null && !x.Owner.IsValid );
	}

	private RuleDenial Denied( RuleRequest request, string rule, string reason )
	{
		var denial = new RuleDenial( rule, reason );

		// A listener may ask the rules again; that must not raise the event inside itself.
		if ( _telling ) return denial;

		_telling = true;
		try { Events.Hub.Raise( new RuleDeniedEvent( request, denial ) ); }
		finally { _telling = false; }

		return denial;
	}
}
