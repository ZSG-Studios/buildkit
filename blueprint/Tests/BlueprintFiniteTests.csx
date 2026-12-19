using System.Text.Json.Nodes;

/// <summary>
/// NaN and infinite numbers can't slip past the host's checks: a reach check that NaN would pass
/// (NaN > max is false) refuses it instead. Forged bounds or origins that aren't real numbers are not
/// blueprints, NaN object or child positions never reach the world, a NaN aim point is no target, and
/// an object scaled past the policy's MaxScale is refused.
/// </summary>
public static class BlueprintFiniteTests
{
	const string Marker = "-777.25";

	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -2 );
		var policy = BlueprintPolicy.Current();
		var hooks = BlueprintHost.Hooks();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			var text = world.LastText;
			var live = Game.ActiveScene.GetAllObjects( false ).Count( x => !x.IsDestroyed );

			// The helpers.
			check.True( BlueprintPlacement.IsFinite( Vector3.One ), "a real vector is finite" );
			check.True( !BlueprintPlacement.IsFinite( new Vector3( float.NaN, 0f, 0f ) ), "a NaN vector is not" );
			check.True( !BlueprintPlacement.IsFinite( new Vector3( 0f, float.PositiveInfinity, 0f ) ), "an infinite vector is not" );
			check.True( !BlueprintPlacement.IsFinite( new BBox( Vector3.Zero, new Vector3( 1f, 1f, float.NaN ) ) ), "a NaN box is not" );
			check.True( !BlueprintPlacement.IsFinite( new Transform( Vector3.Zero, Rotation.Identity, new Vector3( float.NaN ) ) ), "a NaN scale is not" );
			check.True( BlueprintPlacement.IsFinite( global::Transform.Zero ), "a real transform is" );

			// Forged bounds and origins that aren't numbers: not a blueprint, so not uploaded.
			foreach ( var bad in new[] { "NaN", "Infinity", "-Infinity" } )
			{
				var bounds = JsonNode.Parse( text ).AsObject();
				bounds["Bounds"] = Json.ToNode( new BBox( new Vector3( -10f, -10f, -777.25f ), new Vector3( 10f, 10f, 10f ) ) );
				var boundsText = bounds.ToJsonString();
				check.True( boundsText.Contains( Marker ), "the bounds marker is written" );
				boundsText = boundsText.Replace( Marker, bad );
				check.True( BlueprintData.Read( boundsText ) is null, bad + " bounds are not a blueprint" );
				check.Equal( "blueprint.refuse.bad_file", world.Upload( boundsText, policy.ChunkChars ), bad + " bounds are not uploaded" );

				var origin = JsonNode.Parse( text ).AsObject();
				origin[BlueprintData.OriginKey] = Json.ToNode( new Transform( new Vector3( 1f, 2f, -777.25f ) ) );
				var originText = origin.ToJsonString();
				check.True( originText.Contains( Marker ), "the origin marker is written" );
				originText = originText.Replace( Marker, bad );
				check.True( BlueprintData.Read( originText ) is null, "a " + bad + " origin is not a blueprint" );
				check.Equal( "blueprint.refuse.bad_file", world.Upload( originText, policy.ChunkChars ), "a " + bad + " origin is not uploaded" );
			}

			check.Equal( text, BlueprintCallers.For( world.Caller ).Clip?.Data?.Text, "no refused upload replaced the copied blueprint" );

			// NaN positions on a root and on a child: refused, or (if the engine reads them as zero) real.
			var rootNaN = JsonNode.Parse( text ).AsObject();
			rootNaN["Objects"][1]["Position"] = "NaN,0,0";

			var childNaN = JsonNode.Parse( text ).AsObject();
			var children = childNaN["Objects"][0]["Children"] as JsonArray;
			check.True( children is not null && children.Count > 0, "the first prop has its link child" );
			if ( children is not null && children.Count > 0 ) children[0]["Position"] = "NaN,NaN,NaN";

			var rootInfinite = JsonNode.Parse( text ).AsObject();
			rootInfinite["Objects"][0]["Position"] = "0,Infinity,0";

			var forged = new[] { rootNaN.ToJsonString(), childNaN.ToJsonString(), rootInfinite.ToJsonString() };
			var names = new[] { "a NaN root position", "a NaN child position", "an infinite root position" };
			for ( var i = 0; i < forged.Length; i++ )
			{
				var what = names[i];
				check.Equal( null, world.Upload( forged[i], policy.ChunkChars ), what + " uploads (objects are checked when pasted)" );

				var reason = world.Paste( new Vector3( 0f, 0f, 300f ) );
				if ( reason is null )
				{
					world.RunPaste();
					var roots = world.PastedRoots().Where( x => x.IsValid() ).ToList();
					check.True( roots.SelectMany( x => x.GetAllObjects( false ) ).All( x => BlueprintPlacement.IsFinite( x.WorldTransform ) ),
						what + " read as a real number pastes only real transforms" );
					foreach ( var go in roots ) go.Destroy();
					continue;
				}

				check.True( reason == "blueprint.refuse.bad_file" || reason == "blueprint.refuse.too_far", what + " is refused (" + reason + ")" );
				check.True( BlueprintCallers.For( world.Caller ).Job is not { IsDone: false }, what + " queues nothing" );
			}

			check.True( !Game.ActiveScene.GetAllObjects( false ).Any( x => !x.IsDestroyed && !BlueprintPlacement.IsFinite( x.WorldPosition ) ),
				"nothing in the scene sits at a NaN or infinite position" );

			// A NaN aim point is no target, for pastes and area copies.
			check.Equal( null, world.Upload( text, policy.ChunkChars ), "the real copy uploads" );
			check.Equal( "blueprint.refuse.no_target", world.Paste( new Vector3( float.NaN, 0f, 0f ) ), "a NaN aim point is no target" );
			check.Equal( "blueprint.refuse.no_target", world.Paste( new Vector3( 0f, float.PositiveInfinity, 0f ) ), "an infinite aim point is no target" );
			var nanArea = hooks.Copy( new BlueprintSelection
			{
				Caller = world.Caller,
				Player = world.Player,
				Point = new Vector3( float.NaN, 0f, 0f ),
				Area = true,
				AreaSize = 200f
			} );
			check.Equal( "blueprint.refuse.no_target", nanArea.Reason, "a NaN area centre is no target" );

			// The job's own checks: a NaN object makes it unfinite and infinitely far.
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 300f ) ), "an honest paste starts" );
			var job = BlueprintCallers.For( world.Caller ).Job;
			check.True( job is not null, "it is queued" );
			if ( job is not null )
			{
				check.Equal( null, job.Prepare(), "it reads" );
				check.True( job.IsFinite(), "an honest paste is finite" );
				check.True( job.MeasuredFinite && job.MeasuredFarthest < policy.MaxPasteDistance, "and measured so while it was read" );
				check.Near( 1f, job.MeasuredScale, 0.01f, "and measured unscaled" );
				check.True( job.FarthestFrom( world.Player.WorldPosition ) < policy.MaxPasteDistance, "and in reach" );
				check.Near( 1f, job.LargestScale(), 0.01f, "and unscaled" );
				check.True( float.IsPositiveInfinity( job.FarthestFrom( new Vector3( float.NaN, 0f, 0f ) ) ), "distance to a NaN point is infinite, not NaN" );

				// The engine refuses to place an object at NaN; the job's checks don't rely on that.
				var threw = false;
				try
				{
					job.Roots[0].WorldPosition = new Vector3( float.NaN, 0f, 0f );
				}
				catch ( Exception )
				{
					threw = true;
				}

				if ( !threw && float.IsNaN( job.Roots[0].WorldPosition.x ) )
				{
					check.True( !job.IsFinite(), "a NaN object makes the paste unfinite" );
					check.True( float.IsPositiveInfinity( job.FarthestFrom( world.Player.WorldPosition ) ), "and infinitely far" );
				}

				job.Cancel();
			}

			// Scale: one huge object near the player is refused; a raised MaxScale lets it through.
			var huge = JsonNode.Parse( text ).AsObject();
			huge["Objects"][0]["Scale"] = "500,500,500";
			var hugeText = huge.ToJsonString();
			check.Equal( null, world.Upload( hugeText, policy.ChunkChars ), "the scaled blueprint uploads" );
			var before = Game.ActiveScene.GetAllObjects( false ).Count( x => !x.IsDestroyed );
			check.Equal( "blueprint.refuse.too_large", world.Paste( new Vector3( 0f, 0f, 300f ) ), "an object past MaxScale is refused" );
			check.True( Game.ActiveScene.GetAllObjects( false ).Count( x => !x.IsDestroyed ) <= before, "nothing the refused paste read is left" );

			var negative = JsonNode.Parse( text ).AsObject();
			negative["Objects"][0]["Scale"] = "1,-500,1";
			check.Equal( null, world.Upload( negative.ToJsonString(), policy.ChunkChars ), "a negatively scaled blueprint uploads" );
			check.Equal( "blueprint.refuse.too_large", world.Paste( new Vector3( 0f, 0f, 300f ) ), "a large negative scale is refused too" );

			policy.MaxScale = 1000f;
			check.Equal( null, world.Upload( hugeText, policy.ChunkChars ), "it uploads again" );
			var pasted = world.PasteNow( new Vector3( 0f, 0f, 300f ) );
			check.Equal( 2, pasted.Count, "a raised MaxScale lets it paste" );
			check.True( pasted.Any( x => x.WorldScale.x > 400f ), "at its scale" );
			policy.MaxScale = 100f;

			check.True( Game.ActiveScene.GetAllObjects( false ).Count( x => !x.IsDestroyed ) >= live, "the scene is still there" );
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
