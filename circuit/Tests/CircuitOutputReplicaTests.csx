/// <summary>
/// Replay the host's editable settings and synchronized values on fresh components. This tests first
/// render and edits without input replay. Delivery to a joining client needs a live join.
/// </summary>
public static class CircuitOutputReplicaTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var limits = CircuitHost.Limits();
		var rate = limits.IndicatorUpdatesPerSecond;
		try
		{
			limits.IndicatorUpdatesPerSecond = 0;
			Lamp( check, rig );
			Indicator( check, rig );
		}
		finally
		{
			limits.IndicatorUpdatesPerSecond = rate;
			rig.Dispose();
		}

		return check.Result();
	}

	static void Lamp( CircuitCheck check, CircuitTestRig rig )
	{
		var source = (CircuitLamp)rig.Spawn( "display.lamp" );
		rig.Feed( source, "On", true );
		rig.Feed( source, "Color", new Vector3( 0, 255, 255 ) );
		source.Radius = 448;
		source.Brightness = 0.5f;
		var replica = (CircuitLamp)rig.Spawn( "display.lamp" );
		var model = replica.GameObject.AddComponent<ModelRenderer>();
		var light = replica.GameObject.Components.Get<PointLight>( FindMode.EverythingInSelf );
		replica.Radius = source.Radius;
		replica.Brightness = source.Brightness;
		replica.Lit = source.Lit;
		replica.Tint = source.Tint;
		replica.Show();

		var cyan = new Color( 0, 1, 1 );
		check.True( light.Enabled && model.Tint == cyan, "the fresh lamp lights with the host input colour" );
		check.Equal( 448f, light.Radius, "the fresh lamp uses the edited radius" );
		check.True( light.LightColor == cyan * 0.5f, "the fresh lamp uses the edited brightness" );

		source.Radius = 640;
		source.Brightness = 0.75f;
		replica.Radius = source.Radius;
		replica.Brightness = source.Brightness;
		replica.Show();
		check.True( light.Radius == 640 && light.LightColor == cyan * 0.75f, "settings alone refresh the light" );
		replica.Lit = false;
		replica.Show();
		check.True( !light.Enabled && model.Tint == replica.BulbTint(), "off restores the bulb look" );
	}

	static void Indicator( CircuitCheck check, CircuitTestRig rig )
	{
		var source = (CircuitIndicator)rig.Spawn( "display.indicator" );
		source.OffValue = 10;
		source.OnValue = 30;
		rig.Feed( source, "A", 15.0 );
		source.OffColor = Color.Blue;
		source.OnColor = Color.Red;
		var replica = (CircuitIndicator)rig.Spawn( "display.indicator" );
		var model = replica.GameObject.AddComponent<ModelRenderer>();
		replica.OffColor = source.OffColor;
		replica.OnColor = source.OnColor;
		replica.Level = source.Level;
		replica.Show();

		var level = CircuitIndicator.Quantise( 0.25f );
		check.True( model.Tint == Color.Lerp( Color.Blue, Color.Red, level ), "the first tint uses the edited endpoints and host level" );
		source.OnColor = Color.White;
		replica.OnColor = source.OnColor;
		replica.Show();
		check.True( model.Tint == Color.Lerp( Color.Blue, Color.White, level ), "a colour edit refreshes the same level" );
		replica.Level = 0;
		replica.Show();
		check.True( model.Tint == Color.Blue, "zero shows the edited off colour" );
		replica.Level = 1;
		replica.Show();
		check.True( model.Tint == Color.White, "one shows the edited on colour" );
	}
}
