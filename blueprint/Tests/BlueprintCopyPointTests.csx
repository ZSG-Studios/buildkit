/// <summary>
/// The aim point of every copy, connected or area, becomes the blueprint's origin, so the host refuses
/// one that isn't a real place (NaN or infinite) before selecting anything, and keeps the blueprint
/// held before. A view yaw that isn't a number copies facing forward.
/// </summary>
public static class BlueprintCopyPointTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -5 );
		var hooks = BlueprintHost.Hooks();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			check.Equal( null, world.Copy( a ), "the contraption copies" );
			var held = world.LastText;

			var bad = new[]
			{
				new Vector3( float.NaN, 0f, 0f ),
				new Vector3( 0f, float.PositiveInfinity, 0f ),
				new Vector3( 0f, 0f, float.NegativeInfinity )
			};

			foreach ( var point in bad )
			{
				var connected = hooks.Copy( new BlueprintSelection { Caller = world.Caller, Player = world.Player, Target = a, Point = point } );
				check.Equal( "blueprint.refuse.no_target", connected.Reason, $"a connected copy aimed at {point} is refused" );
				check.True( connected.Text is null, "and sends nothing back" );

				var area = hooks.Copy( new BlueprintSelection { Caller = world.Caller, Player = world.Player, Point = point, Area = true, AreaSize = 200f } );
				check.Equal( "blueprint.refuse.no_target", area.Reason, $"an area copy centred on {point} is refused" );
			}

			check.Equal( held, BlueprintCallers.For( world.Caller ).Clip?.Data?.Text, "refused copies keep the blueprint held before" );

			// A yaw that isn't a number turns nothing: the origin faces forward.
			foreach ( var yaw in new[] { float.NaN, float.PositiveInfinity } )
			{
				check.Equal( null, world.Copy( a, yaw ), $"a copy with a yaw of {yaw} is made" );
				var origin = BlueprintData.Read( world.LastText )?.Origin;
				check.True( origin is not null, "it has an origin" );
				if ( origin is { } at )
				{
					check.True( BlueprintPlacement.IsFinite( at ), "a real one" );
					check.Near( 0f, at.Rotation.Angles().yaw, 0.01f, "facing forward" );
					check.Near( a.WorldPosition, at.Position, 0.01f, "at the aim point" );
				}
			}
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
