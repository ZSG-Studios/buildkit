/// <summary>Spring pickup, with no persistent weld or ownership transfer.</summary>
[Title( "#circuit.component.magnet" ), Icon( "attractions" )]
public sealed class CircuitMagnet : CircuitComponent
{
	bool ownToggleOn;
	float ownThrowSpeed = 1000;
	float ownRange = 96;
	bool ownMultiple;
	[Property, ClientEditable, Title( "#circuit.setting.multiple" )] public bool Multiple { get => ownMultiple; set { if ( MayEditSettings( Rpc.Caller ) ) ownMultiple = value; } }
	int ownLimit = 4;
	[Property, ClientEditable, Range( 1, 8 ), Title( "#circuit.setting.pickup_limit" )] public int Limit { get => ownLimit; set { if ( MayEditSettings( Rpc.Caller ) ) ownLimit = value; } }
	[Property, ClientEditable, Range( 1, 512 ), Title( "#circuit.setting.range" )] public float Range { get => ownRange; set { if ( MayEditSettings( Rpc.Caller ) ) ownRange = value; } }
	float ownStrength = 2000;
	[Property, ClientEditable, Range( 0, 10000 ), Title( "#circuit.setting.strength" )] public float Strength { get => ownStrength; set { if ( MayEditSettings( Rpc.Caller ) ) ownStrength = value; } }
	[Property, ClientEditable, Range( 0, 4000 ), Title( "#circuit.setting.throw_speed" )] public float ThrowSpeed { get => ownThrowSpeed; set { if ( MayEditSettings( Rpc.Caller ) ) ownThrowSpeed = value; } }
	/// <summary>Whether a press on On switches it on and the next one off, instead of holding.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn { get => ownToggleOn; set { if ( MayEditSettings( Rpc.Caller ) ) ownToggleOn = value; } }
	readonly CircuitSwitch power = new();

	bool throwHeld;
	double grabAfter;
	public float Reach => CircuitPhysics.Range( Math.Clamp( SettingNumber( "Range", Range ), 0, 512 ) );
	readonly List<Rigidbody> held = new();
	readonly CircuitMechanismAssembly assembly = new();
	double next;
	public bool Holds( Rigidbody body ) => body.IsValid() && held.Contains( body );
	/// <summary>What it is pulling now. Host only.</summary>
	public IReadOnlyList<Rigidbody> Holding => held;

	protected override void OnDisabled()
	{
		held.Clear();
		assembly.Clear();
		next = 0;
		if ( Networking.IsHost ) Powered = false;
		base.OnDisabled();
	}
	public override bool Thinks => true;
	[Sync( SyncFlags.FromHost )] public bool Powered { get; set; }
	float glow;
	protected override void OnUpdate()
	{
		if ( !CircuitField.Uses( GameObject, "magnet" ) ) return;
		var target = Powered ? 1f : 0f;
		glow += (target - glow) * Math.Clamp( Time.Delta * 18f, 0, 1 );
		var model = GameObject.GetComponent<ModelRenderer>();
		if ( model.IsValid() ) model.Tint = Color.Lerp( new Color( 0.18f, 0.21f, 0.2f ), new Color( 1f, 0.45f, 0.05f ), glow );
	}

	/// <summary>Says what it waits for while nothing switches it on.</summary>
	public override string Describe() =>
		(WireInto( "On" ) is null && !Input( "On" ).IsOn ? "Wire On to start | " : "") + base.Describe();

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "On", CircuitType.Bool );
		ports.Setting( "Strength", CircuitType.Number );
		ports.Setting( "Range", CircuitType.Number );
		ports.Input( "Release", CircuitType.Bool );
		ports.Input( "Throw", CircuitType.Bool );
		ports.Input( "Reverse", CircuitType.Bool );
		ports.Output( "Holding", CircuitType.Bool );
		ports.Output( "Count", CircuitType.Number );
		ports.Output( "Active", CircuitType.Bool );
		ports.Input( "Filter", CircuitType.Entity );
		ports.Setting( "ThrowSpeed", CircuitType.Number );
		ports.Setting( "Multiple", CircuitType.Bool );
		ports.Setting( "Limit", CircuitType.Number );
	}

	protected override void Evaluate()
	{
		if ( !Networking.IsHost ) return;
		power.Read( Bool( "On" ), ToggleOn );
		Fling();
	}

	// A new press on Throw sends what it holds out of its face and waits a second before grabbing again.
	void Fling()
	{
		var press = Bool( "Throw" );
		if ( press && !throwHeld && held.Count > 0 )
		{
			var velocity = WorldRotation.Forward * Clean( SettingNumber( "ThrowSpeed", ThrowSpeed ), 0, 4000, 1000 );
			foreach ( var body in held )
				if ( body.IsValid() && CircuitPhysics.MayTouch( this, body.GameObject ) ) body.Velocity = velocity;
			held.Clear();
			grabAfter = Time.NowDouble + 1;
		}
		throwHeld = press;
	}

	bool Eligible( Rigidbody body, float reach )
	{
		if ( !body.IsValid() || !body.MotionEnabled || !body.Active ) return false;
		var root = body.GameObject.Root;
		return root != GameObject.Root && root != CircuitPhysics.Welded( this )?.Root &&
			!body.GameObject.Tags.Has( "player" ) && !root.Tags.Has( "player" ) && OwnableExtensions.FindPlayer( root ) is null &&
			!ToolMode.IsWorldObject( root ) && body.WorldPosition.Distance( WorldPosition ) <= reach &&
			OwnableExtensions.FindPlayer( body.GameObject ) is null && CircuitPhysics.MayTouch( this, body.GameObject ) && !assembly.Excludes( root ) &&
			FilterAllows( "Filter", CircuitPhysics.Whose( body.GameObject ) );
	}

	protected override void Think( float delta )
	{
		if ( !Networking.IsHost ) return;
		var reach = Reach;
		var strength = Clean( SettingNumber( "Strength", Strength ), 0,
			Math.Clamp( CircuitHost.Limits().MaxAcceleration, 0, 10000 ), 0 );
		var count = SettingBool( "Multiple", Multiple ) ? (int)Math.Clamp( SettingNumber( "Limit", (double)Limit ), 1, 8 ) : 1;
		var owner = Owner;
		var on = power.Read( Bool( "On" ), ToggleOn );
		Fling();
		Powered = on && !Bool( "Release" ) && owner is not null && strength > 0 && reach > 0 && Connection.All.Any( c => c.Id == owner.Id );
		if ( !Powered )
		{
			held.Clear();
			next = 0;
		}
		else
		{
			var search = Time.NowDouble >= next && Time.NowDouble >= grabAfter && MayQuery();
			if ( (search || held.Count > 0) && !assembly.Collect( GameObject ) )
			{
				held.Clear();
				search = false;
				next = Time.NowDouble + 0.1;
			}
			if ( search )
			{
				next = Time.NowDouble + 0.1;
				held.Clear();
				foreach ( var found in Scene.FindInPhysics( new Sphere( WorldPosition, reach ) ) )
				{
					var body = found.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors );
					if ( !Eligible( body, reach ) || held.Contains( body ) ) continue;
					var distance = body.WorldPosition.Distance( WorldPosition );
					var index = 0;
					while ( index < held.Count && held[index].WorldPosition.Distance( WorldPosition ) <= distance ) index++;
					if ( index >= count ) continue;
					held.Insert( index, body );
					if ( held.Count > count ) held.RemoveAt( count );
				}
			}
			for ( var i = held.Count - 1; i >= 0; i-- )
			{
				var body = held[i];
				if ( i >= count || !Eligible( body, reach ) ) { held.RemoveAt( i ); continue; }
				var pull = (WorldPosition + WorldRotation.Forward * 5 - body.WorldPosition) * 100 - body.Velocity * 20;
				if ( Bool( "Reverse" ) ) pull = (body.WorldPosition - WorldPosition).Normal * strength;
				CircuitPhysics.Push( body, pull.Length > strength ? pull.Normal * strength : pull );
			}
		}
		assembly.Clear();
		Set( "Count", (double)held.Count );
		Set( "Holding", held.Count > 0 );
		Set( "Active", Powered );
	}
}
