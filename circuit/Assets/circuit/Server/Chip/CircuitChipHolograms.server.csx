//
// Host only. Part of the Chip runtime.
//

/// <summary>
/// One chip's holograms: model-only objects (no collision, never saved) the program creates by
/// index, moves, scales, colours and parents. Capped per chip, per player and per tick by the
/// policy; positions are kept within MaxHologramDistance of the chip and scales within
/// MaxHologramScale. Model paths are checked like sound paths, and loading models the chip hasn't
/// used before is limited per tick, per chip (HologramModelLoadsPerTick) and for all of a player's chips together (HologramModelLoadsPerPlayerPerTick). They are removed with the chip,
/// when it halts, or when it gets a new program.
/// </summary>
public sealed class CircuitChipHolograms
{
	readonly CircuitChipComponent chip;
	readonly CircuitChipPolicy policy;
	readonly Dictionary<int, GameObject> holograms = new();
	readonly Dictionary<string, Model> models = new( StringComparer.OrdinalIgnoreCase );
	int createdThisTick;
	int loadsThisTick;

	/// <summary>
	/// The holograms of <paramref name="chip"/>, under <paramref name="policy"/>.
	/// </summary>
	public CircuitChipHolograms( CircuitChipComponent chip, CircuitChipPolicy policy )
	{
		this.chip = chip;
		this.policy = policy;
	}

	/// <summary>
	/// The player who owns the chip (and its holograms).
	/// </summary>
	public Connection Owner => chip.IsValid() ? CircuitChipSystem.OwnerOf( chip.GameObject ) : null;

	/// <summary>
	/// How many holograms the chip has.
	/// </summary>
	public int Count => holograms.Values.Count( x => x.IsValid() );

	/// <summary>
	/// The hologram objects, for tests and diagnostics.
	/// </summary>
	public IEnumerable<GameObject> Objects => holograms.Values.Where( x => x.IsValid() );

	/// <summary>
	/// Starts a new tick's creation allowance and forgets removed holograms.
	/// </summary>
	public void BeginTick()
	{
		createdThisTick = 0;
		loadsThisTick = 0;
		foreach ( var index in holograms.Where( x => !x.Value.IsValid() ).Select( x => x.Key ).ToList() ) holograms.Remove( index );
	}

	/// <summary>
	/// Why another hologram can't be created now, or null when it can.
	/// </summary>
	public string CantCreate()
	{
		if ( Count >= policy.MaxHologramsPerChip ) return "chip";
		if ( CircuitChipSystem.HologramsOf( Owner ) >= policy.MaxHologramsPerPlayer ) return "player";
		if ( createdThisTick >= policy.HologramCreatesPerTick ) return "tick";
		return null;
	}

	/// <summary>
	/// How many more holograms the chip could have now, counting every cap but the per-tick one.
	/// </summary>
	public int Remaining()
	{
		var byChip = policy.MaxHologramsPerChip - Count;
		var byPlayer = policy.MaxHologramsPerPlayer - CircuitChipSystem.HologramsOf( Owner );
		return Math.Max( 0, Math.Min( byChip, byPlayer ) );
	}

	/// <summary>
	/// The hologram at <paramref name="index"/>, or null.
	/// </summary>
	public GameObject Get( double index )
	{
		var key = Key( index );
		return key is not null && holograms.TryGetValue( key.Value, out var go ) && go.IsValid() ? go : null;
	}

	/// <summary>
	/// Creates (or re-creates) the hologram at <paramref name="index"/>. Returns it, or null when
	/// a cap or a bad value refused it.
	/// </summary>
	public GameObject Create( double index, Vector3 position, Vector3 scale, Angles angles, Color color, string model )
	{
		var key = Key( index );
		if ( key is null ) return null;

		var existing = Get( index );
		if ( existing is null && CantCreate() is not null ) return null;

		var loaded = LoadModel( model );
		if ( loaded is null ) return null;

		if ( existing is null )
		{
			existing = new GameObject( true, "circuit_chip_hologram" );
			existing.Flags |= GameObjectFlags.NotSaved;
			existing.AddComponent<ModelRenderer>();
			var owner = Owner;
			if ( owner is not null ) Ownable.Set( existing, owner );
			existing.WorldTransform = new Transform( chip.WorldPosition );
			existing.NetworkSpawn();
			holograms[key.Value] = existing;
			createdThisTick++;
		}

		var renderer = existing.GetComponent<ModelRenderer>();
		renderer.Model = loaded;
		renderer.Tint = color;
		SetPosition( existing, position );
		SetAngles( existing, angles );
		SetScale( existing, scale );
		return existing;
	}

	/// <summary>
	/// Moves a hologram, kept within reach of the chip. Non-finite positions are ignored.
	/// </summary>
	public void SetPosition( GameObject hologram, Vector3 position )
	{
		if ( !hologram.IsValid() || !CircuitChipEntityLib.IsFinite( position ) ) return;

		var center = chip.WorldPosition;
		var reach = policy.MaxHologramDistance;
		if ( position.Distance( center ) > reach ) position = center + (position - center).Normal * reach;

		hologram.WorldPosition = position;
	}

	/// <summary>
	/// Turns a hologram. Non-finite angles are ignored.
	/// </summary>
	public void SetAngles( GameObject hologram, Angles angles )
	{
		if ( !hologram.IsValid() || !float.IsFinite( angles.pitch ) || !float.IsFinite( angles.yaw ) || !float.IsFinite( angles.roll ) ) return;
		hologram.WorldRotation = angles.ToRotation();
	}

	/// <summary>
	/// Scales a hologram, each axis kept within ±MaxHologramScale. Non-finite scales are ignored.
	/// </summary>
	public void SetScale( GameObject hologram, Vector3 scale )
	{
		if ( !hologram.IsValid() || !CircuitChipEntityLib.IsFinite( scale ) ) return;

		var max = policy.MaxHologramScale;
		hologram.WorldScale = new Vector3( Math.Clamp( scale.x, -max, max ), Math.Clamp( scale.y, -max, max ), Math.Clamp( scale.z, -max, max ) );
	}

	/// <summary>
	/// Sets a hologram's model. Returns whether the model was allowed and found.
	/// </summary>
	public bool SetModel( GameObject hologram, string model )
	{
		var loaded = LoadModel( model );
		if ( !hologram.IsValid() || loaded is null ) return false;

		hologram.GetComponent<ModelRenderer>().Model = loaded;
		return true;
	}

	/// <summary>
	/// Removes the hologram at <paramref name="index"/>.
	/// </summary>
	public void Delete( double index )
	{
		var key = Key( index );
		if ( key is null || !holograms.TryGetValue( key.Value, out var go ) ) return;

		holograms.Remove( key.Value );
		if ( go.IsValid() ) go.Destroy();
	}

	/// <summary>
	/// Removes every hologram.
	/// </summary>
	public void Clear()
	{
		foreach ( var go in holograms.Values )
		{
			if ( go.IsValid() ) go.Destroy();
		}

		holograms.Clear();
	}

	/// <summary>
	/// Whether <paramref name="go"/> is one of this chip's holograms.
	/// </summary>
	public bool Owns( GameObject go ) => go.IsValid() && holograms.ContainsValue( go );

	Model LoadModel( string name )
	{
		switch ( name ?? "" )
		{
			case "":
			case "cube": return Model.Cube;
			case "sphere": return Model.Sphere;
			case "plane": return Model.Plane;
		}

		if ( !policy.AllowAnyHologramModel || !IsModelPath( name ) ) return null;
		if ( models.TryGetValue( name, out var known ) ) return known;
		if ( loadsThisTick >= policy.HologramModelLoadsPerTick || !TakePlayerLoad() ) return null;

		loadsThisTick++;
		var model = Model.Load( name );
		model = model is null || model.IsError ? null : model;
		if ( models.Count < MaxKnownModels ) models[name] = model;
		return model;
	}

	/// <summary>
	/// Counts one model load against the owner's allowance for this tick (all their chips
	/// together, HologramModelLoadsPerPlayerPerTick). Returns false when it is used up.
	/// </summary>
	bool TakePlayerLoad()
	{
		var state = CircuitChipSystem.State();
		var now = CircuitSystem.State().Tick;
		if ( now != state.ModelLoadsAt )
		{
			state.ModelLoads.Clear();
			state.ModelLoadsAt = now;
		}

		var owner = Owner;
		var key = owner is null ? Guid.Empty : owner.Id;
		state.ModelLoads.TryGetValue( key, out var used );
		if ( used >= policy.HologramModelLoadsPerPlayerPerTick ) return false;

		state.ModelLoads[key] = used + 1;
		return true;
	}

	/// <summary>
	/// How many model paths (found or not) a chip remembers, so using them again costs no load.
	/// </summary>
	public const int MaxKnownModels = 64;

	/// <summary>
	/// Whether <paramref name="path"/> is an acceptable model path: a relative ".vmdl" path of at
	/// most 200 letters, digits, '_', '-', '.' and '/', without "..".
	/// </summary>
	public static bool IsModelPath( string path )
	{
		if ( string.IsNullOrEmpty( path ) || path.Length > 200 || path.Contains( ".." ) || path.StartsWith( "/" ) ) return false;
		if ( !path.EndsWith( ".vmdl", StringComparison.OrdinalIgnoreCase ) ) return false;

		foreach ( var c in path )
		{
			if ( !char.IsLetterOrDigit( c ) && c != '_' && c != '-' && c != '.' && c != '/' ) return false;
		}

		return true;
	}

	static int? Key( double index )
	{
		if ( !double.IsFinite( index ) || Math.Abs( index ) > 1e6 ) return null;
		return (int)Math.Round( index );
	}
}
