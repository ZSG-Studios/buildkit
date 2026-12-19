//
// Host only. The ids of every object and component in a scene, gathered at most once per runner tick
// and shared by every paste read in that tick, and only when a paste holds a reference it can't
// resolve within itself. Scripts can't look an id up in the scene's directory, so this replaces a walk
// over the whole scene per paste with at most one per tick. An object made later in the same tick is
// missed, but no blueprint can know its id yet: clients learn it when the tick's changes go out.
//

/// <summary>
/// One tick's snapshot of a scene's object and component ids, gathered on first use.
/// </summary>
public sealed class BlueprintSceneIds
{
	readonly Scene scene;
	HashSet<string> ids;

	public BlueprintSceneIds( Scene scene )
	{
		this.scene = scene;
	}

	/// <summary>
	/// How many times the scene was walked (0 or 1): tests use it to check the walk is shared.
	/// </summary>
	public int Walks { get; private set; }

	/// <summary>
	/// True when an object or component with <paramref name="id"/> (lower case) lives in the scene.
	/// </summary>
	public bool Contains( string id )
	{
		if ( ids is null ) Gather();
		return ids.Contains( id );
	}

	void Gather()
	{
		ids = new HashSet<string>();
		Walks++;
		if ( !scene.IsValid() ) return;

		foreach ( var go in scene.GetAllObjects( false ) )
		{
			ids.Add( go.Id.ToString() );
			foreach ( var component in go.Components.GetAll() ) ids.Add( component.Id.ToString() );
		}
	}
}
