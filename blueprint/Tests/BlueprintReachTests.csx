using System.Text.Json.Nodes;

/// <summary>
/// The host checks reach against where pasted objects really land, not only the aim point: a
/// hand-made upload that puts an object far from its origin, forges its bounds to lift the paste, or
/// forges its original position is refused, and nothing it read is left. Area copies must be centred
/// near the player, and blueprints over the total object limit (children included) are refused.
/// </summary>
public static class BlueprintReachTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( 7 );
		var policy = BlueprintPolicy.Current();
		var hooks = BlueprintHost.Hooks();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			var text = world.LastText;
			var far = policy.MaxPasteDistance + 4000f;
			var live = Game.ActiveScene.GetAllObjects( false ).Count();

			// One object placed far from the origin it is pasted around.
			var offsetObject = JsonNode.Parse( text ).AsObject();
			offsetObject["Objects"][1]["Position"] = "0," + far + ",0";
			check.Equal( null, world.Upload( offsetObject.ToJsonString(), policy.ChunkChars ), "the forged offset uploads" );
			check.Equal( "blueprint.refuse.too_far", world.Paste( new Vector3( 0f, 0f, 300f ) ), "an object far from the aim point is refused" );
			check.True( BlueprintCallers.For( world.Caller ).Job is null, "no paste is queued for it" );

			// Bounds that lift the paste far up off the aim point.
			var lifted = JsonNode.Parse( text ).AsObject();
			lifted["Bounds"] = Json.ToNode( new BBox( new Vector3( -10f, -10f, -far ), new Vector3( 10f, 10f, 10f ) ) );
			check.Equal( null, world.Upload( lifted.ToJsonString(), policy.ChunkChars ), "the forged bounds upload" );
			check.Equal( "blueprint.refuse.too_far", world.Paste( new Vector3( 0f, 0f, 300f ) ), "a paste lifted out of reach by its bounds is refused" );

			// An original position far from the player.
			var moved = JsonNode.Parse( text ).AsObject();
			moved[BlueprintData.OriginKey] = Json.ToNode( new Transform( world.Base + new Vector3( 0f, 0f, far ) ) );
			check.Equal( null, world.Upload( moved.ToJsonString(), policy.ChunkChars ), "the forged origin uploads" );
			check.Equal( "blueprint.refuse.too_far", world.Paste( null, 0f, true, true ), "an original position out of reach is refused" );
			check.True( BlueprintCallers.For( world.Caller ).Job is null, "still nothing queued" );

			var originalNoPlayer = hooks.Paste( new BlueprintPasteRequest { Caller = world.Caller, AtOriginal = true } );
			check.Equal( "blueprint.refuse.unavailable", originalNoPlayer.Reason, "an original-position paste needs a player" );

			// Refused pastes read objects to check them; they are all removed at once.
			check.True( Game.ActiveScene.GetAllObjects( false ).Count( x => !x.IsDestroyed ) <= live, "nothing a refused paste read is left" );

			// The honest blueprint still pastes at its original position and near the aim point.
			check.Equal( null, world.Upload( text, policy.ChunkChars ), "the real copy uploads" );
			check.Equal( null, world.Paste( null, 0f, true, true ), "the real original position is in reach" );
			world.RunPaste();
			check.Equal( 2, world.PastedRoots().Count( x => x.IsValid() ), "it pastes both props" );

			// Area copies are centred near the player.
			var noPlayer = hooks.Copy( new BlueprintSelection { Caller = world.Caller, Point = world.Base, Area = true, AreaSize = 200f } );
			check.Equal( "blueprint.refuse.unavailable", noPlayer.Reason, "an area copy needs a player" );
			var farArea = hooks.Copy( new BlueprintSelection
			{
				Caller = world.Caller,
				Player = world.Player,
				Point = world.Player.WorldPosition + new Vector3( 0f, 0f, policy.MaxCopyDistance + 100f ),
				Area = true,
				AreaSize = 200f
			} );
			check.Equal( "blueprint.refuse.too_far", farArea.Reason, "an area copy out of reach is refused" );
			policy.MaxCopyDistance = 10f;
			check.Equal( "blueprint.refuse.too_far", world.CopyArea( Vector3.Zero, 200f, true ), "a lowered copy distance refuses the area" );
			policy.MaxCopyDistance = 8192f;
			check.Equal( null, world.CopyArea( Vector3.Zero, 200f, true ), "an area in reach copies" );

			// The total object limit counts children: two props and their link pair are four objects. The
			// copy is checked when it is made (the RPC only knows the root count), so the request is
			// taken and the refusal comes from the Copy lane; the held blueprint stays.
			policy.MaxTotalObjects = 3;
			check.Equal( null, world.Copy( a ), "a copy over the total limit is taken by the request" );
			check.Equal( "blueprint.refuse.too_many", world.LastCopyRefusal, "and refused when it is made" );
			check.Equal( "blueprint.refuse.too_many", world.Upload( text, policy.ChunkChars ), "an upload over the total limit is refused" );
			policy.MaxTotalObjects = 2000;
			check.Equal( null, world.Upload( text, policy.ChunkChars ), "it uploads under the default limit" );
			policy.MaxTotalObjects = 3;
			check.Equal( "blueprint.refuse.too_many", world.Paste( new Vector3( 0f, 0f, 300f ) ), "a paste over a lowered total limit is refused" );
			policy.MaxTotalObjects = 4;
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 300f ) ), "a paste at the total limit is allowed" );
			world.RunPaste();
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
