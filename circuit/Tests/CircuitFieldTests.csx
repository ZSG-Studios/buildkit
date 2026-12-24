/// <summary>Exercise real instrument displays when the Circuit art package is mounted.</summary>
public static class CircuitFieldTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var scene = Game.ActiveScene;
		var camera = scene.Camera;
		if ( !camera.IsValid() ) return "Missing camera";
		if ( !FileSystem.Mounted.FileExists( CircuitField.Root + "gate.vmdl_c" ) )
			return CircuitLooks.Find( "gate.and" ).Field ? "expected stock fallback" : "";
		var rig = new CircuitTestRig();
		var panels = CircuitLookPanels.Ensure( scene );
		var pose = new Transform( camera.WorldPosition + camera.WorldRotation.Forward * 90f, Rotation.LookAt( -camera.WorldRotation.Forward, camera.WorldRotation.Up ) );
		try
		{
			foreach ( var item in CircuitCatalog.All().Where( any => !any.IsExtension ).ToList() )
			{
				if ( item.Id == "chip" || item.Id == "control.fading_door" ) continue;
				check.True( CircuitLooks.Find( item.Id )?.Field == true, item.Id + " has field art" );
			}
			foreach ( var option in CircuitCatalog.All().Where( any => !any.IsExtension ).ToList() )
				if ( CircuitTvSize.Screen( option.Id ) )
					check.True( CircuitLooks.Find( option.Id ).Model() == CircuitLooks.Find( "display.monitor" ).Model(), "single housing " + option.Id );
			check.True( CircuitLooks.Find( "input.numpad_output" ).Model() == CircuitLooks.Find( "input.numpad" ).Model(), "one numpad housing" );
			var obj = Make( rig, "input.constant", pose );
			var c = obj.GetComponent<CircuitConstant>();
			c.Value = 42;
			c.RunEvaluate();
			Refresh( panels );
			check.Equal( "42", panels.TextFor( obj ), "physical constant reading" );
			c.Value = -56;
			c.RunEvaluate();
			Refresh( panels );
			check.Equal( "-56", panels.TextFor( obj ), "constant updates in the same slot" );
			var gps = Make( rig, "sensor.gps", pose ).GetComponent<CircuitGps>();
			gps.RunThink( 0.2f );
			Refresh( panels );
			var p = gps.WorldPosition;
			check.Equal( $"{p.x:0}  {p.y:0}  {p.z:0}", panels.TextFor( gps.GameObject ), "actual world coordinates" );
			var gate = Make( rig, "gate.xor", pose );
			Refresh( panels );
			check.True( panels.TextFor( gate ) is null, "no duplicate gate lettering" );
			check.Equal( "gate_xor", gate.GetComponent<ModelRenderer>().MaterialGroup, "XOR material survives enable" );
			var pad = Make( rig, "input.keypad", pose );
			var face = CircuitKeypadLayout.Surface( pad );
			for ( var k = 0; k < 14; k++ )
			{
				var position = face.PointToWorld( CircuitKeypadLayout.Centre( k, true ) );
				var ray = new Ray( position + pose.Rotation.Forward * 30, -pose.Rotation.Forward );
				check.Equal( k, CircuitKeypadLayout.Pick( pad, ray ), "field key " + k );
			}
			var keypad = pad.GetComponent<CircuitKeypad>();
			keypad.Reply( Connection.Local, 1 );
			check.True( !CircuitKeypadFace.IsDetailed( keypad ), "fresh field keypad has no detailed face" );
			CircuitKeypadFace.Update( keypad, 11, keypad.DisplayText );
			TextRenderer grant = null;
			foreach ( var owner in scene.GetAllObjects( true ) )
			{
				if ( owner.Name != "circuit_keypad_face" || owner.IsDestroyed || !owner.Active ||
					owner.WorldPosition.Distance( face.Position ) > 0.01f ) continue;
				foreach ( var child in owner.Children )
				{
					var text = child.GetComponent<TextRenderer>( true );
					if ( text.IsValid() && text.TextScope.Text == "GRANTED" ) grant = text;
				}
			}
			check.True( grant.IsValid() && !grant.Enabled && !grant.Active, "field grant configured but hidden on first update" );
			CircuitKeypadFace.UpdateFace( keypad, 11, keypad.DisplayText, face );
			var seen = false;
			foreach ( var label in scene.GetAllComponents<TextRenderer>() )
				if ( label == grant && label.Active && label.GameObject.Root.Name == "circuit_keypad_face" && label.TextScope.Text == "GRANTED" )
					seen = label.WorldPosition.Distance( pad.WorldTransform.PointToWorld( new Vector3( 0.7639f, 0, 3.05f ) ) ) < 0.05f;
			check.True( seen, "host grant on the KP-01 glass" );
			CircuitKeypadFace.Release( keypad );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
	static GameObject Make( CircuitTestRig rig, string id, Transform pose )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id, Surface = pose } );
		var root = rig.Keep( result.Object );
		root.Enabled = true;
		return root;
	}
	static void Refresh( CircuitLookPanels panels )
	{
		for ( var i = 0; i < CircuitWireRegistry.State().Objects.Count / CircuitLookPanels.RefreshPerFrame + 3; i++ ) panels.Refresh();
	}
}
