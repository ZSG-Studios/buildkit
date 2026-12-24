/// <summary>
/// A prop's Surface look. The host writes <see cref="Look"/>; every machine renders it for itself.
/// It is a saved property, so duplicates and blueprints carry it.
/// </summary>
public sealed class SurfaceState : Component
{
	/// <summary>The <see cref="SurfaceDocument"/> text, "" for the original look.</summary>
	[Property, Sync( SyncFlags.FromHost )]
	public string Look { get; set; } = "";

	readonly SurfaceApplier applier = new();

	/// <summary>A look shown only on this machine while the player aims, or null.</summary>
	public string Preview { get; set; }

	/// <summary>Host: whether <see cref="Look"/> was written or checked here. Not saved, so every copy is checked.</summary>
	public bool Admitted { get; set; }

	/// <summary>The material this machine shows on a slot, or null for the renderer's own.</summary>
	public Material Shown( ModelRenderer renderer, int slot ) => applier.Shown( renderer, slot );

	/// <summary>How many material slots this machine has overridden.</summary>
	public int Applied => applier.Count;

	protected override void OnStart() => Refresh();

	protected override void OnUpdate() => Refresh();

	/// <summary>Bring this machine up to date now.</summary>
	public void Refresh()
	{
		// The host never draws, and so never passes on, a look it has not checked.
		if ( !Admitted && Networking.IsHost ) SurfaceHost.Hooks().Arrived( this );
		applier.Show( GameObject, Preview ?? Look );
	}

	protected override void OnDisabled() => applier.Restore();
}
