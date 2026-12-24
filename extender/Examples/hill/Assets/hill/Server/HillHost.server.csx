using Buildkit.Extender;

public static class HillHost
{
	public static void Start( Connection caller )
	{
		if ( Rules.Check( "hill.start", caller ) != null ) return;

		var player = Player.FindForConnection( caller );
		if ( !player.IsValid() ) return;

		Remove();

		var go = new GameObject( true, "king of the hill" );
		go.WorldPosition = player.WorldPosition;

		// A flat marker, about as wide as the scoring circle.
		var marker = new GameObject( go, true, "marker" );
		marker.LocalPosition = new Vector3( 0f, 0f, 2f );
		marker.LocalScale = new Vector3( HillGame.Radius / 25f, HillGame.Radius / 25f, 0.05f );
		var renderer = marker.AddComponent<ModelRenderer>();
		renderer.Model = Model.Load( "models/dev/box.vmdl" );
		renderer.Tint = new Color( 1f, 0.8f, 0.1f, 1f );

		go.AddComponent<HillGame>();
		go.NetworkSpawn();
	}

	public static void Remove()
	{
		foreach ( var game in Game.ActiveScene.GetAllComponents<HillGame>().ToArray() )
			game.GameObject.Destroy();
	}
}
