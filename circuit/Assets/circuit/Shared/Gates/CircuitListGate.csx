/// <summary>
/// Lists: how many entries there are, the entry at Index (1 is the first), the one nearest to From, a random one
/// that changes when Roll turns on, and whether Value is in the list. Without From it measures from itself.
/// Item, Nearest and Random keep the entry's own kind and read as 0 when there is none.
/// </summary>
[Title( "#circuit.gate.list" ), Icon( "format_list_numbered" )]
public sealed class CircuitListGate : CircuitComponent
{
	/// <summary>The most players one look for the nearest checks for a clear line.</summary>
	public const int MaxHidden = 16;

	static readonly CircuitValue nothing = CircuitValue.Of( 0.0 );

	readonly List<int> hidden = new();
	int index = 1;
	bool wasRolling;
	double waited;
	CircuitValue seenList;
	CircuitValue seenValue;
	bool hadValue;
	CircuitValue pick;

	/// <summary>
	/// Which entry Item gives (1…1024).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.index" ), Range( 1, 1024 )]
	public int Index
	{
		get => index;
		set
		{
			if ( !MayEditSettings( Rpc.Caller ) ) return;
			index = Math.Clamp( value, 1, CircuitValue.MaxItems );
			Refresh();
		}
	}

	/// <summary>
	/// Picks another random entry when it turns on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Roll { get => Bool( "Roll" ); set => Receive( "Roll", value ); }

	/// <summary>
	/// How many entries the list has, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Count { get; set; } = new();

	/// <summary>
	/// The entry at Index as a number, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Item { get; set; } = new();

	/// <summary>
	/// Whether Value is in the list, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Contains { get; set; } = new();

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "List", CircuitType.Array );
		ports.Setting( "Index", CircuitType.Number );
		ports.Input( "From", CircuitType.Vector );
		ports.Input( "Roll", CircuitType.Bool );
		ports.Any( "Value", true );
		ports.Output( "Count", CircuitType.Number, native: true );
		ports.Any( "Item", false, native: true );
		ports.Any( "Nearest", false );
		ports.Output( "Distance", CircuitType.Number );
		ports.Any( "Random", false );
		ports.Output( "Contains", CircuitType.Bool, native: true );
		ports.Output( "Place", CircuitType.Number );
	}

	protected override SignalOutput NativeOutput( string id )
	{
		switch ( id )
		{
			case "Count": return Count;
			case "Item": return Item;
			case "Contains": return Contains;
			default: return null;
		}
	}

	protected override void Evaluate()
	{
		var list = Input( "List" );
		var items = list.Items;
		var value = Input( "Value" );
		var changed = list != seenList;

		var at = Math.Round( SettingNumber( "Index", (double)Index ), MidpointRounding.AwayFromZero );
		Set( "Count", (double)items.Count );
		Set( "Item", at >= 1 && at <= items.Count ? items[(int)at - 1] : nothing );

		// An unwired Value reads as 0, which is not looked for.
		var hasValue = IsWired( "Value" );
		if ( changed || value != seenValue || hasValue != hadValue )
		{
			var place = hasValue ? Find( items, value ) : 0;
			Set( "Place", (double)place );
			Set( "Contains", place > 0 );
		}

		var rolling = Bool( "Roll" );
		var roll = rolling && !wasRolling;
		wasRolling = rolling;
		if ( items.Count == 0 ) pick = null;
		// A pick stays while it is in the list, so the list may change around it.
		else if ( roll || pick is null || changed && Find( items, pick ) == 0 )
			pick = items[Game.Random.Int( 0, items.Count - 1 )];
		Set( "Random", pick ?? nothing );

		seenList = list;
		seenValue = value;
		hadValue = hasValue;
		// The nearest may cost physics queries, which only Think may spend. It looks this tick.
		waited = CircuitPlace.Interval;
	}

	protected override void Think( float delta )
	{
		waited += delta;
		if ( waited + 0.0001 < CircuitPlace.Interval ) return;

		waited = 0;
		// A wire that brings 0 changes no value, so it evaluates nothing by itself.
		if ( IsWired( "Value" ) != hadValue ) Evaluate();
		FindNearest( Input( "List" ).Items );
	}

	// The place of a value in the list, from 1, or 0. An empty object is in no list.
	static int Find( IReadOnlyList<CircuitValue> items, CircuitValue value )
	{
		if ( value is null || value.Type == CircuitType.Entity && !value.IsOn ) return 0;
		var number = CircuitTypes.IsNative( value.Type );
		for ( var i = 0; i < items.Count; i++ )
		{
			var item = items[i];
			if ( number && CircuitTypes.IsNative( item.Type ) ? item.Number == value.Number : item.Same( value ) ) return i + 1;
		}
		return 0;
	}

	void FindNearest( IReadOnlyList<CircuitValue> items )
	{
		if ( items.Count == 0 || CircuitPlace.Lost( this, "From" ) )
		{
			Set( "Nearest", nothing );
			Set( "Distance", 0.0 );
			return;
		}

		var from = IsWired( "From" ) ? Vector( "From" ) : WorldPosition;
		hidden.Clear();
		while ( true )
		{
			var best = -1;
			var distance = float.MaxValue;
			for ( var i = 0; i < items.Count; i++ )
			{
				var item = items[i];
				Vector3 place;
				if ( item.Type == CircuitType.Vector ) place = item.Vector;
				else if ( item.Type == CircuitType.Entity && item.Entity.IsValid() ) place = item.Entity.WorldPosition;
				else continue;

				var away = place.Distance( from );
				if ( away >= distance || hidden.Contains( i ) ) continue;
				best = i;
				distance = away;
			}

			if ( best < 0 )
			{
				Set( "Nearest", nothing );
				Set( "Distance", 0.0 );
				return;
			}

			if ( items[best].Type == CircuitType.Entity )
			{
				var known = CircuitPlace.Known( this, "List", items[best].Entity );
				if ( known is null ) return;
				if ( known == false )
				{
					hidden.Add( best );
					if ( hidden.Count >= MaxHidden ) return;
					continue;
				}
			}

			Set( "Nearest", items[best] );
			Set( "Distance", (double)distance );
			return;
		}
	}
}
