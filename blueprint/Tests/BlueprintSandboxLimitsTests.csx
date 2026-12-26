using System.Text.Json.Nodes;

/// <summary>
/// A paste that was stopped says what the build holds of each kind Sandbox limits, children and
/// constraint tags included.
/// </summary>
public static class BlueprintSandboxLimitsTests
{
	public static string Run()
	{
		var check = new BlueprintCheck();
		var objects = new JsonArray();
		for ( var i = 0; i < 11; i++ ) objects.Add( (JsonNode)Holding( "PointLightEntity" ) );
		var parent = Holding( "Sandbox.Prop" );
		parent["Children"] = new JsonArray( Holding( "ThrusterEntity" ), new JsonObject { ["Tags"] = "constraint" } );
		objects.Add( (JsonNode)parent );

		var held = BlueprintSandboxLimits.Held( objects );
		check.Equal( "11", held["lights"], "lights" );
		check.Equal( "1", held["props"], "props" );
		check.Equal( "1", held["thrusters"], "a child thruster" );
		check.Equal( "1", held["constraints"], "a constraint" );
		check.Equal( "0", held["cameras"], "none is said as none" );
		return check.Result();
	}

	static JsonObject Holding( string type ) => new() { ["Components"] = new JsonArray( new JsonObject { ["__type"] = type } ) };
}
