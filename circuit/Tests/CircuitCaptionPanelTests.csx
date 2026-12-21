using Sandbox.UI;

public static class CircuitCaptionPanelTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var panel = new CircuitCaptionPanel();
		try
		{
			var probe = panel.Descendants.OfType<Label>().Single();
			var key = "#circuit.door.install";
			probe.Text = key;
			var expected = probe.Text == key || probe.Text == "circuit.door.install" ? "Install hardware" : key;
			check.Equal( expected, panel.Caption( key ), "missing caption or native token" );
			probe.Text = "unchanged";
			check.Equal( expected, panel.Caption( key ), "cached caption" );
			check.Equal( "unchanged", probe.Text, "hot read skips token resolution" );
			panel.LanguageChanged();
			check.Equal( expected, panel.Caption( key ), "caption after language signal" );
			check.True( probe.Text != "unchanged", "signal invalidated cache" );
			check.True( panel.Descendants.OfType<Label>().Single() == probe, "same probe reused" );
			check.Equal( "Pick a compatible port", panel.Caption( CircuitWireTool.PickHint( true ) ), "current connection hint" );
			check.Equal( "Connect ports, edit wires and watch live values.", panel.Caption( "#circuit.tool.wire.description" ), "current wire description" );
			check.Equal( "Choose a component, adjust its settings, then left-click a surface to place it.", panel.Caption( "#circuit.tool.spawn.description" ), "current component description" );
		}
		finally { panel.Delete( true ); }
		check.True( panel.Retired, "HUD teardown retires cache" );
		return check.Result();
	}
}
