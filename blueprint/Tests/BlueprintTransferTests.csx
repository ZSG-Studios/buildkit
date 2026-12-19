/// <summary>
/// Transfers are paced and capped. The owner's pacer keeps uploads to the host's rate. The host sends
/// queued copy downloads round-robin, one chunk per player per turn, within each player's rate and the
/// server's; a copy waits while its player's last one is still going out; uploads arriving faster than
/// the rate are refused; at most MaxConcurrentUploads players upload at once; the characters held for
/// all players stay under MaxHeldCharsTotal; and the server makes at most CopiesPerSecondTotal copies a second.
/// </summary>
public static class BlueprintTransferTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -10 );
		var policy = BlueprintPolicy.Current();
		var hooks = BlueprintHost.Hooks();
		var scene = Game.ActiveScene;
		var fakes = new List<Guid>();
		try
		{
			// The owner's pacer: a burst of one second of the rate, then nine tenths of it.
			var text = new string( 'x', 100 );
			var pacer = new BlueprintPacer();
			pacer.Start( 1, text, 10, 20 );
			check.Equal( 2, pacer.Take( 0 ).Count, "the first burst is one second of the rate" );
			check.Equal( 1, pacer.Take( 1 ).Count, "then 18 characters a second" );
			var paced = 3;
			for ( var i = 0; i < 20 && pacer.IsActive; i++ ) paced += pacer.Take( 1 ).Count;
			check.Equal( 10, paced, "every chunk goes in the end" );
			check.True( !pacer.IsActive, "and the upload is done" );
			pacer.Start( 2, text, 10, 0 );
			check.Equal( 10, pacer.Take( 0 ).Count, "with no rate everything goes at once" );

			// Host downloads: three players, 100 character chunks, the server's rate the tighter one.
			// Ticks are a sixteenth of a second, which floating point holds exactly.
			policy.ChunkChars = 100;
			policy.TransferCharsPerSecond = 1000;
			policy.ServerTransferCharsPerSecond = 1000;
			var blueprint = new string( 'y', 3000 );
			var sent = new int[3];
			for ( var i = 0; i < 3; i++ )
			{
				var id = Guid.NewGuid();
				fakes.Add( id );
				var session = new BlueprintCaller();
				var index = i;
				session.Download.Start( blueprint, policy.ChunkChars, ( BlueprintChunk chunk ) =>
				{
					sent[index]++;
					return true;
				} );
				BlueprintCallers.Adopt( id, session );
			}

			var driver = BlueprintPasteDriver.For( scene );
			var now = 5000.0;
			var serverBurst = 1000 * 0.1 + 100;
			var total = driver.SendDownloads( now );
			check.True( total <= serverBurst, "the first tick sends at most the server's burst (" + total + ")" );
			var unfair = 0;
			for ( var tick = 1; tick <= 32; tick++ )
			{
				total += driver.SendDownloads( now + tick / 16.0 );
				if ( sent.Max() - sent.Min() > 1 ) unfair++;
			}

			check.True( total <= 1000 * 2.0 + serverBurst, "two seconds send at most two seconds of the server's rate and its burst (" + total + ")" );
			check.True( total >= 1000 * 2.0 - 100, "and keep up with it (" + total + ")" );
			check.Equal( 0, unfair, "the players take turns, one chunk each" );

			// The players' own rate, with the server's off: each player at most its rate and burst.
			policy.ServerTransferCharsPerSecond = 0;
			var before = sent.ToArray();
			for ( var tick = 33; tick <= 42; tick++ ) driver.SendDownloads( now + tick / 16.0 );
			for ( var i = 0; i < 3; i++ )
			{
				var chars = (sent[i] - before[i]) * 100;
				check.True( chars <= 1000 * (10 / 16.0) + (1000 * 0.25 + 100), "a player gets at most their rate and burst (" + chars + ")" );
				check.True( sent[i] < 30, "so the download is still going" );
			}

			// A sender that can no longer deliver drops its download.
			var broken = new BlueprintCaller();
			broken.Download.Start( blueprint, policy.ChunkChars, ( BlueprintChunk chunk ) => false );
			var brokenId = Guid.NewGuid();
			fakes.Add( brokenId );
			BlueprintCallers.Adopt( brokenId, broken );
			driver.SendDownloads( now + 10.0 );
			check.True( !broken.Download.IsActive, "a download whose tool is gone is dropped" );
			foreach ( var id in fakes ) BlueprintCallers.Release( id );
			fakes.Clear();

			// A copy waits while the player's last copy is still going out.
			BlueprintPasteDriver.StopAll( scene );
			policy.Reset();
			policy.CopyCooldown = 0f;
			policy.UploadCooldown = 0f;
			policy.CopiesPerSecondTotal = 0;
			policy.ChunkChars = 500;
			policy.TransferCharsPerSecond = 1;
			var p = world.Prop( Vector3.Zero );
			var q = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( p, q );
			var received = new List<BlueprintChunk>();
			var copy = hooks.Copy( new BlueprintSelection
			{
				Caller = world.Caller,
				Target = p,
				Point = p.WorldPosition,
				Send = ( BlueprintChunk chunk ) =>
				{
					received.Add( chunk );
					return true;
				}
			} );
			check.True( !copy.Refused, "the copy is made: " + copy.Reason );
			var mine = BlueprintCallers.For( world.Caller );

			// The copy is serialized in the Copy lane; its download starts when the job is done.
			var lane = BlueprintPasteDriver.For( scene );
			var guard = 0;
			while ( mine.CopyJob is not null && !mine.CopyJob.IsDone && guard++ < 500 ) lane.StepCopies( false );
			check.True( mine.CopyJob is null, "the copy is made in the lane" );
			check.True( mine.Clip is not null && mine.Clip.Data.Text.Length > 1000, "it takes several chunks" );
			check.Equal( 1, received.Count, "the first chunk goes at once, the rest wait for the rate" );
			check.True( mine.Download.IsActive, "the rest is queued" );
			check.Equal( "blueprint.refuse.downloading", world.Copy( p ), "another copy waits for it" );
			check.True( hooks.Clear( world.Caller ).Done, "letting the blueprint go" );
			check.True( !mine.Download.IsActive, "drops the download" );
			check.Equal( null, world.Copy( p ), "so copying works again" );
			var text2 = world.LastText;

			// Uploads arriving faster than the rate are refused.
			policy.TransferCharsPerSecond = 1000;
			mine.UploadRate.Reset();
			check.True( text2.Length > 2500, "the blueprint is bigger than two seconds of the rate" );
			check.Equal( "blueprint.refuse.too_fast", world.Upload( text2, policy.ChunkChars ), "an upload sent all at once is too fast" );
			check.True( !mine.Upload.IsActive, "and is dropped" );
			policy.TransferCharsPerSecond = 0;
			check.Equal( null, world.Upload( text2, policy.ChunkChars ), "with no rate it is taken" );

			// At most MaxConcurrentUploads players upload at once. The other players here are stand-ins
			// that aren't connected, so they are checked without the hooks (which prune departed players).
			policy.TransferCharsPerSecond = 1000;
			policy.ServerTransferCharsPerSecond = 2000;
			check.Equal( 2, policy.MaxConcurrentUploads, "two uploads fit the server's rate" );
			for ( var i = 0; i < 2; i++ )
			{
				var other = new BlueprintCaller();
				other.Upload.Begin( 1000, 2, policy.MaxChars, policy.ChunkChars );
				var id = Guid.NewGuid();
				fakes.Add( id );
				BlueprintCallers.Adopt( id, other );
			}

			check.Equal( 2, BlueprintCallers.Uploading( mine ), "two others upload" );
			check.Equal( "blueprint.refuse.server_busy", BlueprintServerHost.UploadRoom( mine, 1000, policy ), "a third upload at once is refused" );
			BlueprintCallers.Release( fakes[0] );
			check.Equal( null, BlueprintServerHost.UploadRoom( mine, 1000, policy ), "one finished lets it start" );
			foreach ( var id in fakes ) BlueprintCallers.Release( id );
			fakes.Clear();

			// What the host keeps for everyone stays under MaxHeldCharsTotal.
			var holder = new BlueprintCaller { Clip = new BlueprintClip( BlueprintData.Read( text2 ) ) };
			var holderId = Guid.NewGuid();
			fakes.Add( holderId );
			BlueprintCallers.Adopt( holderId, holder );
			check.Equal( (long)text2.Length, holder.HeldChars, "a held blueprint counts its characters" );
			check.Equal( (long)text2.Length, BlueprintCallers.HeldChars( mine ), "everyone else holds that much" );
			policy.MaxHeldCharsTotal = text2.Length * 2 - 1;
			check.Equal( "blueprint.refuse.server_busy", BlueprintServerHost.UploadRoom( mine, text2.Length, policy ), "an upload past the cap is refused" );
			check.Equal( "blueprint.refuse.server_busy", BlueprintServerHost.CopyRoom( mine, text2.Length, policy ), "so is a copy" );
			policy.MaxHeldCharsTotal = text2.Length * 2;
			check.Equal( null, BlueprintServerHost.UploadRoom( mine, text2.Length, policy ), "at the cap an upload fits, the caller's own blueprint not counted" );
			check.Equal( null, BlueprintServerHost.CopyRoom( mine, text2.Length, policy ), "and so does a copy" );
			BlueprintCallers.Release( holderId );
			fakes.Clear();
			policy.MaxHeldCharsTotal = text2.Length - 1;
			check.Equal( null, world.Copy( p ), "through the hook, a copy bigger than the cap is taken by the request" );
			check.Equal( "blueprint.refuse.server_busy", world.LastCopyRefusal, "and refused when it is made: the host couldn't hold it" );
			check.Equal( "blueprint.refuse.server_busy", hooks.UploadBegin( world.Caller, text2.Length, BlueprintChunks.Count( text2.Length, policy.ChunkChars ) ).Reason, "so is such an upload" );
			policy.MaxHeldCharsTotal = 64_000_000;

			// The server makes at most CopiesPerSecondTotal copies in any one second.
			policy.Reset();
			policy.CopyCooldown = 0f;
			policy.UploadCooldown = 0f;
			policy.CopiesPerSecondTotal = 2;
			BlueprintPasteDriver.StopAll( scene );
			check.Equal( null, world.Copy( p ), "a first copy" );
			check.Equal( null, world.Copy( p ), "a second" );
			check.Equal( "blueprint.refuse.server_busy", world.Copy( p ), "a third within the second is refused" );
			var fresh = BlueprintPasteDriver.Find( scene );
			check.True( fresh is not null && fresh.TakeCopySlot( RealTime.Now + 1.5, 2 ), "a second later there is room again" );
		}
		finally
		{
			foreach ( var id in fakes ) BlueprintCallers.Release( id );
			world.Clean();
		}

		return check.Result();
	}
}
