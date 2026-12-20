//
// Host only. Read transforms from each copy slice or on the first paste of an upload.
// A paste checks reach, scale and real numbers on them before the host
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
	bool flat = true;
	Vector3 extent;
	float largestRoot;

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
		shape.Append( objects, 0 );
		return shape;
	}

	// Preserve absolute parent indices across slices. Discard this cache on overflow
	// and leave refusal to the normal groups walk, which uses the current policy.
	internal bool Append( JsonArray objects, int rootCap )
	{
		if ( objects is null ) return true;

		foreach ( var entry in objects )
		{
			if ( entry is not JsonObject obj ) continue;

			Roots++;
			var start = locals.Count;
			if ( !Add( obj, -1, start, rootCap ) ) return false;
		}

		return true;
	}

	bool Add( JsonObject obj, int parent, int start, int rootCap )
	{
		var index = locals.Count;
		if ( rootCap > 0 && index - start >= rootCap ) return false;
		locals.Add( new Transform( ReadVector( obj["Position"], Vector3.Zero ), ReadRotation( obj["Rotation"] ), ReadVector( obj["Scale"], Vector3.One ) ) );
		parents.Add( parent );

		// Accumulate bounds during serialization. Keep the exact walk for nested objects,
		// malformed rotations and transforms that might overflow arithmetic.
		var local = locals[index];
		var r = local.Rotation;
		if ( parent >= 0 || !BlueprintPlacement.IsFinite( local )
			|| Math.Abs( r.x ) > 1 || Math.Abs( r.y ) > 1 || Math.Abs( r.z ) > 1 || Math.Abs( r.w ) > 1 )
			flat = false;
		if ( flat )
		{
			extent = new Vector3( Math.Max( extent.x, Math.Abs( local.Position.x ) ),
				Math.Max( extent.y, Math.Abs( local.Position.y ) ), Math.Max( extent.z, Math.Abs( local.Position.z ) ) );
			largestRoot = Math.Max( largestRoot, Math.Max( Math.Abs( local.Scale.x ),
				Math.Max( Math.Abs( local.Scale.y ), Math.Abs( local.Scale.z ) ) ) );
		}

		if ( obj["Children"] is not JsonArray children ) return true;

		foreach ( var child in children )
		{
			if ( child is JsonObject childObject && !Add( childObject, index, start, rootCap ) ) return false;
		}

		return true;
	}

	/// <summary>
	/// Checks every object of a paste placed at <paramref name="placement"/> (roots get their own scale,
	/// as the paste reads them) against the reach from <paramref name="from"/> and the largest scale.
	/// Returns null, or the refusal: <c>bad_file</c> for a transform that isn't real numbers,
	/// <c>too_far</c>, then <c>too_large</c>. Written so a NaN fails every check.
	/// </summary>
	public string Check( Transform placement, Vector3 from, float maxDistance, float maxScale )
	{
		// For a pure translation, the farthest corner bounds every root. Only use
		// the shortcut to accept. The exact walk decides all borderline cases.
		var rotation = placement.Rotation;
		if ( flat && largestRoot <= maxScale && rotation.x == 0 && rotation.y == 0 && rotation.z == 0 && rotation.w == 1
			&& placement.Scale.x == 1 && placement.Scale.y == 1 && placement.Scale.z == 1
			&& BlueprintPlacement.IsFinite( placement ) && BlueprintPlacement.IsFinite( from ) && float.IsFinite( maxDistance ) )
		{
			var a = placement.Position - extent - from;
			var b = placement.Position + extent - from;
			var corner = new Vector3( Math.Max( Math.Abs( a.x ), Math.Abs( b.x ) ),
				Math.Max( Math.Abs( a.y ), Math.Abs( b.y ) ), Math.Max( Math.Abs( a.z ), Math.Abs( b.z ) ) );
			if ( corner.Length < maxDistance ) return null;
		}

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
