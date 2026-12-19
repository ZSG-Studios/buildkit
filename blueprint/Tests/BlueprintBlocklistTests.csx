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
			var hooks = BlueprintHost.Hooks();
			var chunks = BlueprintChunks.Split( text, BlueprintPolicy.Current().ChunkChars );
			hooks.UploadBegin( world.Caller, text.Length, chunks.Count );
			BlueprintResult uploaded = null;
			for ( var i = 0; i < chunks.Count; i++ ) uploaded = hooks.UploadChunk( world.Caller, i, chunks[i] );
			check.True( uploaded is { Done: true }, "the hand-made blueprint uploads" );

			var before = Game.ActiveScene.Children.Count;
			var result = world.Paste( world.PasteAt( new Vector3( 0f, 0f, 300f ) ) );
			check.Equal( "blueprint.refuse.blocked", result.Reason, "pasting it is refused" );
			check.True( world.Job is null, "no paste is queued" );

			// Destroyed objects go at the end of the frame, so count the ones that are still live.
			var after = Game.ActiveScene.Children.Count( x => !x.IsDestroyed );
			check.True( after <= before, "nothing it read is left in the scene" );

			// The copy itself skips blocked objects instead of taking them.
			var copied = world.Copy( spawn );
			check.Equal( "blueprint.refuse.nothing_selected", copied.Reason, "copying only a blocked object takes nothing" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
