//
// Host only. Where every object of a blueprint sits, read once from its JSON when it is first pasted
// and kept with the held blueprint. A paste checks reach, scale and real numbers on it before the host
// reads (deserializes) a single object, so a paste that would be refused costs no reading at all.
//

using System.Text.Json.Nodes;

/// <summary>
/// The local transforms of a blueprint's objects and their parents, from its JSON.
/// </summary>
public sealed class BlueprintShape
{
	readonly List<Transform> locals = new();
	readonly List<int> parents = new();
	Transform[] world = new Transform[0];

	/// <summary>
	/// How many objects the blueprint holds, children included (entries that aren't objects don't count).
	/// </summary>
	public int Count => locals.Count;

	/// <summary>
	/// How many root objects the blueprint holds.
	/// </summary>
	public int Roots { get; set; }

	/// <summary>
	/// Reads the shape of <paramref name="objects"/>, a blueprint's object array.
	/// </summary>
	public static BlueprintShape Read( JsonArray objects )
	{
		var shape = new BlueprintShape();
		if ( objects is null ) return shape;

		foreach ( var entry in objects )
		{
			if ( entry is not JsonObject obj ) continue;

			shape.Roots++;
			shape.Add( obj, -1 );
		}

		return shape;
	}

	void Add( JsonObject obj, int parent )
	{
		var index = locals.Count;
		locals.Add( new Transform( ReadVector( obj["Position"], Vector3.Zero ), ReadRotation( obj["Rotation"] ), ReadVector( obj["Scale"], Vector3.One ) ) );
		parents.Add( parent );

		if ( obj["Children"] is not JsonArray children ) return;

		foreach ( var child in children )
		{
			if ( child is JsonObject childObject ) Add( childObject, index );
		}
	}

	/// <summary>
	/// Checks every object of a paste placed at <paramref name="placement"/> (roots get their own scale,
	/// as the paste reads them) against the reach from <paramref name="from"/> and the largest scale.
	/// Returns null, or the refusal: <c>bad_file</c> for a transform that isn't real numbers,
	/// <c>too_far</c>, then <c>too_large</c>. Written so a NaN fails every check.
	/// </summary>
	public string Check( Transform placement, Vector3 from, float maxDistance, float maxScale )
	{
		if ( world.Length < locals.Count ) world = new Transform[locals.Count];

		var finite = true;
		var farthest = 0f;
		var largest = 0f;
		for ( var i = 0; i < locals.Count; i++ )
		{
			var local = locals[i];
			Transform at;
			if ( parents[i] < 0 )
			{
				at = placement.ToWorld( new Transform( local.Position, local.Rotation ) );
				at.Scale = local.Scale;
			}
			else
			{
				at = world[parents[i]].ToWorld( local );
			}

			world[i] = at;
			if ( !BlueprintPlacement.IsFinite( at ) )
			{
				finite = false;
				break;
			}

			var distance = at.Position.Distance( from );
			farthest = float.IsFinite( distance ) ? Math.Max( farthest, distance ) : float.PositiveInfinity;
			largest = Math.Max( largest, Math.Max( Math.Abs( at.Scale.x ), Math.Max( Math.Abs( at.Scale.y ), Math.Abs( at.Scale.z ) ) ) );
		}

		if ( !finite ) return "blueprint.refuse.bad_file";
		if ( !(farthest <= maxDistance) ) return "blueprint.refuse.too_far";
		if ( !(largest <= maxScale) ) return "blueprint.refuse.too_large";
		return null;
	}

	/// <summary>
	/// A transform vector as the blueprint writes it ("x,y,z"), or <paramref name="fallback"/> when
	/// there is none or it doesn't read.
	/// </summary>
	public static Vector3 ReadVector( JsonNode node, Vector3 fallback )
	{
		if ( node is null ) return fallback;

		try
		{
			return Vector3.Parse( node.ToString() );
		}
		catch ( Exception )
		{
			return fallback;
		}
	}

	/// <summary>
	/// A rotation as the blueprint writes it ("x,y,z,w"), or none when there is none or it doesn't read.
	/// </summary>
	public static Rotation ReadRotation( JsonNode node )
	{
		if ( node is null ) return Rotation.Identity;

		try
		{
			return Rotation.Parse( node.ToString() );
		}
		catch ( Exception )
		{
			return Rotation.Identity;
		}
	}
}
