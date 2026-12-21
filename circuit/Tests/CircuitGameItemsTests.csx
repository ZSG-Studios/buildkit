/// <summary>Game startup filters, stale menu actions and host admission of restored parts.</summary>
public static class CircuitGameItemsTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		var before = CircuitCatalog.All();
		var revision = CircuitExtensions.Revision();
		var saved = CircuitCatalog.Find( "physics.weight" ).Create;
		var excluded = new[] { "physics.weight", "physics.magnet", "gate.add", "chip",
			"control.fading_door", "display.text_screen", "input.numpad", "input.button" };
		System.Action restore = null;
		try
		{
			var gate = new CircuitPlacer( true );
			var button = rig.Spawn( "input.button" );
			Ownable.Set( button.GameObject, Connection.Local );
			var light = rig.Spawn( "display.lamp" );
			Ownable.Set( light.GameObject, Connection.Local );
			var root = rig.Keep( new GameObject( false, "saved_weight" ) );
			var weight = (CircuitWeight)saved( root );
			weight.CatalogId = "physics.weight";
			weight.BaseMass = 87;
			var legacy = rig.Keep( new GameObject( false, "legacy_magnet" ) );
			var magnet = legacy.AddComponent<CircuitMagnet>();
			check.True( !CircuitCatalog.ExcludePhysicsParts( new[] { "physics.weight", "gate.add" } ) &&
				CircuitExtensions.Revision() == revision, "invalid physics list rejected atomically" );
			restore = CircuitGameItems.Restrict( excluded );
			var visible = CircuitCatalog.All();
			check.True( CircuitExtensions.Revision() != revision && visible.Count == before.Count - excluded.Length &&
				before.Any( e => e.Id == "physics.weight" ), "filtered snapshot replaces but never mutates the original" );
			foreach ( var id in excluded )
			{
				check.True( CircuitCatalog.Find( id ) is null && !CircuitMenu.Visible( id ) &&
					!visible.Any( e => e.Id == id ), "catalog veto " + id );
				var refusal = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id } );
				if ( refusal.Object.IsValid() ) rig.Keep( refusal.Object );
				check.Equal( "circuit.refuse.unknown_component", refusal.Reason, "host spawn " + id );
			}
			check.True( gate.Chosen is null && !gate.Choices.Any( e => e.Id == "gate.add" ), "old gate selection blocked" );
			check.True( CircuitMenu.Visible( "input.numpad_output" ) &&
				CircuitMenu.Visible( CircuitMenu.Family( "display.graph" ) ), "remaining modes stay reachable" );
			check.True( !CircuitTab.Available( "circuit_chip" ) && !CircuitCatalogSheet.FadingQuery( "fading" ), "special rows hidden" );
			check.True( CircuitCatalog.Find( "physics.forcer" ) is not null && CircuitCatalog.Find( "physics.latch" ) is not null &&
				CircuitCatalog.Find( "gate.latch" ) is not null, "unrelated force and latch choices remain" );
			check.True( saved( legacy ) is null, "cached factory cannot create" );
			check.Equal( "circuit.refuse.unknown_component", CircuitChipUploads.Upload( new CircuitChipRequest { Caller = Connection.Local } ).Reason, "alternate chip creation" );
			var applied = false;
			var edit = new CircuitEditRequest { Caller = Connection.Local, Target = light, Entry = "input.button", Scale = 1,
				Hooks = new CircuitPlaceHooks { Apply = (target, settings) => { applied = true; } } };
			check.Equal( "circuit.refuse.unknown_component", CircuitEdit.Apply( edit ), "excluded destination" );
			edit.Target = button;
			edit.Entry = "display.lamp";
			check.Equal( "circuit.refuse.unknown_component", CircuitEdit.Apply( edit ), "excluded source" );
			check.True( !applied && button.Active && light.Active, "no mutation of existing live devices" );
			root.Enabled = true;
			legacy.Enabled = true;
			check.True( !weight.Enabled && !magnet.Enabled && !CircuitSystem.State().Live.Contains( weight ) &&
				!CircuitSystem.State().Live.Contains( magnet ), "saved and untagged physics denied before evaluation" );
			check.True( root.Enabled && weight.BaseMass == 87 && weight.CatalogId == "physics.weight", "saved body and settings retained" );
		}
		finally
		{
			restore?.Invoke();
			rig.Dispose();
		}
		check.True( CircuitCatalog.All().SequenceEqual( before ) && CircuitExtensions.Revision() != revision,
			"scope cleanup rebuilds the full ordered catalog" );
		return check.Result();
	}
}
