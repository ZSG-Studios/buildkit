using System.Text.Json.Nodes;

/// <summary>
/// Limits on what a blueprint costs the host: copies wait for the policy's CopyCooldown (a copy the
/// host refuses before doing any work doesn't start it), a blueprint naming more cloud packages than
/// MaxPackages is refused before the host installs any, and a paste rechecks the object limits in
/// case they tightened after the copy.
/// </summary>
public static class BlueprintCopyLimitsTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var world = new BlueprintTestWorld( -4 );
		var policy = BlueprintPolicy.Current();
		var hooks = BlueprintHost.Hooks();
		try
		{
			var a = world.Prop( Vector3.Zero );
			var b = world.Prop( new Vector3( 60f, 0f, 0f ) );
			world.Link( a, b );
			var session = BlueprintCallers.For( world.Caller );

			// Copy cooldown
			policy.CopyCooldown = 1000f;
			check.Equal( null, world.Copy( a ), "the first copy is made" );
			var held = world.LastText;
			check.Equal( "blueprint.refuse.copy_cooldown", world.Copy( a ), "a second copy within the cooldown is refused" );
			check.Equal( "blueprint.refuse.copy_cooldown", world.CopyArea( Vector3.Zero, 200f, false ), "so is an area copy" );
			check.Equal( held, session.Clip?.Data?.Text, "the first copy stays held" );

			session.LastCopy = -1e9;
			check.Equal( "blueprint.refuse.no_target", world.Copy( null ), "a copy of nothing is refused" );
			var nan = hooks.Copy( new BlueprintSelection { Caller = world.Caller, Target = a, Point = new Vector3( float.NaN ) } );
			check.Equal( "blueprint.refuse.no_target", nan.Reason, "a copy at no real point is refused" );
			check.Equal( null, world.Copy( a ), "copies refused before any work don't start the cooldown" );

			policy.CopyCooldown = 0f;
			check.Equal( null, world.Copy( a ), "with no cooldown copies follow each other" );
			check.Equal( null, world.Copy( a ), "again" );

			// Packages
			var text = world.LastText;
			var named = JsonNode.Parse( text ).AsObject();
			named["Packages"] = JsonNode.Parse( "[\"buildkit.test_one\",\"buildkit.test_two\",\"buildkit.test_three\"]" );
			var namedText = named.ToJsonString();
			check.Equal( 3, BlueprintData.Read( namedText )?.Packages.Count ?? 0, "the test blueprint names three packages" );

			policy.MaxPackages = 2;
			check.Equal( "blueprint.refuse.too_many_packages", world.Upload( namedText, policy.ChunkChars ), "an upload naming more packages than the limit is refused" );
			check.Equal( text, session.Clip?.Data?.Text, "and doesn't replace the held blueprint" );

			policy.MaxPackages = 0;
			check.Equal( "blueprint.refuse.too_many_packages", world.Upload( namedText, policy.ChunkChars ), "with no packages allowed it is refused too" );
			check.Equal( null, world.Copy( a ), "a blueprint naming no packages copies with none allowed" );
			check.Equal( null, world.Upload( world.LastText, policy.ChunkChars ), "and uploads" );
			check.True( world.PasteNow( new Vector3( 0f, 0f, 300f ) ).Count == 2, "and pastes" );
			policy.MaxPackages = 100;

			// A paste rechecks the object limits.
			check.Equal( null, world.Copy( a ), "the contraption copies under the default limits" );
			var total = BlueprintData.Read( world.LastText ).TotalObjects;
			policy.MaxTotalObjects = total - 1;
			check.Equal( "blueprint.refuse.too_many", world.Paste( new Vector3( 0f, 0f, 600f ) ), "a paste over a total limit lowered since the copy is refused" );
			policy.MaxTotalObjects = 2000;
			policy.MaxObjects = 1;
			check.Equal( "blueprint.refuse.too_many", world.Paste( new Vector3( 0f, 0f, 600f ) ), "a paste over a root limit lowered since the copy is refused" );
			policy.MaxObjects = 500;
			check.Equal( null, world.Paste( new Vector3( 0f, 0f, 600f ) ), "it pastes once the limits allow it again" );
			world.RunPaste();
		}
		finally
		{
			world.Clean();
		}

		return check.Result();
	}
}
