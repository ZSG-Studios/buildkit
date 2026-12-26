//
// Host only. What a copy may not take, and what it must not point at. Sandbox's toolgun asks an object's own
// listeners (IToolgunEvent) before anyone may select it, so any protection addon answers there; a copy asks
// the same of every root it takes. What it leaves out keeps no joint, link or wire in the copy.
//

using System.Text.Json.Nodes;

/// <summary>
/// Roots a copy leaves out, and the references to them.
/// </summary>
public static class BlueprintLeftOut
{
	/// <summary>
	/// Sandbox's own question for a toolgun selection (ToolMode.AllowsSelection, which is internal).
	/// </summary>
	public static bool Selectable( GameObject target, Connection caller )
	{
		var e = new IToolgunEvent.SelectEvent { User = caller };
		target.Root.RunEvent<IToolgunEvent>( listener => listener.OnToolgunSelect( e ) );
		return !e.Cancelled;
	}

	/// <summary>
	/// The id of every object under <paramref name="roots"/>, the roots included.
	/// </summary>
	public static HashSet<Guid> Ids( List<GameObject> roots )
	{
		var ids = new HashSet<Guid>();
		foreach ( var root in roots )
		{
			if ( !root.IsValid() ) continue;
			ids.Add( root.Id );
			foreach ( var child in root.GetAllObjects( false ) ) ids.Add( child.Id );
		}

		return ids;
	}

	/// <summary>
	/// Every object of <paramref name="scene"/> by id, disabled ones too. Scripts can't ask the scene's directory,
	/// so a copy lists them once.
	/// </summary>
	public static Dictionary<Guid, GameObject> SceneObjects( Scene scene )
	{
		var all = new Dictionary<Guid, GameObject>();
		foreach ( var go in scene.GetAllObjects( false ) ) all[go.Id] = go;
		return all;
	}

	/// <summary>
	/// Removes from serialized <paramref name="objects"/> every joint, filter, link and wire that reaches an
	/// object of <paramref name="scene"/> (from <see cref="SceneObjects"/>) outside <paramref name="inside"/>, and clears any other reference to
	/// one. The world is not left out: a weld to the map stays. True when a weld, rope, wire or link was cut,
	/// which the copier should hear about.
	/// </summary>
	public static bool Prune( JsonArray objects, HashSet<Guid> inside, Dictionary<Guid, GameObject> scene, HashSet<GameObject> targets = null )
	{
		var cut = false;
		foreach ( var node in objects )
		{
			if ( node is not JsonObject obj ) continue;
			if ( obj["Children"] is JsonArray children ) cut |= Prune( children, inside, scene, targets );
			if ( obj["Components"] is not JsonArray components ) continue;

			for ( var i = components.Count - 1; i >= 0; i-- )
			{
				if ( components[i] is not JsonObject component ) continue;
				var type = component["__type"]?.ToString() ?? "";

				foreach ( var key in new[] { "Wires", "Paths" } )
				{
					if ( component[key] is not JsonArray wires ) continue;
					for ( var w = wires.Count - 1; w >= 0; w-- )
						if ( wires[w] is JsonObject wire && Outside( wire["Source"], inside, scene, targets ) )
						{
							wires.RemoveAt( w );
							cut = true;
						}
				}

				var joins = type.EndsWith( "Joint" ) || type.EndsWith( "PhysicsFilter" ) || type.EndsWith( "ManualLink" );
				if ( !Clear( component, inside, scene, targets ) ) continue;
				if ( joins )
				{
					components.RemoveAt( i );
					cut = true;
				}
				else cut |= component["CircuitFormat"] is not null;
			}
		}

		return cut;
	}

	// Nulls every outside reference in the node, however deep. True when there was one.
	static bool Clear( JsonNode node, HashSet<Guid> inside, Dictionary<Guid, GameObject> scene, HashSet<GameObject> targets )
	{
		var found = false;
		if ( node is JsonArray array )
		{
			for ( var i = 0; i < array.Count; i++ )
			{
				if ( Outside( array[i], inside, scene, targets ) ) { array[i] = null; found = true; }
				else if ( array[i] is not null ) found |= Clear( array[i], inside, scene, targets );
			}
		}
		else if ( node is JsonObject obj )
		{
			foreach ( var key in obj.Select( x => x.Key ).ToList() )
			{
				if ( Outside( obj[key], inside, scene, targets ) ) { obj[key] = null; found = true; }
				else if ( obj[key] is not null ) found |= Clear( obj[key], inside, scene, targets );
			}
		}

		return found;
	}

	// An engine reference to an object ("gameobject" or "component") the copy does not hold.
	static bool Outside( JsonNode node, HashSet<Guid> inside, Dictionary<Guid, GameObject> scene, HashSet<GameObject> targets )
	{
		if ( node is not JsonObject obj || obj["_type"]?.ToString() is not ("gameobject" or "component") ) return false;
		if ( BlueprintSanitizer.ReadGuid( obj["go"] ) is not { } text || !Guid.TryParse( text, out var id ) || inside.Contains( id ) ) return false;
		if ( !scene.TryGetValue( id, out var target ) || !target.IsValid() || ToolMode.IsWorldObject( target ) ) return false;
		targets?.Add( target.Root );
		return true;
	}
}
