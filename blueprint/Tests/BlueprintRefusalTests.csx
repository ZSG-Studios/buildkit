/// <summary>
/// Every copy and paste refusal the host makes, each with its reason code, and that a refused paste
/// queues nothing.
/// </summary>
public static class BlueprintRefusalTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 11 );
		var policy = BlueprintPolicy.Current();
		var hooks = BlueprintHost.Hooks();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );

			// Copy refusals
			check.Equal( "blueprint.refuse.no_target", world.Copy( null ), "copying nothing is refused" );
			var notYours = hooks.Copy( new BlueprintSelection { Caller = world.Caller, Target = a, Point = a.WorldPosition, CanAccess = ( GameObject go ) => false } );
			check.Equal( "blueprint.refuse.not_yours", notYours.Reason, "copying someone else's object is refused" );
			check.Equal( "blueprint.refuse.nothing_selected", world.CopyArea( new Vector3( 0f, 0f, 1500f ), 50f, true ), "an empty area is refused" );

			policy.MaxObjects = 1;
			check.Equal( "blueprint.refuse.too_many", world.Copy( a ), "copying more than the object limit is refused" );
			policy.MaxObjects = 500;

			policy.MaxChars = 100;

			// A copy's size is only known when the Copy lane has serialized it, so the refusal comes
			// there: the request itself is taken, and nothing is held afterwards.
			check.Equal( null, world.Copy( a ), "a copy over the size limit is taken by the request" );
			check.Equal( "blueprint.refuse.too_big", world.LastCopyRefusal, "and refused when it is made" );
			check.True( BlueprintCallers.For( world.Caller ).Clip is null, "but a blueprint too big for the limit is never held" );
			policy.MaxChars = 8_000_000;

			check.Equal( null, world.CopyArea( Vector3.Zero, 200f, false ), "an area copy is allowed" );
			check.Equal( 2, world.LastCount, "it takes both props" );

			// Paste refusals, with a held blueprint
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			check.Equal( "blueprint.refuse.no_target", world.Paste( null ), "pasting at nothing is refused" );
			check.Equal( "blueprint.refuse.too_far", world.Paste( new Vector3( 0f, 0f, policy.MaxPasteDistance + 5000f ) ), "pasting out of reach is refused" );

			var noPlayer = hooks.Paste( new BlueprintPasteRequest { Caller = world.Caller, Point = world.Base } );
			check.Equal( "blueprint.refuse.unavailable", noPlayer.Reason, "a paste with no player is refused" );

			policy.AllowOriginalPosition = false;
			check.Equal( "blueprint.refuse.original_off", world.Paste( null, 0f, true, true ), "original position is refused when the policy turns it off" );
			policy.AllowOriginalPosition = true;

			policy.MaxObjects = 1;
			check.Equal( "blueprint.refuse.too_many", world.Paste( new Vector3( 0f, 0f, 300f ) ), "a blueprint over a lowered limit is refused at paste" );
			policy.MaxObjects = 500;

			check.True( BlueprintCallers.For( world.Caller ).Job is null, "no refused paste queued anything" );

			// Cooldown
			policy.PasteCooldown = 1000f;
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 300f ) ), "the first paste is allowed" );
			world.RunPaste();
			check.Equal( "blueprint.refuse.cooldown", world.Paste( new Vector3( 0f, 0f, 500f ) ), "a second paste inside the cooldown is refused" );
			policy.PasteCooldown = 0f;

			// A plain dupe (no origin) can't go back to an original position.
			var plain = Json.Serialize( DuplicationData.CreateFromObjects( new[] { a }, new Transform( a.WorldPosition ) ) );
			check.Equal( null, world.Upload( plain, policy.ChunkChars ), "a plain dupe uploads" );
			check.Equal( "blueprint.refuse.no_origin", world.Paste( null, 0f, true, true ), "a blueprint without an origin can't paste at it" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
