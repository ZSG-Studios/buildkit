/// <summary>
/// A part the guide has no words for, one from another addon say, still opens a page with its own
/// name, inputs and outputs. The key and the aiming are driven by tools/Test-CircuitHelpInput.ps1.
/// </summary>
public static class CircuitHelpGuideTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var go = new GameObject( true, "Stray help part" );
		try
		{
			var part = go.AddComponent<CircuitHelpStrayPart>();
			var page = CircuitHelpData.Live( part );
			check.True( page.Title == go.Name, $"the page is named after the part, not '{page.Title}'" );
			check.True( page.Inputs.Select( x => x.Id ).SequenceEqual( new[] { "Feed" } ), "its inputs are listed" );
			check.True( page.Outputs.Select( x => x.Id ).SequenceEqual( new[] { "Done", "Count" } ), "its outputs are listed" );

			part.CatalogId = "test.unlisted";
			page = CircuitHelpData.Live( part );
			check.True( page.Title == go.Name && page.Inputs.Count == 1 && page.Outputs.Count == 2,
				"an id nobody listed gets the same page" );
		}
		finally
		{
			go.Destroy();
			CircuitSystem.Prune();
		}
		return check.Result();
	}
}

public sealed class CircuitHelpStrayPart : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Feed", CircuitType.Number );
		ports.Output( "Done", CircuitType.Bool );
		ports.Output( "Count", CircuitType.Number );
	}
}