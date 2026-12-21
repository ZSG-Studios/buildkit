using Sandbox.UI;

/// <summary>Only a fresh upload answer with a usable owner warning can start a layout review.</summary>
public static class CircuitChipWarningTests
{
	const string Reason = "circuit.refuse.chip_layout";
	const string Alternate = "Fixture warning 10";
	const string Local = "Recipient wording 10";

	static int Count() => Notices.Current.Panel.Descendants.OfType<Label>().Count( x => x.HasClass( "text" ) );

	public static string Run()
	{
		var check = new CircuitCheck();
		check.Equal( Local, CircuitChipTool.ResolveLayoutWarning( Local, Alternate ), "preserve local wording" );
		check.Equal( Local, CircuitChipTool.ResolveLayoutWarning( Local, null ), "no fallback required" );
		foreach ( var bad in new[] { "", "  ", Reason, "#" + Reason, "<b>warning</b>", "x\ty", "x\ny",
			"untouched {count}", "#other", new string( 'x', 241 ) } )
		{
			check.Equal( Alternate, CircuitChipTool.ResolveLayoutWarning( bad, Alternate ), "replace unresolved wording" );
			check.Equal( null, CircuitChipTool.ResolveLayoutWarning( null, bad ), "invalid fallback cannot arm" );
		}
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || !player.IsValid() ) return "Requires the local playing host";
		var holder = new GameObject( player.GameObject, true, "chip_warning_test" );
		try
		{
			var tool = holder.AddComponent<CircuitChipTool>( false );
			var hud = Notices.Current != null && Notices.Current.Panel != null;
			var local = CircuitChipTool.LocalLayoutWarning();
			var before = hud ? Count() : 0;
			var stale = tool.BeginProgramRequest();
			var active = tool.BeginProgramRequest();
			tool.Answer( Reason, "", stale, Alternate );
			check.True( !tool.ReviewingLayout && !tool.HasProgramAnswer && (!hud || Count() == before), "ignore old warning" );
			if ( local == "" )
			{
				tool.Answer( Reason, "", active, Reason );
				check.True( tool.HasProgramAnswer && !tool.ReviewingLayout && tool.LayoutWarning is null, "missing template disarms" );
				tool.Answer( Reason, "", active, Alternate );
				check.True( !tool.ReviewingLayout && (!hud || Count() == before), "failed receipt cannot replay" );
				active = tool.BeginProgramRequest();
			}

			tool.Answer( Reason, "", active, Alternate );
			var expected = local == "" ? Alternate : local;
			if ( hud )
			{
				check.True( tool.ReviewingLayout && tool.LayoutWarning == expected && Count() == before + 1,
					"fresh request arms on one recipient notice" );
				tool.Answer( Reason, "", active, Alternate );
				check.True( tool.ReviewingLayout && Count() == before + 1, "no duplicate notice" );
			}
			else check.True( !tool.ReviewingLayout && tool.LayoutWarning is null, "missing HUD blocks approval" );

			tool.CancelLayoutReview();
			check.True( !tool.ReviewingLayout && tool.LayoutWarning is null, "cancel clears wording" );
			var fresh = tool.BeginProgramRequest();
			tool.Answer( Reason, "", active, Alternate );
			check.True( !tool.ReviewingLayout && !tool.HasProgramAnswer, "old warning cannot approve a later upload" );
			tool.Answer( null, "", fresh );
			check.True( tool.HasProgramAnswer && tool.Refusal is null && !tool.ReviewingLayout, "fresh success remains independent" );
		}
		finally { holder.DestroyImmediate(); }
		return check.Result();
	}
}
