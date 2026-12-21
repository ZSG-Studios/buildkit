using System.Text.Json.Nodes;

/// <summary>Activation follows connections and native deliveries, independent of the live value.</summary>
public static class CircuitGateExpansionTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			var zero = (CircuitConstant)rig.Spawn( "input.constant" );
			zero.Value = 0;
			foreach ( var id in new[] { "and", "or", "nand", "nor", "add", "multiply", "min", "max" } )
			{
				var gate = (CircuitMultiGate)rig.Spawn( "gate." + id );
				check.Equal( 2, gate.Ports.Inputs.Count, id + " initially A and B" );
				for ( var i = 0; i < 8; i++ )
				{
					var name = CircuitMultiGate.Names[i];
					check.True( rig.Wire( zero, "Out", gate, name ) is null && gate.IsWired( name ), id + " wired zero " + name );
					check.Equal( Math.Min( 8, Math.Max( 2, i + 2 ) ), gate.Ports.Inputs.Count, id + " one spare after " + name );
				}
				check.True( !gate.Forget( "C" ), "wired input protected" );
				var last = gate.WireInto( "H" );
				CircuitWiring.Unlink( Connection.Local, gate, "C" );
				check.True( gate.CanForget( "C" ) && gate.Forget( "C" ), id + " dismiss disconnected input" );
				check.True( gate.WireInto( "H" ) == last && !gate.CanForget( "C" ), "later wires survive gap" );
			}

			var product = (CircuitMultiplyGate)rig.Spawn( "gate.multiply" );
			product.A = 3;
			product.B = 4;
			product.RunEvaluate();
			check.Equal( 12.0, CircuitTestRig.Number( product ), "unused spare ignored" );
			product.C = 0;
			product.RunEvaluate();
			check.Equal( 0.0, CircuitTestRig.Number( product ), "native zero activates C" );
			check.True( product.Ports.FindInput( "D" ) is not null && !product.IsWired( "C" ), "native input is separate from Circuit wiring" );

			var interlock = (CircuitAndGate)rig.Spawn( "gate.and" );
			interlock.A = true;
			interlock.B = true;
			interlock.C = false;
			interlock.RunEvaluate();
			check.True( !interlock.Output( "Out" ).IsOn && interlock.Slots == 7, "native false interlock" );
			var snapshot = interlock.GameObject.Serialize().AsObject();
			snapshot["__guid"] = JsonValue.Create( Guid.NewGuid() );
			foreach ( var component in snapshot["Components"].AsArray() )
				component["__guid"] = JsonValue.Create( Guid.NewGuid() );
			snapshot["Enabled"] = false;
			var root = rig.Keep( new GameObject( false ) );
			using ( Game.ActiveScene.BatchGroup() )
			{
				root.Deserialize( snapshot, new GameObject.DeserializeOptions { DisableScripts = true } );
			}
			var restored = root.GetComponent<CircuitAndGate>( true );
			check.True( restored.IsValid() && restored.Slots == 7, "active mask survives root snapshot" );
			if ( !restored.IsValid() ) return check.Result();
			restored.A = true;
			restored.B = true;
			restored.RunEvaluate();
			check.True( !restored.Output( "Out" ).IsOn && restored.Forget( "C" ), "saved C holds output low until removed" );
			restored.RunEvaluate();
			check.True( restored.Output( "Out" ).IsOn && interlock.Slots == 7, "independent restored settings" );
		}
		finally { rig.Dispose(); }
		return check.Result();
	}
}
