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
			policy.MaxRunningPastes = 1;
			policy.PasteObjectsPerTick = 1;
			policy.ServerPasteObjectsPerTick = 0;
			policy.PrepareObjectsPerTick = 0;
			policy.ReadSliceObjects = 0;
			policy.MaxGroupObjects = 0;
			policy.CopyMsPerTick = 0;
			policy.CopySliceRoots = 0;
			policy.MaxTotalObjects = 1;
			policy.ReadObjectsPerMinute = 0;
			policy.ServerReadObjectsPerSecond = 0;
			policy.CopyObjectsPerSecondTotal = 0;
			policy.ReleaseRootsPerTick = 0;
			policy.PasteMsPerTick = 0;
			policy.RemovalMsPerTick = 0;
			policy.RemoveObjectsPerTick = 0;
			policy.ImmediateRoots = 0;
			policy.TransferCharsPerSecond = 0;
			policy.ServerTransferCharsPerSecond = 0;
			policy.MaxHeldCharsTotal = 0;
			policy.CopiesPerSecondTotal = 0;
			check.Equal( 0, policy.MaxConcurrentUploads, "no upload cap with the rates off" );
			policy.Allow = ( Connection c ) => "blueprint.refuse.not_allowed";
			policy.Reset();
			check.Equal( 500, policy.MaxObjects, "Reset restores the object limit" );
			check.Equal( 16_000, policy.ChunkChars, "Reset restores the chunk size" );
			check.Near( 0.5f, policy.CopyCooldown, 0.0001f, "Reset restores the half second copy cooldown" );
			check.Equal( 100, policy.MaxPackages, "Reset restores the 100 package limit" );
			check.Near( 1f, policy.UploadCooldown, 0.0001f, "Reset restores the one second upload cooldown" );
			check.Equal( 8, policy.MaxRunningPastes, "Reset restores the cap of eight pastes running at once" );
			check.Equal( 64, policy.PasteObjectsPerTick, "Reset restores 64 objects per paste per tick" );
			check.Equal( 32, policy.ServerPasteObjectsPerTick, "Reset restores 32 objects per tick for all pastes" );
			check.Equal( 8, policy.PrepareObjectsPerTick, "Reset restores 8 objects read per tick" );
			check.True( policy.PasteMsPerTick == 1.5, "Reset restores 1.5 ms of paste work per step" );
			check.Equal( 8, policy.ReadSliceObjects, "Reset restores 8 objects per read slice" );
			check.Equal( 24, policy.MaxGroupObjects, "Reset restores the 24 object group cap" );
			check.True( policy.CopyMsPerTick == 1.0, "Reset restores 1.0 ms of copy work per step" );
			check.Equal( 16, policy.CopySliceRoots, "Reset restores 16 roots per copy slice" );
			check.True( policy.RemovalMsPerTick == 0.5, "Reset restores 0.5 ms of removal per step" );
			check.Equal( 64, policy.RemoveObjectsPerTick, "Reset restores 64 objects removed per step" );
			check.Equal( 8, policy.ImmediateRoots, "Reset restores 8 roots removed at once" );
			check.Equal( 2000, policy.MaxTotalObjects, "Reset restores 2000 objects in all per blueprint" );
			check.Equal( 4000, policy.ReadObjectsPerMinute, "Reset restores 4000 objects read per player per minute" );
			check.Equal( 400, policy.ServerReadObjectsPerSecond, "Reset restores 400 objects read per second for the server" );
			check.Equal( 1000, policy.CopyObjectsPerSecondTotal, "Reset restores 1000 objects copied per second for the server" );
			check.Equal( 8, policy.ReleaseRootsPerTick, "Reset restores 8 roots re-sent per tick" );
			check.Equal( 262_144, policy.TransferCharsPerSecond, "Reset restores the per-player transfer rate" );
			check.Equal( 4_194_304, policy.ServerTransferCharsPerSecond, "Reset restores the server transfer rate" );
			check.Equal( 64_000_000, policy.MaxHeldCharsTotal, "Reset restores the held characters cap" );
			check.Equal( 8, policy.CopiesPerSecondTotal, "Reset restores eight copies a second for the server" );
			check.Equal( 16, policy.MaxConcurrentUploads, "sixteen uploads fit the server rate at once" );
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
