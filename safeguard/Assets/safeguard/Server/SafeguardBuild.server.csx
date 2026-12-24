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

	/// <summary>Whether the record matches the build, building it again from what is there if it does not. A build
	/// that has not changed is only checked: lookups run every physics step while one is held.</summary>
	public bool Keep( Scene scene, Dictionary<GameObject, SafeguardBuild> ledger )
	{
		if ( Current( scene, ledger ) ) return true;
		Rebuild( scene, ledger );
		return Current( scene, ledger );
	}

	/// <summary>Parts that left this build while it was not clear whose they now are. They stay refused.</summary>
	public readonly HashSet<GameObject> Away = new();

	/// <summary>The last rebuild left out a body that nobody is recorded as owning.</summary>
	public bool LooseBody;
	/// <summary>When the owner may be told why again.</summary>
	public double Told;

	// A separate body added under the build, or a part of one, that is not marked as the owner's. It may be
	// anyone's prop parented here, so it stays out and the build refuses.
	bool Loose( GameObject go, Dictionary<GameObject, SafeguardBuild> ledger )
	{
		for ( var part = go; part.IsValid() && part != Root; part = part.Parent )
		{
			if ( ledger.TryGetValue( part, out var held ) && held.Owner == Owner ) continue;
			if ( !part.GetComponent<Rigidbody>( true ).IsValid() && !part.GetComponent<ModelPhysics>( true ).IsValid() ) continue;
			var item = part.GetComponent<Ownable>( true );
			if ( !item.IsValid() || item.Owner != Owner ) return true;
		}
		return false;
	}

	// Objects on their way out, and players sitting on a build, are no part of it and no reason to refuse.
	public static bool Passing( GameObject go ) =>
		go.IsDestroyed || go.Tags.Has( "player" ) || go.GetComponent<Player>( true ).IsValid();

	// Welds, wires, copies, undo, loading, tools and scripts all change a build. Take in every new object that
	// is not someone else's, another build's or a loose body, and a smaller build of the same owner's. What
	// stays out makes Current refuse.
	void Rebuild( Scene scene, Dictionary<GameObject, SafeguardBuild> ledger )
	{
		if ( !Root.IsValid() || Root.IsDestroyed || Root.Root != Root ) return;
		var item = Root.GetComponent<Ownable>( true );
		if ( item.IsValid() && item.Owner == Owner ) Item = item;
		LooseBody = false;

		foreach ( var go in Members.Where( x => !x.IsValid() || x.IsDestroyed || x.Root != Root ).ToList() )
		{
			Members.Remove( go );
			if ( go.IsValid() && !go.IsDestroyed )
			{
				var top = go.Root.GetComponent<Ownable>( true );
				if ( !top.IsValid() || top.Owner != Owner )
				{
					Away.Add( go );
					continue;
				}
			}
			ledger.Remove( go );
		}

		foreach ( var go in Root.GetAllObjects( false ).ToList() )
		{
			if ( Members.Contains( go ) || Passing( go ) || !Safe( go, scene ) || LinkLeaf( go ) ) continue;
			var theirs = go.GetComponent<Ownable>( true );
			if ( theirs.IsValid() && theirs.Owner != Owner ) continue;
			if ( Loose( go, ledger ) )
			{
				LooseBody = true;
				continue;
			}
			if ( ledger.TryGetValue( go, out var other ) && other != this )
			{
				if ( other.Owner != Owner ) continue;
				other.Members.Remove( go );
				other.Away.Remove( go );
				Paid |= other.Paid;
			}
			ledger[go] = this;
			Members.Add( go );
			Away.Remove( go );
		}
	}

	/// <summary>Drop this record's parts from the ledger.</summary>
	public void Forget( Dictionary<GameObject, SafeguardBuild> ledger )
	{
		foreach ( var go in Members.Concat( Away ) )
			if ( ledger.TryGetValue( go, out var mine ) && mine == this ) ledger.Remove( go );
	}

	public bool Current( Scene scene, Dictionary<GameObject, SafeguardBuild> ledger = null )
	{
		if ( !SafeguardGrants.Online( Owner ) || Owner.Id != Session ||
			!Safe( Root, scene ) || Root.Root != Root || !Item.IsValid() ||
			Item.Owner != Owner || Root.GetComponent<Ownable>( true ) != Item ) return false;

		var count = 0;
		foreach ( var go in Root.GetAllObjects( false ) )
		{
			// Nothing passed over is Safe, so ask why only for what is not: a big copy checks every object.
			if ( !Safe( go, scene ) )
			{
				if ( Passing( go ) ) continue;
				return false;
			}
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
