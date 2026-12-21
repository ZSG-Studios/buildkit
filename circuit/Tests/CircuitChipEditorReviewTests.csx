using Sandbox.UI;

/// <summary>Review an actual upload, cancel it through the editor, then replay the dismissed request id.</summary>
public static class CircuitChipEditorReviewTests
{
	public static string Run()
	{
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || !player.IsValid() ) return "Requires a local host";
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var holder = new GameObject( player.GameObject, true, "chip_review_test" );
		CircuitChipEditor panel = null;
		var policy = CircuitChipPolicy.Current();
		var compiles = policy.CompilesPerSecond;
		var chunks = policy.ChunksPerSecond;
		try
		{
			policy.CompilesPerSecond = 0;
			policy.ChunksPerSecond = 0;
			var tool = holder.AddComponent<CircuitChipTool>( false );
			const string initial = "@inputs A B\n@outputs Out\nOut = A";
			var chip = rig.Chip( initial, player.EyeTransform.Position + Vector3.Up * 240 );
			var reader = rig.Circuit.Spawn( "gate.negate" );
			Ownable.Set( reader.GameObject, Connection.Local );
			check.Equal( null, rig.Circuit.Wire( chip, "Out", reader, "A" ), "wire" );
			var wire = reader.WireInto( "A" );
			var point = new ToolMode.SelectionPoint { GameObject = chip.GameObject, LocalTransform = new Transform() };
			tool.Source = "@inputs B A\n@outputs Out\nOut = A";
			var bundle = tool.PackedBundle();
			panel = new CircuitChipEditor( tool );
			var local = CircuitChipTool.LocalLayoutWarning();
			var hud = Notices.Current != null && Notices.Current.Panel != null;
			var first = tool.BeginProgramRequest();
			tool.Part( 0, 1, bundle );
			tool.Upload( point, first );
			panel.Tick();
			var review = panel.Descendants.Single( p => p.HasClass( "chip-layout-review" ) );
			var warning = review.Descendants.OfType<Label>().Single( p => p.HasClass( "layout-warning" ) );
			check.True( tool.Refusal == "circuit.refuse.chip_layout" && chip.Source == initial && reader.WireInto( "A" ) == wire,
				"first upload requests review without changing the chip" );

			if ( !hud || local == "" )
			{
				// A host without a usable phrase or HUD cannot authorize the real second upload.
				check.True( !tool.ReviewingLayout && review.Style.Display == DisplayMode.None && string.IsNullOrEmpty( warning.Text ),
					"unavailable warning leaves no review" );
				var rejected = tool.BeginProgramRequest();
				tool.Part( 0, 1, bundle );
				tool.Upload( point, rejected, first );
				panel.Tick();
				check.True( tool.Refusal == "circuit.refuse.chip_layout" && !tool.ReviewingLayout &&
					chip.Source == initial && reader.WireInto( "A" ) == wire, "rejected approval cannot be replayed" );

				// Exercise recipient presentation with a distinct owner answer, never a host authorization.
				var next = tool.BeginProgramRequest();
				const string alternate = "Fixture review 10";
				tool.Answer( "circuit.refuse.chip_layout", "", next, alternate );
				panel.Tick();
				if ( hud )
				{
					check.True( tool.ReviewingLayout && review.Style.Display == DisplayMode.Flex &&
						warning.Text == alternate && warning.Text == tool.LayoutWarning, "fallback appears in editor" );
					panel.CancelReview();
					panel.Tick();
				}
				check.True( !tool.ReviewingLayout && review.Style.Display == DisplayMode.None &&
					string.IsNullOrEmpty( warning.Text ) && reader.WireInto( "A" ) == wire && chip.Source == initial,
					"cancel or absent HUD leaves wire and chip intact" );
				return check.Result();
			}

			check.True( tool.ReviewingLayout && review.Style.Display == DisplayMode.Flex &&
				warning.Text == local && warning.Text == tool.LayoutWarning, "layout warning displayed in recipient wording" );
			check.True( review.Descendants.Any( p => p.HasClass( "layout-cancel" ) ), "cancel action mounted" );
			panel.CancelReview();
			panel.Tick();
			check.True( !tool.ReviewingLayout && review.Style.Display == DisplayMode.None && string.IsNullOrEmpty( warning.Text ), "review dismissed" );
			var retry = tool.BeginProgramRequest();
			tool.Part( 0, 1, bundle );
			tool.Upload( point, retry, first );
			panel.Tick();
			check.True( tool.ReviewingLayout && warning.Text == local && chip.Source == initial && reader.WireInto( "A" ) == wire, "dismissed approval cannot be reused" );
			var last = tool.BeginProgramRequest();
			tool.Part( 0, 1, bundle );
			tool.Upload( point, last, retry );
			panel.Tick();
			check.True( !tool.ReviewingLayout && string.IsNullOrEmpty( warning.Text ) && chip.Source == tool.Source && reader.WireInto( "A" ) is null, "fresh review commits" );
		}
		finally
		{
			policy.CompilesPerSecond = compiles;
			policy.ChunksPerSecond = chunks;
			panel?.Delete( true );
			holder.DestroyImmediate();
			rig.Dispose();
		}
		return check.Result();
	}
}
