/// <summary>
/// Every copy and paste refusal the host makes, each with its reason code, and that a refused paste
/// creates nothing.
/// </summary>
public static class BlueprintRefusalTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 11 );
		var policy = BlueprintPolicy.Current();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );

			// Copy refusals
			check.Equal( "blueprint.refuse.no_target", world.Copy( null ).Reason, "copying nothing is refused" );
			var hooks = BlueprintHost.Hooks();
			var notYours = hooks.Copy( new BlueprintCopyRequest { Caller = world.Caller, Target = a, Point = a.WorldPosition, CanAccess = ( GameObject go ) => false } );
			check.Equal( "blueprint.refuse.not_yours", notYours.Reason, "copying someone else's object is refused" );
			check.Equal( "blueprint.refuse.nothing_selected", world.CopyArea( new Vector3( 0f, 3000f, 0f ), 50f, true ).Reason, "an empty area is refused" );

			policy.MaxObjects = 1;
			check.Equal( "blueprint.refuse.too_many", world.Copy( a ).Reason, "copying more than the object limit is refused" );
			policy.MaxObjects = 500;

			policy.MaxChars = 100;
			check.Equal( "blueprint.refuse.too_big", world.Copy( a ).Reason, "copying more than the size limit is refused" );
			policy.MaxChars = 8_000_000;

			var area = world.CopyArea( Vector3.Zero, 200f, false );
			check.Equal( null, area.Reason, "an area copy is allowed" );
			check.Equal( 2, area.Count, "it takes both props" );

			// Paste refusals, with a held blueprint
			check.Equal( null, world.Copy( a ).Reason, "the contraption copies" );
			var noPoint = world.PasteAt( Vector3.Zero );
			noPoint.Point = null;
			check.Equal( "blueprint.refuse.no_target", world.Paste( noPoint ).Reason, "pasting at nothing is refused" );

			var tooFar = world.PasteAt( Vector3.Zero );
			tooFar.Point = world.Base + new Vector3( 0f, 0f, policy.MaxPasteDistance + 5000f );
			check.Equal( "blueprint.refuse.too_far", world.Paste( tooFar ).Reason, "pasting out of reach is refused" );

			var noPlayer = world.PasteAt( Vector3.Zero );
			noPlayer.Player = null;
			check.Equal( "blueprint.refuse.unavailable", world.Paste( noPlayer ).Reason, "a paste with no player is refused" );

			policy.AllowOriginalPosition = false;
			var original = world.PasteAt( Vector3.Zero );
			original.AtOriginal = true;
			check.Equal( "blueprint.refuse.original_off", world.Paste( original ).Reason, "original position is refused when the policy turns it off" );
			policy.AllowOriginalPosition = true;

			policy.MaxObjects = 1;
			check.Equal( "blueprint.refuse.too_many", world.Paste( world.PasteAt( new Vector3( 0f, 0f, 300f ) ) ).Reason, "a blueprint over a lowered limit is refused at paste" );
			policy.MaxObjects = 500;

			check.True( world.Job is null, "no refused paste queued anything" );

			// Cooldown
			policy.PasteCooldown = 1000f;
			check.Equal( null, world.Paste( world.PasteAt( new Vector3( 0f, 0f, 300f ) ) ).Reason, "the first paste is allowed" );
			world.Job?.RunToEnd();
			check.Equal( "blueprint.refuse.cooldown", world.Paste( world.PasteAt( new Vector3( 0f, 0f, 500f ) ) ).Reason, "a second paste inside the cooldown is refused" );
			policy.PasteCooldown = 0f;

			// A plain dupe (no origin) can't go back to an original position.
			var plain = Json.Serialize( DuplicationData.CreateFromObjects( new[] { a }, new Transform( a.WorldPosition ) ) );
			var chunks = BlueprintChunks.Split( plain, policy.ChunkChars );
			hooks.UploadBegin( world.Caller, plain.Length, chunks.Count );
			for ( var i = 0; i < chunks.Count; i++ ) hooks.UploadChunk( world.Caller, i, chunks[i] );
			var noOrigin = world.PasteAt( Vector3.Zero );
			noOrigin.AtOriginal = true;
			check.Equal( "blueprint.refuse.no_origin", world.Paste( noOrigin ).Reason, "a blueprint without an origin can't paste at it" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
