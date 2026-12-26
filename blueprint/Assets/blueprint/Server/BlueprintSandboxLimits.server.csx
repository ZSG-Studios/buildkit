//
// Host only. What a refused paste holds of each kind Sandbox limits per player. Sandbox decides and its
// own line names the limit; scripts can't read the server's numbers, so none are claimed here.
//

using System.Text.Json.Nodes;

/// <summary>
/// Counts a blueprint's objects by the kinds Sandbox limits.
/// </summary>
public static class BlueprintSandboxLimits
{
	// kind, then the components that count towards it. "constraints" is a tag, and last.
	static readonly string[] kinds =
	{
		"props Prop", "thrusters ThrusterEntity", "lights PointLightEntity SpotLightEntity", "cameras CameraEntity",
		"wheels WheelEntity", "hoverballs HoverballEntity", "balloons BalloonEntity", "emitters EmitterEntity",
		"dynamite DynamiteEntity", "constraints"
	};

	/// <summary>
	/// How many of each kind <paramref name="objects"/> holds, by kind name; every kind is listed.
	/// </summary>
	public static Dictionary<string, string> Held( JsonArray objects )
	{
		var counts = new int[kinds.Length];
		foreach ( var node in objects ) Count( node as JsonObject, counts );

		var held = new Dictionary<string, string>();
		for ( var i = 0; i < kinds.Length; i++ ) held[kinds[i].Split( ' ' )[0]] = counts[i].ToString();
		return held;
	}

	static void Count( JsonObject obj, int[] counts )
	{
		if ( obj is null ) return;

		var tags = obj["Tags"]?.ToString() ?? "";
		if ( tags.Split( ',' ).Any( x => x.Trim() == "constraint" ) ) counts[kinds.Length - 1]++;

		if ( obj["Components"] is JsonArray components )
		{
			var types = components.Select( x => x?["__type"]?.ToString()?.Split( '.' ).Last() ).ToList();
			for ( var i = 0; i < kinds.Length - 1; i++ )
				if ( kinds[i].Split( ' ' ).Skip( 1 ).Any( types.Contains ) ) counts[i]++;
		}

		if ( obj["Children"] is not JsonArray children ) return;
		foreach ( var child in children ) Count( child as JsonObject, counts );
	}
}
