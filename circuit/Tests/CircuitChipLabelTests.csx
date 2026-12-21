/// <summary>Checks the halted chip's billboard layout at the two interaction distances.</summary>
public static class CircuitChipLabelTests
{
	const string Recovery = "Code changed. Aim the Expression Chip tool here and press Reload.";

	public static string Run()
	{
		var check = new CircuitCheck();
		check.Equal( "Code changed. Aim the\nExpression Chip tool here\nand press Reload.",
			CircuitChipLabel.Wrap( Recovery ), "three lines retain the full recovery action" );
		check.Equal( "Quota exceeded (line 15)", CircuitChipLabel.Wrap( "Quota exceeded (line 15)" ),
			"short diagnostic unchanged" );
		const string token = "0123456789012345678901234567890123456789";
		var wrapped = CircuitChipLabel.Wrap( token + token + "!" );
		check.Equal( token + token + "…", wrapped.Replace( "\n", "" ), "long token keeps the 80-character preview" );
		foreach ( var line in wrapped.Split( '\n' ) ) check.True( line.Length <= 27, "long token bounded" );

		var camera = Game.ActiveScene?.Camera;
		if ( !camera.IsValid() ) return "A playing harness camera is required";
		var rig = new CircuitTestRig();
		var label = new CircuitChipLabel();
		try
		{
			var root = rig.Keep( new GameObject( true, "circuit_test_error_label" ) );
			root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
			var near = Place( check, label, root, camera, 72f );
			var normal = Place( check, label, root, camera, 112f );
			check.True( near == normal, "distance change reuses the same holder" );
			label.Show( root, "" );
			check.True( normal.IsValid() && !normal.Enabled, "successful recovery hides the error" );
		}
		finally
		{
			label.Clear();
			rig.Dispose();
		}
		return check.Result();
	}

	static GameObject Place( CircuitCheck check, CircuitChipLabel label, GameObject root, CameraComponent camera, float depth )
	{
		var view = camera.WorldRotation;
		root.WorldPosition = camera.WorldPosition + view.Forward * depth - view.Up * 12f;
		label.Show( root, Recovery );
		var holder = root.Children.FirstOrDefault( child => child.Name == "circuit_chip_label" );
		check.True( holder.IsValid(), "error label exists" );
		if ( !holder.IsValid() ) return null;
		var renderer = holder.GetComponent<TextRenderer>();
		check.True( holder.Enabled && renderer.IsValid(), "visible error renderer" );
		if ( !renderer.IsValid() ) return holder;
		var scope = renderer.TextScope;
		check.Equal( CircuitChipLabel.Wrap( Recovery ), scope.Text, "renderer preserves recovery lines" );
		check.Equal( CircuitLook.Invalid, scope.TextColor, "error colour retained" );
		check.Near( 24f, scope.FontSize, 0.01f, "error font size retained" );
		check.True( scope.Outline.Enabled, "outline enabled against sky" );
		check.Equal( Color.Black, scope.Outline.Color, "dark outline" );
		check.Near( 1.5f, scope.Outline.Size, 0.01f, "compact outline" );

		// At the witness field of view the focal length is about 768 pixels.
		// Keep a three-line block above the centre and inside the upper frame.
		var offset = holder.WorldPosition - camera.WorldPosition;
		var height = Vector3.Dot( offset, view.Up ) / depth;
		var em = 24f * holder.WorldTransform.Scale.x / depth;
		check.True( em >= 0.034f && em <= 0.041f, "legible, compact angular size" );
		check.True( height - 2f * em > 0.04f && height + 2f * em < 0.40f, "clear of tool and upper edge" );
		check.Near( 0f, Vector3.Dot( offset, view.Right ), 0.01f, "centred above chip" );
		return holder;
	}
}
