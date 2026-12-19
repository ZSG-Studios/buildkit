/// <summary>
/// The policy is permissive by default, resets cleanly, and its Allow rule refuses players in every
/// host hook.
/// </summary>
public static class BlueprintPolicyTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var policy = BlueprintPolicy.Current();
		var world = new BlueprintTestWorld( 1 );
		try
		{
			check.True( policy == BlueprintPolicy.Current(), "there is one policy" );
			check.Equal( 500, policy.MaxObjects, "500 objects by default" );
			check.Equal( 8_000_000, policy.MaxChars, "8M characters by default" );
			check.Equal( 16_000, policy.ChunkChars, "16k character chunks by default" );
			check.Equal( 500, policy.MaxChunks, "MaxChunks follows the sizes" );
			check.True( policy.AllowOriginalPosition, "original position pastes are allowed by default" );
			check.True( policy.Allow is null, "everyone may use Blueprint by default" );

			policy.ChunkChars = 0;
			check.Equal( 0, policy.MaxChunks, "a zero chunk size allows no chunks" );

			policy.MaxObjects = 3;
			policy.CopyCooldown = 7f;
			policy.MaxPackages = 1;
			policy.UploadCooldown = 9f;
			policy.MaxRunningPastes = 4;
			policy.Allow = ( Connection c ) => "blueprint.refuse.not_allowed";
			policy.Reset();
			check.Equal( 500, policy.MaxObjects, "Reset restores the object limit" );
			check.Equal( 16_000, policy.ChunkChars, "Reset restores the chunk size" );
			check.Near( 0.5f, policy.CopyCooldown, 0.0001f, "Reset restores the half second copy cooldown" );
			check.Equal( 100, policy.MaxPackages, "Reset restores the 100 package limit" );
			check.Near( 1f, policy.UploadCooldown, 0.0001f, "Reset restores the one second upload cooldown" );
			check.Equal( 0, policy.MaxRunningPastes, "Reset removes the server-wide paste cap" );
			check.True( policy.Allow is null, "Reset removes the Allow rule" );

			// The Allow rule applies to every hook
			var prop = world.Prop( Vector3.Zero );
			policy.Allow = ( Connection c ) => c == world.Caller ? "blueprint.refuse.not_allowed" : null;
			var hooks = BlueprintHost.Hooks();
			check.Equal( "blueprint.refuse.not_allowed", world.Copy( prop ), "Allow refuses a copy" );
			check.Equal( "blueprint.refuse.not_allowed", hooks.UploadBegin( world.Caller, 10, 1 ).Reason, "Allow refuses an upload" );
			check.Equal( "blueprint.refuse.not_allowed", hooks.UploadChunk( world.Caller, 0, "x" ).Reason, "Allow refuses a chunk" );
			check.Equal( "blueprint.refuse.not_allowed", world.Paste( Vector3.Zero ), "Allow refuses a paste" );

			policy.Allow = ( Connection c ) => null;
			check.Equal( null, world.Copy( prop ), "an Allow rule that returns null allows" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
