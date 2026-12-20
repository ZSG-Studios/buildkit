/// <summary>
/// Holograms: create/pos/ang/scale/model/colour/alpha/parent/delete, the per-chip, per-player
/// and per-tick caps, scale and distance clamps, refused models and parents, and clean-up when
/// the chip halts, gets a new program or is removed.
/// </summary>
public static class CircuitChipHologramTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var policy = CircuitChipPolicy.Current();
		var origin = new Vector3( -2000, -2500, 2400 );
		try
		{
			var chip = rig.Chip( "@persist Count Scale:vector Made\nholoCreate(1)\nholoCreate(2, entity():pos() + vec(0, 0, 50), vec(2, 2, 2), ang(0, 90, 0), vec(255, 0, 0), \"sphere\")\nholoAlpha(2, 128)\nholoParent(2, 1)\nCount = holoCount()\nScale = holoScale(2)\nMade = holoEntity(2):isValid()", origin );
			var holograms = CircuitChipTestRig.Runtime( chip ).Holograms;
			var one = holograms.Get( 1 );
			var two = holograms.Get( 2 );
			check.Equal( 2.0, CircuitChipTestRig.Number( chip, "Count" ), "two holograms" );
			check.Equal( 1.0, CircuitChipTestRig.Number( chip, "Made" ), "holoEntity finds them" );
			check.True( one.IsValid() && two.IsValid(), "they exist" );
			check.Near( origin, one.WorldPosition, 0.01f, "default position is the chip" );
			check.Near( origin + new Vector3( 0, 0, 50 ), two.WorldPosition, 0.01f, "position" );
			check.Near( new Vector3( 2 ), (Vector3)CircuitChipTestRig.Get( chip, "Scale" ), 0.01f, "scale" );
			check.Near( 90f, two.WorldRotation.Angles().yaw, 0.01f, "angles" );
			var renderer = two.GetComponent<ModelRenderer>();
			check.Near( 1f, renderer.Tint.r, 0.01f, "colour" );
			check.Near( 128f / 255f, renderer.Tint.a, 0.01f, "alpha" );
			check.True( renderer.Model == Model.Sphere, "model by name" );
			check.True( two.Parent == one, "holoParent to another hologram" );
			check.True( CircuitChipSystem.OwnerOf( one ) == Connection.Local, "holograms belong to the chip's owner" );

			var synced = two.GetComponent<CircuitChipHologram>();
			check.Equal( "sphere", synced.ModelName, "the published shape matches the renderer" );
			check.True( synced.Tint == renderer.Tint, "published tint includes alpha" );
			var again = holograms.Create( 2, origin + Vector3.Up * 25, new Vector3( 3 ), new Angles( 0, 45, 0 ), Color.White, "cube" );
			check.True( again == two && two.Parent == one && holograms.Count == 2, "reusing an index keeps its parent and count" );
			check.Near( origin + Vector3.Up * 25, two.WorldPosition, 0.01f, "a parented update uses world position" );
			check.Equal( "cube", synced.ModelName, "the replicated model follows the reused index" );

			var moved = rig.Chip( "holoCreate(1)\nholoPos(1, entity():pos() + vec(1e9, 0, 0))\nholoScale(1, vec(1e6, -1e6, 1))\nholoAng(1, ang(0, 45, 0))\nholoModel(1, \"plane\")\nholoColor(1, vec(0, 255, 0))\nholoColor(1, vec(0, 0, 255), 10)", origin );
			var far = CircuitChipTestRig.Runtime( moved ).Holograms.Get( 1 );
			check.Near( policy.MaxHologramDistance, far.WorldPosition.Distance( origin ), 1f, "positions stay within MaxHologramDistance" );
			check.Near( new Vector3( policy.MaxHologramScale, -policy.MaxHologramScale, 1 ), far.WorldScale, 0.01f, "scales stay within MaxHologramScale" );
			check.Near( 45f, far.WorldRotation.Angles().yaw, 0.01f, "holoAng" );
			check.True( far.GetComponent<ModelRenderer>().Model == Model.Plane, "holoModel" );
			check.Near( 1f, far.GetComponent<ModelRenderer>().Tint.b, 0.01f, "holoColor with alpha" );
			check.Near( 10f / 255f, far.GetComponent<ModelRenderer>().Tint.a, 0.01f, "alpha from holoColor" );

			var bad = rig.Chip( "@persist Made\nMade = holoCreate(1, vec(), vec(1), ang(), vec(255), \"../../secret\"):isValid()\nholoCreate(2)\nholoModel(2, \"nope.txt\")\nholoPos(2, vec(0 / 0, 0, 0))", origin );
			check.Equal( 0.0, CircuitChipTestRig.Number( bad, "Made" ), "a bad model path makes nothing" );
			var kept = CircuitChipTestRig.Runtime( bad ).Holograms.Get( 2 );
			check.True( kept.GetComponent<ModelRenderer>().Model == Model.Cube, "a bad model keeps the old one" );
			check.Near( origin, kept.WorldPosition, 0.01f, "a non-finite position is ignored" );

			// Model paths are cleaned, and new models load at most HologramModelLoadsPerTick a tick.
			check.True( CircuitChipHolograms.IsModelPath( "models/dev/box.vmdl" ), "a plain model path is fine" );
			check.True( !CircuitChipHolograms.IsModelPath( "../models/box.vmdl" ), "no .." );
			check.True( !CircuitChipHolograms.IsModelPath( "/models/box.vmdl" ), "no leading /" );
			check.True( !CircuitChipHolograms.IsModelPath( "models\\box.vmdl" ), "no backslashes" );
			check.True( !CircuitChipHolograms.IsModelPath( "models/box.vmdl_c" ), "only .vmdl" );
			check.True( !CircuitChipHolograms.IsModelPath( "models/" + new string( 'a', 200 ) + ".vmdl" ), "not too long" );
			policy.HologramModelLoadsPerTick = 1;
			var loader = rig.Chip( "@persist Made\nif (first()) { runOnTick(1)\nMade = holoCreate(1, entity():pos(), vec(1), ang(), vec(255), \"models/dev/box.vmdl\"):isValid()\nholoCreate(2)\nholoModel(2, \"models/citizen/citizen.vmdl\")\nholoCreate(3)\nholoModel(3, \"models/dev/box.vmdl\") }\nelseif (tickClk()) { holoModel(2, \"models/citizen/citizen.vmdl\") }", origin );
			var loaded = CircuitChipTestRig.Runtime( loader ).Holograms;
			check.Equal( 1.0, CircuitChipTestRig.Number( loader, "Made" ), "a model path loads" );
			check.True( loaded.Get( 1 ).GetComponent<ModelRenderer>().Model.ResourcePath == "models/dev/box.vmdl", "with that model" );
			check.True( loaded.Get( 2 ).GetComponent<ModelRenderer>().Model == Model.Cube, "a second new model in the same tick is refused" );
			check.True( loaded.Get( 3 ).GetComponent<ModelRenderer>().Model.ResourcePath == "models/dev/box.vmdl", "a model the chip already loaded costs nothing" );
			rig.Run( 1, 0.02f );
			check.True( loaded.Get( 2 ).GetComponent<ModelRenderer>().Model.ResourcePath == "models/citizen/citizen.vmdl", "the next tick it loads" );
			policy.HologramModelLoadsPerTick = 0;
			var none = rig.Chip( "@persist Made\nMade = holoCreate(1, vec(), vec(1), ang(), vec(255), \"models/dev/box.vmdl\"):isValid() + holoCreate(2, vec(), vec(1), ang(), vec(255), \"cube\"):isValid() * 10", origin );
			check.Equal( 10.0, CircuitChipTestRig.Number( none, "Made" ), "with no loads allowed only the built-in shapes work" );
			policy.Reset();

			// All of one player's chips together load at most HologramModelLoadsPerPlayerPerTick a tick.
			policy.HologramModelLoadsPerPlayerPerTick = 1;
			rig.Run( 1, 0.02f );
			var retry = "@persist Made\nif (first()) { runOnTick(1) }\nif (!Made) { Made = holoCreate(1, entity():pos(), vec(1), ang(), vec(255), \"models/dev/box.vmdl\"):isValid() }";
			var firstLoader = rig.Chip( retry, origin );
			var secondLoader = rig.Chip( retry, origin );
			check.Equal( 1.0, CircuitChipTestRig.Number( firstLoader, "Made" ), "the player's first load this tick is allowed" );
			check.Equal( 0.0, CircuitChipTestRig.Number( secondLoader, "Made" ), "another chip of the same player can't load a model in the same tick" );
			rig.Run( 1, 0.02f );
			check.Equal( 1.0, CircuitChipTestRig.Number( secondLoader, "Made" ), "the next tick it can" );
			policy.Reset();

			var deleter = rig.Chip( "@persist Left\nholoCreate(1)\nholoCreate(2)\nholoCreate(3)\nholoDelete(1)\nLeft = holoCount()\nholoDeleteAll()\nLeft = Left * 10 + holoCount()", origin );
			check.Equal( 20.0, CircuitChipTestRig.Number( deleter, "Left" ), "holoDelete and holoDeleteAll" );

			policy.MaxHologramsPerChip = 3;
			var greedy = rig.Chip( "@persist Made Can Remaining\nfor (I = 1, 5) { if (holoCreate(I):isValid()) { Made++ } }\nCan = holoCanCreate()\nRemaining = holoRemainingSpawns()", origin );
			check.Equal( 3.0, CircuitChipTestRig.Number( greedy, "Made" ), "per-chip cap" );
			check.Equal( 0.0, CircuitChipTestRig.Number( greedy, "Can" ), "holoCanCreate says no" );
			check.Equal( 0.0, CircuitChipTestRig.Number( greedy, "Remaining" ), "none remaining" );
			check.Equal( "", CircuitChipTestRig.Error( greedy ), "hitting the cap doesn't halt" );
			policy.Reset();

			var before = CircuitChipSystem.HologramsOf( Connection.Local );
			policy.MaxHologramsPerPlayer = before + 4;
			var first = rig.Chip( "@persist Made\nfor (I = 1, 3) { if (holoCreate(I):isValid()) { Made++ } }", origin );
			var second = rig.Chip( "@persist Made\nfor (I = 1, 3) { if (holoCreate(I):isValid()) { Made++ } }", origin );
			check.Equal( 3.0, CircuitChipTestRig.Number( first, "Made" ), "the first chip gets its holograms" );
			check.Equal( 1.0, CircuitChipTestRig.Number( second, "Made" ), "the per-player cap counts every chip" );
			policy.Reset();

			policy.HologramCreatesPerTick = 2;
			var burst = rig.Chip( "@persist Made\nif (first()) { runOnTick(1) }\nfor (I = 1, 5) { if (!holoEntity(I):isValid() & holoCreate(I):isValid()) { Made++ } }", origin );
			check.Equal( 2.0, CircuitChipTestRig.Number( burst, "Made" ), "per-tick cap" );
			rig.Run( 1, 0.02f );
			check.Equal( 4.0, CircuitChipTestRig.Number( burst, "Made" ), "more next tick" );
			policy.Reset();

			var box = rig.Circuit.Object( "circuit_chip_test_holo_box", origin + new Vector3( 0, 200, 0 ) );
			var foreign = rig.Chip( "@inputs Target:entity\nholoCreate(1)\nholoParent(1, Target)", origin, false );
			Ownable.Set( box, Connection.Local );
			rig.Circuit.Feed( foreign, "Target", CircuitValue.Of( box ) );
			check.True( CircuitChipTestRig.Runtime( foreign ).Holograms.Get( 1 ).Parent != box, "can't parent to things the owner can't touch" );
			var mine = rig.Chip( "@inputs Target:entity\nholoCreate(1)\nholoParent(1, Target)\nif (Target:isValid()) { holoUnparent(1) }", origin );
			rig.Circuit.Feed( mine, "Target", CircuitValue.Of( box ) );
			check.True( CircuitChipTestRig.Runtime( mine ).Holograms.Get( 1 ).Parent != box, "holoUnparent" );

			var temporary = rig.Chip( "holoCreate(1)\nholoCreate(2)", origin );
			var temporaryRuntime = CircuitChipTestRig.Runtime( temporary );
			temporary.GameObject.DestroyImmediate();
			CircuitSystem.Prune();
			check.Equal( 0, temporaryRuntime.Holograms.Count, "removing the chip removes its holograms" );
			check.True( CircuitChipSystem.Machine( temporary ) is null, "and forgets the chip" );

			var halting = rig.Chip( "@persist R\nholoCreate(1)\nerror(\"stop\")", origin );
			check.True( !halting.Running, "the chip halted" );
			check.Equal( 0, CircuitChipTestRig.Runtime( halting )?.Holograms.Count ?? 0, "halting removes its holograms" );

			var reprogrammed = rig.Chip( "holoCreate(1)", origin );
			var oldRuntime = CircuitChipTestRig.Runtime( reprogrammed );
			CircuitChipSystem.Program( reprogrammed, new CircuitChipBundle { Source = "@persist R" }, CircuitChipCompiler.Compile( "@persist R" ) );
			check.Equal( 0, oldRuntime.Holograms.Count, "a new program removes the old holograms" );
		}
		finally
		{
			policy.Reset();
			rig.Dispose();
		}

		return check.Result();
	}
}
