/// <summary>
/// Puts a <see cref="SurfaceDocument"/> on one prop on this machine, and takes it off again. It writes
/// only to the renderers' scene objects, which are never saved or networked: every machine renders
/// the look for itself from the synced text.
/// </summary>
/// <remarks>
/// Scripts can't reach <c>ModelRenderer.Materials</c>, so a slot is picked by a marker attribute on
/// the model's own material there. Slots that share one material therefore share its settings.
/// </remarks>
public sealed class SurfaceApplier
{
	/// <summary>The material attribute that marks a model material for a per-slot override.</summary>
	public const string Marker = "surface_slot";

	readonly List<SurfaceWorn> applied = new();
	GameObject root;
	string text = "";
	string surface = "";
	string originalSurface = "";

	/// <summary>The document text now applied.</summary>
	public string Text => text;

	/// <summary>How many material slots wear something of Surface's.</summary>
	public int Count
	{
		get
		{
			var count = 0;
			foreach ( var surfaced in applied ) count += surfaced.Shown.Count;
			return count;
		}
	}

	/// <summary>The material Surface shows on a slot of <paramref name="renderer"/>, or null.</summary>
	public Material Shown( ModelRenderer renderer, int slot )
	{
		foreach ( var surfaced in applied )
			if ( surfaced.Renderer == renderer ) return surfaced.Shown.TryGetValue( slot, out var material ) ? material : null;
		return null;
	}

	/// <summary>Apply <paramref name="next"/> to <paramref name="target"/>; "" removes everything.</summary>
	public void Show( GameObject target, string next )
	{
		next ??= "";
		if ( target == root && next == text )
		{
			Keep();
			return;
		}

		Restore();
		root = target;
		text = next;
		if ( !root.IsValid() || next == "" ) return;

		var document = SurfaceDocument.Read( next );
		foreach ( var renderer in SurfaceTargets.Renderers( root ) )
			Build( renderer, document );
		Keep();

		if ( document.Surface != "" )
		{
			surface = document.Surface;
			originalSurface = document.OriginalSurface;
			SetSurface( surface );
		}
	}

	/// <summary>Put back what was there before.</summary>
	public void Restore()
	{
		foreach ( var surfaced in applied )
		{
			var drawn = surfaced.Drawn;
			if ( drawn.IsValid() )
			{
				if ( surfaced.Whole is not null ) drawn.SetMaterialOverride( surfaced.Renderer.IsValid() ? surfaced.Renderer.MaterialOverride : null );
				foreach ( var mark in surfaced.Marks.Keys ) drawn.SetMaterialOverride( null, Marker, mark );
			}
			foreach ( var material in surfaced.Held ) SurfaceCache.Give( material );
		}
		applied.Clear();

		if ( surface != "" ) SetSurface( originalSurface );
		surface = "";
		originalSurface = "";
		text = "";
		root = null;
	}

	// A renderer makes a new scene object when it is switched off and on, and writes its own whole
	// override back whenever one of its settings changes.
	void Keep()
	{
		foreach ( var surfaced in applied )
		{
			var renderer = surfaced.Renderer;
			if ( !renderer.IsValid() ) continue;

			var drawn = renderer.SceneObject;
			if ( !drawn.IsValid() ) continue;

			// Setting the same whole override again does nothing.
			if ( surfaced.Whole is not null ) drawn.SetMaterialOverride( surfaced.Whole );
			if ( drawn == surfaced.Drawn ) continue;

			surfaced.Drawn = drawn;
			if ( surfaced.Marks.Count > 0 ) drawn.SetMaterialOverride( null );
			foreach ( var mark in surfaced.Marks ) drawn.SetMaterialOverride( mark.Value, Marker, mark.Key );
		}
	}

	void Build( ModelRenderer renderer, SurfaceDocument document )
	{
		if ( !renderer.Model.IsValid() ) return;
		var materials = renderer.Model.Materials;
		var surfaced = new SurfaceWorn { Renderer = renderer };
		var whole = renderer.MaterialOverride;
		var changed = false;
		var same = true;
		Material first = null;

		for ( var slot = 0; slot < materials.Length; slot++ )
		{
			var settings = document.For( slot );
			var material = whole ?? materials[slot];
			if ( !settings.IsNeutral() )
			{
				var source = settings.Material == "" ? material : SurfaceMaterials.Get( settings.Material, Reload );
				var ours = source is null ? null : settings.Changes() ? SurfaceCache.Take( source, settings ) : source;
				if ( ours is not null )
				{
					surfaced.Held.Add( ours );
					surfaced.Shown[slot] = ours;
					material = ours;
					changed = true;
				}
			}

			if ( slot == 0 ) first = material;
			else if ( material != first ) same = false;
		}

		if ( !changed ) return;

		if ( same ) surfaced.Whole = first;
		else
		{
			for ( var slot = 0; slot < materials.Length; slot++ )
			{
				var original = materials[slot];
				if ( original is null ) continue;

				// Under a whole override every slot needs an entry, because the whole one has to come off.
				var material = surfaced.Shown.TryGetValue( slot, out var ours ) ? ours : whole;
				if ( material is null ) continue;

				var mark = SurfaceCache.Id( original );
				original.Attributes.Set( Marker, mark );
				surfaced.Marks[mark] = material;
			}
		}

		applied.Add( surfaced );
	}

	// A cloud material arrived: apply again.
	void Reload()
	{
		if ( !root.IsValid() ) return;
		var target = root;
		var next = text;
		Restore();
		Show( target, next );
	}

	void SetSurface( string path )
	{
		if ( !root.IsValid() ) return;
		var found = path == "" ? null : GameResource.Load<Surface>( path );
		foreach ( var collider in root.GetComponentsInChildren<Collider>() )
			collider.Surface = found;
	}
}

/// <summary>What Surface has put on one renderer.</summary>
public sealed class SurfaceWorn
{
	public ModelRenderer Renderer { get; set; }

	/// <summary>The scene object last written to.</summary>
	public SceneObject Drawn { get; set; }

	/// <summary>The one material for every slot, or null when slots differ.</summary>
	public Material Whole { get; set; }

	readonly Dictionary<int, Material> marks = new();
	readonly Dictionary<int, Material> shown = new();
	readonly List<Material> held = new();

	/// <summary>Materials by marker value, when slots differ.</summary>
	public Dictionary<int, Material> Marks => marks;

	/// <summary>Surface's material by slot.</summary>
	public Dictionary<int, Material> Shown => shown;

	/// <summary>One entry per use taken from the cache.</summary>
	public List<Material> Held => held;
}
