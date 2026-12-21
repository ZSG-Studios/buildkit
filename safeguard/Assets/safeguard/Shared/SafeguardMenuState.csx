/// <summary>Local reply cache. Reset when the player joins another session or scene.</summary>
public sealed class SafeguardMenuState
{
	public int Revision { get; private set; }
	public string Reply { get; private set; } = "";
	Scene scene;
	Connection player;
	Guid id;

	internal void SyncSession()
	{
		var local = Connection.Local;
		if ( scene == Game.ActiveScene && player == local && id == (local?.Id ?? Guid.Empty) ) return;
		scene = Game.ActiveScene;
		player = local;
		id = local?.Id ?? Guid.Empty;
		Reply = "";
		Revision++;
	}

	internal void Release( Scene ending )
	{
		if ( scene == null || scene != ending ) return;
		scene = null;
		player = null;
		id = Guid.Empty;
		Accept( "" );
	}

	internal void Accept( string wire )
	{
		Reply = wire;
		Revision++;
	}
}
