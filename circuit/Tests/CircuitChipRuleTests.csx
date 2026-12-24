/// <summary>An installed Chip rule that is lost refuses instead of letting everyone in.</summary>
public static class CircuitChipRuleTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var caller = Connection.Local;
		var policy = CircuitChipPolicy.Current();
		var saved = policy.Allow;
		var rule = policy.Rule;
		const string lost = "circuit.refuse.chip_rule_lost";
		try
		{
			policy.Allow = null;
			policy.Rule = null;
			check.True( policy.Refusal( caller ) is null, "no rule allows" );
			policy.Allow = who => null;
			check.True( policy.Refusal( caller ) is null, "installed rule allows" );
			policy.Allow = who => "test.no";
			check.Equal( "test.no", policy.Refusal( caller ), "installed rule refuses" );
			policy.Held = null;
			check.Equal( lost, policy.Refusal( caller ), "a dropped callback refuses" );
			policy.Allow = null;
			policy.Rule = new CircuitChipRule();
			check.Equal( "circuit.refuse.unavailable", policy.Refusal( caller ), "object rule answers" );
			policy.HeldRule = null;
			check.Equal( lost, policy.Refusal( caller ), "a lost object refuses" );
		}
		finally
		{
			policy.Allow = saved;
			policy.Rule = rule;
		}
		return check.Result();
	}
}
