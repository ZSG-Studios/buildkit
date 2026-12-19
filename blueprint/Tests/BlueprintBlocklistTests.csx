/// <summary>
/// The host re-checks blueprints against the Duplicator's blocked components: blocked kinds are found
/// anywhere in an object, a blueprint holding one is refused at paste time even if it got past the
/// copy (as a hand-made upload would), and nothing it read is left behind.
/// </summary>
public static class BlueprintBlocklistTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 5 );
		try
		{
			var fine = world.Prop( Vector3.Zero );
			check.True( BlueprintBlocklist.FindBlocked( fine ) is null, "a plain prop has nothing blocked" );

			var spawn = world.Prop( new Vector3( 60f, 0f, 0f ) );
			var child = new GameObject( spawn, false, "deep child" );
			child.AddComponent<SpawnPoint>();
			check.True( BlueprintBlocklist.FindBlocked( spawn ) is SpawnPoint, "a blocked component on a disabled child is found" );
			check.True( BlueprintBlocklist.FindBlocked( new[] { fine, spawn } ) is SpawnPoint, "it is found among several roots" );
			check.True( BlueprintBlocklist.FindBlocked( (GameObject)null ) is null, "nothing is blocked in no object" );

			var listener = world.Prop( new Vector3( 120f, 0f, 0f ) );
			listener.AddComponent<AudioListener>();
			check.True( BlueprintBlocklist.IsBlocked( listener.GetComponent<AudioListener>() ), "an audio listener is blocked" );
			check.True( !BlueprintBlocklist.IsBlocked( fine.GetComponent<Rigidbody>() ), "a rigidbody is not blocked" );

			// A blueprint made outside the selector (as an upload can be) still can't paste a blocked object.
			var origin = new Transform( spawn.WorldPosition );
			var text = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { fine, spawn }, origin ), origin );
			check.Equal( null, world.Upload( text, BlueprintPolicy.Current().ChunkChars ), "the hand-made blueprint uploads" );
			check.True( world.LastDone && world.LastCount == 2, "it is ready with both objects" );

			var before = Game.ActiveScene.Children.Count( x => !x.IsDestroyed );
			check.Equal( "blueprint.refuse.blocked", world.PasteRun( new Vector3( 0f, 0f, 300f ) ), "pasting it is refused once it is read" );
			check.True( BlueprintCallers.For( world.Caller ).Job is { IsDone: true, IsCancelled: true }, "the paste ends cancelled" );

			// Destroyed objects go at the end of the frame, so count the ones that are still live.
			var after = Game.ActiveScene.Children.Count( x => !x.IsDestroyed );
			check.True( after <= before, "nothing it read is left in the scene" );

			// Action graph components (IActionComponent) and the legacy fog are blocked like the Duplicator's.
			var scripted = world.Prop( new Vector3( 180f, 0f, 0f ) );
			var action = scripted.AddComponent<Sandbox.ActionGraphs.UpdateActionComponent>();
			check.True( BlueprintBlocklist.IsBlocked( action ), "an action graph component is blocked" );
#pragma warning disable CS0618
			var fogHolder = world.Loose( new Vector3( 240f, 0f, 0f ) );
			var gradientFog = fogHolder.AddComponent<GradientFog>();
			var cubemapFog = fogHolder.AddComponent<CubemapFog>();
			check.True( BlueprintBlocklist.IsBlocked( gradientFog ), "legacy gradient fog is blocked" );
			check.True( BlueprintBlocklist.IsBlocked( cubemapFog ), "legacy cubemap fog is blocked" );
#pragma warning restore CS0618

			var scriptedOrigin = new Transform( scripted.WorldPosition );
			var scriptedText = BlueprintData.Write( DuplicationData.CreateFromObjects( new[] { scripted }, scriptedOrigin ), scriptedOrigin );
			check.True( scriptedText.Contains( "UpdateActionComponent" ), "the hand-made blueprint carries the action graph component" );
			check.Equal( null, world.Upload( scriptedText, BlueprintPolicy.Current().ChunkChars ), "the action graph blueprint uploads" );
			check.Equal( "blueprint.refuse.blocked", world.PasteRun( new Vector3( 0f, 0f, 300f ) ), "pasting an action graph component is refused" );
			check.True( BlueprintCallers.For( world.Caller ).Job is { IsDone: true, IsCancelled: true }, "the action graph paste ends cancelled" );
			check.True( !Game.ActiveScene.GetAllComponents<Sandbox.ActionGraphs.UpdateActionComponent>().Any( x => x != action && !x.GameObject.IsDestroyed ),
				"no pasted action graph component is left in the scene" );

			// The copy itself skips blocked objects instead of taking them.
			check.Equal( "blueprint.refuse.nothing_selected", world.Copy( spawn ), "copying only a blocked object takes nothing" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
