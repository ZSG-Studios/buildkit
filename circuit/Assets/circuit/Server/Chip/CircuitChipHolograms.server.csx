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
	readonly List<int> gone = new();
	int createdThisTick;
	int loadsThisTick;
	int deletedThisTick;
	Guid countedOwner;

	/// <summary>
	/// The holograms of <paramref name="chip"/>, under <paramref name="policy"/>.
	/// </summary>
	public CircuitChipHolograms( CircuitChipComponent chip, CircuitChipPolicy policy )
	{
		this.chip = chip;
		this.policy = policy;
	}

	/// <summary>
	/// The player who owns the chip (and its holograms), or null. Only for what needs a real player
	/// (the holograms' Ownable); counts use <see cref="OwnerId"/>.
	/// </summary>
	public Connection Owner => chip.IsValid() ? CircuitChipSystem.OwnerOf( chip.GameObject ) : null;

	/// <summary>
	/// The owner id the chip is counted under (CircuitSystem.OwnerOf): the per-player hologram caps
	/// and model loads count by it, so they hold for a player who left or a simulated owner too.
	/// </summary>
	public Guid OwnerId => chip.IsValid() ? CircuitSystem.OwnerOf( chip ) : Guid.Empty;

	/// <summary>
	/// How many holograms the chip has (one removed by something else counts until the next tick).
	/// </summary>
	public int Count => holograms.Count;

	/// <summary>
	/// The hologram objects, for tests and diagnostics.
	/// </summary>
	public IEnumerable<GameObject> Objects => holograms.Values.Where( x => x.IsValid() );

	/// <summary>
	/// Starts a new tick's creation allowance and forgets removed holograms (without allocating).
	/// </summary>
	public void BeginTick()
	{
		createdThisTick = 0;
		loadsThisTick = 0;
		deletedThisTick = 0;
		if ( holograms.Count == 0 ) return;

		gone.Clear();
		foreach ( var entry in holograms )
		{
			if ( !entry.Value.IsValid() ) gone.Add( entry.Key );
		}

		foreach ( var index in gone ) holograms.Remove( index );
		Changed( -gone.Count );
		gone.Clear();
	}

	/// <summary>
	/// Why another hologram can't be created now, or null when it can. The cheap per-tick cap is
	/// checked first; the per-owner and server counts are kept as holograms come and go, so no
	/// check walks other chips.
	/// </summary>
	public string CantCreate()
	{
		if ( createdThisTick >= policy.HologramCreatesPerTick ) return "tick";
		if ( Count >= policy.MaxHologramsPerChip ) return "chip";
		if ( CircuitChipSystem.HologramsOf( OwnerId ) >= policy.MaxHologramsPerPlayer ) return "player";
		if ( policy.MaxHologramsTotal > 0 && CircuitChipSystem.State().HologramsTotal >= policy.MaxHologramsTotal ) return "server";
		return null;
	}

	/// <summary>
	/// How many more holograms the chip could have now, counting every cap but the per-tick one.
	/// </summary>
	public int Remaining()
	{
		var byChip = policy.MaxHologramsPerChip - Count;
		var byPlayer = policy.MaxHologramsPerPlayer - CircuitChipSystem.HologramsOf( OwnerId );
		var left = Math.Min( byChip, byPlayer );
		if ( policy.MaxHologramsTotal > 0 ) left = Math.Min( left, policy.MaxHologramsTotal - CircuitChipSystem.State().HologramsTotal );
		return Math.Max( 0, left );
	}

	/// <summary>
	/// The hologram at <paramref name="index"/>, or null. One removed by something else is forgotten.
	/// </summary>
	public GameObject Get( double index )
	{
		var key = Key( index );
		return key is null ? null : GetByKey( key.Value );
	}

	GameObject GetByKey( int key )
	{
		if ( !holograms.TryGetValue( key, out var go ) ) return null;
		if ( go.IsValid() ) return go;

		holograms.Remove( key );
		Changed( -1 );
		return null;
	}

	/// <summary>
	/// Creates (or re-creates) the hologram at <paramref name="index"/>. Returns it, or null when
	/// a cap or a bad value refused it.
	/// </summary>
	public GameObject Create( double index, Vector3 position, Vector3 scale, Angles angles, Color color, string model )
	{
		var key = Key( index );
		if ( key is null ) return null;

		GameObject existing = holograms.Count == 0 ? null : GetByKey( key.Value );
		if ( existing is null && CantCreate() is not null ) return null;

		var loaded = LoadModel( model );
		if ( loaded is null ) return null;

		if ( existing is null )
		{
			existing = new GameObject( true, "circuit_chip_hologram" );
			existing.Flags |= GameObjectFlags.NotSaved;
			var renderer = existing.AddComponent<ModelRenderer>();
			var look = existing.AddComponent<CircuitChipHologram>();
			var owner = Owner;
			if ( owner is not null ) Ownable.Set( existing, owner );
			// Set the unparented root once, before the first snapshot. Invalid parts of the
			// request retain the original spawn defaults (chip centre, identity, unit scale).
			var center = chip.WorldPosition;
			// Exact neutral values need no distance, Euler conversion or axis clamps.
			// Test each independently so a custom position can still use the default scale.
			var atCenter = position.x == center.x && position.y == center.y && position.z == center.z && policy.MaxHologramDistance >= 0f;
			var zeroAngles = angles.pitch == 0f && angles.yaw == 0f && angles.roll == 0f;
			var unit = scale.x == 1f && scale.y == 1f && scale.z == 1f && policy.MaxHologramScale >= 1f;
			if ( !atCenter ) position = CircuitChipEntityLib.IsFinite( position ) ? InReach( position, center ) : center;
			var rotation = zeroAngles || !FiniteAngles( angles ) ? Rotation.Identity : angles.ToRotation();
			if ( !unit ) scale = CircuitChipEntityLib.IsFinite( scale ) ? LimitedScale( scale ) : Vector3.One;
			existing.WorldTransform = new Transform( position, rotation, scale );
			// Only a new slot changes quotas, even if creation callbacks populated this key.
			var before = holograms.Count;
			holograms[key.Value] = existing;
			if ( holograms.Count > before ) Changed( 1 );
			createdThisTick++;
			ApplyLook( renderer, look, model, loaded, color );
			existing.NetworkSpawn();
			return existing;
		}

		// A reused index may already have a parent or non-default values. Keep partial updates.
		Look( existing, model, loaded, color );
		SetPosition( existing, position );
		SetAngles( existing, angles );
		SetScale( existing, scale );
		return existing;
	}

	/// <summary>
	/// Sets a hologram's model (by the name the chip gave) and colour, on the host's renderer and in
	/// its synced look, so every client shows the same. Unchanged values send nothing.
	/// </summary>
	public static void Look( GameObject hologram, string name, Model loaded, Color color )
	{
		if ( !hologram.IsValid() ) return;

		var renderer = hologram.GetComponent<ModelRenderer>();
		var look = hologram.GetComponent<CircuitChipHologram>() ?? hologram.AddComponent<CircuitChipHologram>();
		ApplyLook( renderer, look, name, loaded, color );
	}

	static void ApplyLook( ModelRenderer renderer, CircuitChipHologram look, string name, Model loaded, Color color )
	{
		if ( renderer is not null && loaded is not null && renderer.Model != loaded ) renderer.Model = loaded;
		if ( renderer is not null && renderer.Tint != color ) renderer.Tint = color;

		var shape = string.IsNullOrEmpty( name ) ? "cube" : name;
		if ( loaded is not null && look.ModelName != shape ) look.ModelName = shape;
		if ( look.Tint != color ) look.Tint = color;
	}

	/// <summary>
	/// Sets a hologram's colour (alpha included), on the host and for every client.
	/// </summary>
	public static void Colour( GameObject hologram, Color color )
	{
		if ( !hologram.IsValid() ) return;

		Look( hologram, null, null, color );
	}

	/// <summary>
	/// Moves a hologram, kept within reach of the chip. Non-finite positions are ignored.
	/// </summary>
	public void SetPosition( GameObject hologram, Vector3 position )
	{
		if ( !hologram.IsValid() || !CircuitChipEntityLib.IsFinite( position ) ) return;

		hologram.WorldPosition = InReach( position, chip.WorldPosition );
	}

	Vector3 InReach( Vector3 position, Vector3 center )
	{
		var reach = policy.MaxHologramDistance;
		if ( position.Distance( center ) > reach ) position = center + (position - center).Normal * reach;

		return position;
	}

	/// <summary>
	/// Turns a hologram. Non-finite angles are ignored.
	/// </summary>
	public void SetAngles( GameObject hologram, Angles angles )
	{
		if ( !hologram.IsValid() || !FiniteAngles( angles ) ) return;
		hologram.WorldRotation = angles.ToRotation();
	}

	static bool FiniteAngles( Angles angles ) => float.IsFinite( angles.pitch ) && float.IsFinite( angles.yaw ) && float.IsFinite( angles.roll );

	/// <summary>
	/// Scales a hologram, each axis kept within ±MaxHologramScale. Non-finite scales are ignored.
	/// </summary>
	public void SetScale( GameObject hologram, Vector3 scale )
	{
		if ( !hologram.IsValid() || !CircuitChipEntityLib.IsFinite( scale ) ) return;

		hologram.WorldScale = LimitedScale( scale );
	}

	Vector3 LimitedScale( Vector3 scale )
	{
		var max = policy.MaxHologramScale;
		return new Vector3( Math.Clamp( scale.x, -max, max ), Math.Clamp( scale.y, -max, max ), Math.Clamp( scale.z, -max, max ) );
	}

	/// <summary>
	/// Sets a hologram's model. Returns whether the model was allowed and found.
	/// </summary>
	public bool SetModel( GameObject hologram, string model )
	{
		var loaded = LoadModel( model );
		if ( !hologram.IsValid() || loaded is null ) return false;

		var renderer = hologram.GetComponent<ModelRenderer>();
		Look( hologram, model, loaded, renderer?.Tint ?? Color.White );
		return true;
	}

	/// <summary>
	/// Removes the hologram at <paramref name="index"/>. Up to ImmediateRoots (8) a tick are destroyed
	/// at once; past that they go to Circuit's removal queue, so a chip deleting holograms in a loop
	/// can't flood the network with destroys.
	/// </summary>
	public void Delete( double index )
	{
		var key = Key( index );
		if ( key is null || !holograms.TryGetValue( key.Value, out var go ) ) return;

		holograms.Remove( key.Value );
		Changed( -1 );
		if ( !go.IsValid() || go.IsDestroyed ) return;

		deletedThisTick++;
		single.Clear();
		single.Add( go );
		Remove( single, deletedThisTick );
		single.Clear();
	}

	/// <summary>
	/// Removes every hologram. The counts drop at once; more than ImmediateRoots (8) objects go to
	/// Circuit's removal queue (hidden from saves and targeting at once, destroyed a few per step
	/// within the removal lane), so a chip removed or halted with 64 holograms doesn't destroy them
	/// all in one frame. Safe inside another removal: the queue then only takes them.
	/// </summary>
	public void Clear()
	{
		if ( holograms.Count == 0 ) return;

		var batch = new List<GameObject>( holograms.Count );
		foreach ( var go in holograms.Values )
		{
			if ( go.IsValid() && !go.IsDestroyed ) batch.Add( go );
		}

		Changed( -holograms.Count );
		holograms.Clear();
		Remove( batch, batch.Count );
	}

	// Only bare holograms cost exactly one object each. Leave subtree counting to the
	// queue, which also handles oversized, nested, skipped and exhausted windows.
	void Remove( List<GameObject> batch, int requested )
	{
		if ( batch.Count == 0 ) return;
		var policy = CircuitPolicy.Current();
		if ( policy.ImmediateRoots > 0 && requested > policy.ImmediateRoots )
		{
			HandOver( batch );
			return;
		}

		foreach ( var go in batch )
		{
			if ( go.Children.Count == 0 ) continue;
			HandOver( batch );
			return;
		}

		var queue = CircuitRemoval.Queue();
		var budget = CircuitSystem.State().Removal;
		if ( !queue.TryBeginImmediate( budget, policy.RemoveObjectsPerTick, batch.Count ) )
		{
			HandOver( batch );
			return;
		}

		var mark = CircuitClock.Now();
		try
		{
			foreach ( var go in batch ) go.Destroy();
		}
		finally { queue.EndImmediate( budget, CircuitClock.Now() - mark ); }
	}

	readonly List<GameObject> single = new();

	// No extra burst. CircuitSystem.Step drains the remaining shared allowance.
	void HandOver( List<GameObject> batch )
	{
		CircuitRemoval.Take( batch, OwnerId, null, 0 );
	}

	/// <summary>
	/// Keeps the owner's and the server's hologram counts in step with this chip's
	/// (<see cref="CircuitChipSystemState.HologramsByOwner"/>, <see cref="CircuitChipSystemState.HologramsTotal"/>).
	/// The chip's holograms are counted under the owner it had when its first one was made.
	/// </summary>
	void Changed( int by )
	{
		if ( by == 0 ) return;

		var state = CircuitChipSystem.State();
		if ( by > 0 && holograms.Count == by ) countedOwner = OwnerId;

		state.HologramsTotal = Math.Max( 0, state.HologramsTotal + by );
		state.HologramsByOwner.TryGetValue( countedOwner, out var count );
		count += by;
		if ( count <= 0 ) state.HologramsByOwner.Remove( countedOwner );
		else state.HologramsByOwner[countedOwner] = count;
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
			state.ModelLoadsTotal = 0;
			state.ModelLoadsAt = now;
		}

		var key = OwnerId;
		var server = policy.HologramModelLoadsServerPerTick;
		if ( server > 0 && state.ModelLoadsTotal >= server ) return false;

		state.ModelLoads.TryGetValue( key, out var used );
		if ( used >= policy.HologramModelLoadsPerPlayerPerTick ) return false;

		state.ModelLoads[key] = used + 1;
		state.ModelLoadsTotal++;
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
