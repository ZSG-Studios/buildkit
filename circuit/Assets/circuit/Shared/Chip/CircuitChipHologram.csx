/// <summary>
/// The look of a chip's hologram, synced from the host: which model it shows and its colour. The
/// host sets these (and the renderer) when the hologram is made and whenever the chip changes
/// them; every machine applies them to the hologram's ModelRenderer, so clients that were
/// connected all along and players who join later see the same model and colour.
/// </summary>
[Hide]
public sealed class CircuitChipHologram : Component
{
	string appliedModel;
	Color appliedTint;
	bool applied;

	/// <summary>
	/// The model: "cube", "sphere", "plane" or a model path the host allowed.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string ModelName { get; set; } = "cube";

	/// <summary>
	/// The colour, alpha included.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public Color Tint { get; set; } = Color.White;

	/// <summary>
	/// The model a name stands for on this machine: the built-in shapes, else a loaded model path
	/// (null when it can't be loaded here).
	/// </summary>
	public static Model Resolve( string name )
	{
		switch ( name ?? "" )
		{
			case "":
			case "cube": return Model.Cube;
			case "sphere": return Model.Sphere;
			case "plane": return Model.Plane;
		}

		var model = Model.Load( name );
		return model is null || model.IsError ? null : model;
	}

	/// <summary>
	/// Puts <see cref="ModelName"/> and <see cref="Tint"/> on the renderer when they changed.
	/// </summary>
	public void Apply()
	{
		if ( applied && appliedModel == ModelName && appliedTint == Tint ) return;

		var renderer = GameObject.Components.Get<ModelRenderer>( FindMode.EverythingInSelf );
		if ( renderer is null ) return;

		if ( !applied || appliedModel != ModelName )
		{
			var model = Resolve( ModelName );
			if ( model is not null && renderer.Model != model ) renderer.Model = model;
		}

		if ( renderer.Tint != Tint ) renderer.Tint = Tint;
		appliedModel = ModelName;
		appliedTint = Tint;
		applied = true;
	}

	protected override void OnUpdate()
	{
		if ( !Networking.IsHost ) Apply();
	}
}
