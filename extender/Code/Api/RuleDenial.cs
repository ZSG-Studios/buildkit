namespace Buildkit.Extender;

/// <summary>A refusal. <see cref="Rule"/> is the id of the rule that refused: compare that, not the text.</summary>
public sealed class RuleDenial
{
	internal RuleDenial( string rule, string reason )
	{
		Rule = rule;
		Reason = reason;
	}

	public string Rule { get; }
	public string Reason { get; }
}

/// <summary>Raised on the machine that asked, each time a rule refuses.</summary>
public sealed class RuleDeniedEvent : ExtenderEvent
{
	internal RuleDeniedEvent( RuleRequest request, RuleDenial denial )
	{
		Request = request;
		Denial = denial;
	}

	public RuleRequest Request { get; }
	public RuleDenial Denial { get; }
}
