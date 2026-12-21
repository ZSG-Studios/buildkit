/// <summary>Local on every peer. The host alone controls the replicated ghost tag.</summary>
public sealed class SafeguardGhostView : Component
{
	readonly HashSet<ModelRenderer> tinted = new();
	readonly HashSet<ModelRenderer> visible = new();
	double nextCheck;

	public static SafeguardGhostView For( Scene scene )
	{
		if ( !scene.IsValid() || scene.IsDestroyed || scene.IsEditor || scene != Game.ActiveScene ) return null;
		var current = scene.GetAllComponents<SafeguardGhostView>().FirstOrDefault( x => x.IsValid() && !x.GameObject.IsDestroyed );
		if ( current != null ) return current;
		var go = scene.CreateObject( true );
		go.Name = "Safeguard Ghost View";
		go.Flags |= GameObjectFlags.NotNetworked | GameObjectFlags.NotSaved;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<SafeguardGhostView>();
	}

	protected override void OnStart()
	{
		SafeguardCollisionRules.Ensure( Scene );
		nextCheck = RealTime.Now + 1;
	}

	protected override void OnUpdate()
	{
		if ( RealTime.Now >= nextCheck )
		{
			SafeguardCollisionRules.Ensure( Scene );
			nextCheck = RealTime.Now + 1;
		}
		RefreshTint();
	}

	public void RefreshTint()
	{
		visible.Clear();
		var settings = SafeguardGhostSettings.Current();
		foreach ( var go in Scene.FindAllWithTag( settings.Ghost ) )
		{
			if ( !go.IsValid() || go.IsDestroyed ) continue;
			foreach ( var renderer in go.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
			{
				if ( renderer.SceneObject == null || !visible.Add( renderer ) ) continue;
				var tint = renderer.Tint;
				renderer.SceneObject.ColorTint = tint.WithAlpha( tint.a * settings.Opacity );
			}
		}
		foreach ( var renderer in tinted )
			if ( !visible.Contains( renderer ) ) Restore( renderer );
		tinted.Clear();
		foreach ( var renderer in visible ) tinted.Add( renderer );
	}

	static void Restore( ModelRenderer renderer )
	{
		if ( renderer.IsValid() && renderer.SceneObject != null ) renderer.SceneObject.ColorTint = renderer.Tint;
	}

	protected override void OnDestroy() => SafeguardMenu.Release( Scene );

	protected override void OnDisabled()
	{
		foreach ( var renderer in tinted ) Restore( renderer );
		tinted.Clear();
		visible.Clear();
	}
}
