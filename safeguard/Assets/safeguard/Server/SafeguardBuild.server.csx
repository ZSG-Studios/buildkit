/// <summary>Host-created record. Never serialized into a duplication or inferred from network control.</summary>
public sealed class SafeguardBuild
{
	public GameObject Root;
	public Connection Owner;
	public Guid Session;
	public Ownable Item;
	public bool Paid;
	public SafeguardGrants Shares;
	public readonly HashSet<GameObject> Members = new();

	public static bool Safe( GameObject go, Scene scene ) =>
		go.IsValid() && !go.IsDestroyed && go.Scene == scene && go != scene &&
		!go.Tags.Has( "world" ) && !go.Tags.Has( "player" ) &&
		!go.GetComponent<Player>( true ).IsValid() && !go.GetComponent<Terrain>( true ).IsValid() &&
		!go.GetComponent<MapInstance>( true ).IsValid();

	/// <summary>Host-only link leaves are metadata. They never become editable members.</summary>
	public bool LinkLeaf( GameObject go )
	{
		if ( go == Root || go.Root != Root || go.Children.Count != 0 ||
			go.NetworkMode != NetworkMode.Never || (go.Flags & GameObjectFlags.NotNetworked) == 0 ) return false;
		bool link = false;
		bool owner = false;
		foreach ( var part in go.Components.GetAll( FindMode.EverythingInSelf ) )
		{
			if ( part is ManualLink && !link ) link = true;
			else if ( part is Ownable item && !owner && item.Owner == Owner ) owner = true;
			else return false;
		}
		return link;
	}

	public bool Current( Scene scene, Dictionary<GameObject, SafeguardBuild> ledger = null )
	{
		if ( !SafeguardGrants.Online( Owner ) || Owner.Id != Session ||
			!Safe( Root, scene ) || Root.Root != Root || !Item.IsValid() ||
			Item.Owner != Owner || Root.GetComponent<Ownable>( true ) != Item ) return false;

		var count = 0;
		foreach ( var go in Root.GetAllObjects( false ) )
		{
			if ( !Safe( go, scene ) ) return false;
			if ( !Members.Contains( go ) )
			{
				if ( ledger == null || ledger.ContainsKey( go ) || !LinkLeaf( go ) ) return false;
				continue;
			}
			var item = go.GetComponent<Ownable>( true );
			if ( item.IsValid() && item.Owner != Owner ) return false;
			count++;
		}
		return count == Members.Count;
	}
}
