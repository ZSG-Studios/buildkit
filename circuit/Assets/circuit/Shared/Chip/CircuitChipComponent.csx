/// <summary>
/// The Chip: a Circuit component that runs a small Expression 2 style program. The program's
/// source (and the files it includes) are saved properties, so saves and Blueprint dupes carry
/// them, and the host compiles them again when the chip comes back. The program's @inputs and
/// @outputs are real Circuit ports, re-declared whenever the program changes; the first eight
/// Number/Bool inputs and outputs are also stock Sandbox signals (In1…In8, Out1…Out8).
///
/// Compiling and running happen on the host only, through <see cref="CircuitChipHost"/>.
/// </summary>
[Title( "#circuit.chip.title" ), Icon( "developer_board" )]
public sealed class CircuitChipComponent : CircuitComponent
{
	string declaredSpec = "";
	string[] nativeInputs = new string[CircuitChipPortSpec.NativeSlots];
	string[] nativeOutputs = new string[CircuitChipPortSpec.NativeSlots];
	readonly CircuitChipLabel label = new();

	/// <summary>
	/// The program's own source.
	/// </summary>
	[Property, Hide]
	public string Source { get; set; } = "";

	/// <summary>
	/// The files the program includes, as they were when it was uploaded.
	/// </summary>
	[Property, Hide]
	public List<CircuitChipInclude> Includes { get; set; } = new();

	/// <summary>
	/// The declared ports (see <see cref="CircuitChipPortSpec"/>). Saved so wires find their
	/// ports before the program is compiled again, and synced so clients can wire the chip.
	/// </summary>
	[Property, Hide, Sync( SyncFlags.FromHost )]
	public string PortSpec { get; set; } = "";

	/// <summary>
	/// The program's @name, for the tool's status line.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string ChipName { get; set; } = "";

	/// <summary>
	/// Why the chip stopped (a compile error, a runtime error or a quota), or empty while it runs.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string Error { get; set; } = "";

	/// <summary>
	/// Ops the chip spent in its last tick. Set on the host only and not synced (it changes nearly
	/// every tick): a player watching the chip sees it in its readout (<see cref="Describe"/>).
	/// </summary>
	public int Ops { get; set; }

	/// <summary>
	/// CPU time the chip used in its last tick, in microseconds. Host only, like <see cref="Ops"/>.
	/// </summary>
	public int CpuMicroseconds { get; set; }

	/// <summary>
	/// Native input slot 1, mirroring the first Number/Bool input.
	/// </summary>
	[SignalInput]
	public float In1 { get => NativeIn( 1 ); set => NativeSet( 1, value ); }

	/// <summary>
	/// Native input slot 2.
	/// </summary>
	[SignalInput]
	public float In2 { get => NativeIn( 2 ); set => NativeSet( 2, value ); }

	/// <summary>
	/// Native input slot 3.
	/// </summary>
	[SignalInput]
	public float In3 { get => NativeIn( 3 ); set => NativeSet( 3, value ); }

	/// <summary>
	/// Native input slot 4.
	/// </summary>
	[SignalInput]
	public float In4 { get => NativeIn( 4 ); set => NativeSet( 4, value ); }

	/// <summary>
	/// Native input slot 5.
	/// </summary>
	[SignalInput]
	public float In5 { get => NativeIn( 5 ); set => NativeSet( 5, value ); }

	/// <summary>
	/// Native input slot 6.
	/// </summary>
	[SignalInput]
	public float In6 { get => NativeIn( 6 ); set => NativeSet( 6, value ); }

	/// <summary>
	/// Native input slot 7.
	/// </summary>
	[SignalInput]
	public float In7 { get => NativeIn( 7 ); set => NativeSet( 7, value ); }

	/// <summary>
	/// Native input slot 8.
	/// </summary>
	[SignalInput]
	public float In8 { get => NativeIn( 8 ); set => NativeSet( 8, value ); }

	/// <summary>
	/// Native output slot 1, mirroring the first Number/Bool output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out1 { get; set; } = new();

	/// <summary>
	/// Native output slot 2.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out2 { get; set; } = new();

	/// <summary>
	/// Native output slot 3.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out3 { get; set; } = new();

	/// <summary>
	/// Native output slot 4.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out4 { get; set; } = new();

	/// <summary>
	/// Native output slot 5.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out5 { get; set; } = new();

	/// <summary>
	/// Native output slot 6.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out6 { get; set; } = new();

	/// <summary>
	/// Native output slot 7.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out7 { get; set; } = new();

	/// <summary>
	/// Native output slot 8.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog]
	public SignalOutput Out8 { get; set; } = new();

	public override bool Thinks => true;

	/// <summary>
	/// Whether the chip is running (it has no error).
	/// </summary>
	public bool Running => string.IsNullOrEmpty( Error );

	/// <summary>
	/// Adds a chip to <paramref name="go"/> running the counter sample, the program a chip
	/// starts with (the tool replaces it straight away).
	/// </summary>
	public static CircuitChipComponent Create( GameObject go )
	{
		var chip = go.AddComponent<CircuitChipComponent>( false );
		chip.Source = CircuitChipSamples.Counter;
		chip.PortSpec = CircuitChipSamples.CounterPorts;
		chip.Redeclare();
		chip.Enabled = true;
		return chip;
	}

	/// <summary>
	/// The included files as a path → source map.
	/// </summary>
	public Dictionary<string, string> IncludeMap()
	{
		var map = new Dictionary<string, string>( StringComparer.Ordinal );
		foreach ( var include in Includes ?? new List<CircuitChipInclude>() )
		{
			if ( include?.Path is null ) continue;
			map[include.Path] = include.Source ?? "";
		}

		return map;
	}

	/// <summary>
	/// Declares the ports again when <see cref="PortSpec"/> changed, keeping the values of ports
	/// whose name and kind stayed. Returns whether anything changed. Wires are the host's business
	/// (it drops the ones that no longer fit before calling this).
	/// </summary>
	public bool Redeclare()
	{
		var ports = Ports;
		if ( declaredSpec == (PortSpec ?? "") ) return false;

		var old = ports.Inputs.Concat( ports.Outputs ).ToList();

		// CircuitPorts has no way to forget ports; its lists are the ones it hands out.
		((List<CircuitPort>)ports.Inputs).Clear();
		((List<CircuitPort>)ports.Outputs).Clear();
		DefinePorts( ports );

		foreach ( var port in ports.Inputs.Concat( ports.Outputs ) )
		{
			var before = old.FirstOrDefault( x => x.IsInput == port.IsInput && x.Type == port.Type
				&& string.Equals( x.Id, port.Id, StringComparison.OrdinalIgnoreCase ) );
			if ( before is not null ) port.Value = before.Value;
		}

		return true;
	}

	/// <summary>
	/// Sets an output from the host's runtime. Only changed values travel down the wires.
	/// </summary>
	public void SetOutput( string id, CircuitValue value ) => Set( id, value );

	/// <summary>
	/// Shows a line in the chat of <paramref name="player"/> only. Host only.
	/// </summary>
	public void PrintTo( Connection player, string text )
	{
		if ( player is null || !Networking.IsHost ) return;

		using ( Rpc.FilterInclude( player ) )
		{
			ShowLine( text );
		}
	}

	/// <summary>
	/// Plays a sound at a position for everyone. Host only.
	/// </summary>
	public void PlaySound( string path, Vector3 position, float volume )
	{
		if ( !Networking.IsHost ) return;

		PlaySoundEverywhere( path, position, volume );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowLine( string text )
	{
		Sandbox.Platform.Chat.AddText( text );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void PlaySoundEverywhere( string path, Vector3 position, float volume )
	{
		var handle = Sound.Play( path, position );
		if ( handle.IsValid() ) handle.Volume = volume;
	}

	/// <summary>
	/// The chip's stats, then its ports: "ops 12, 34 µs | A = 1 → Out = 2" (the host's readout).
	/// </summary>
	public override string Describe() => $"ops {Ops}, {CpuMicroseconds} µs | " + base.Describe();

	public override bool EmitsNative => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		declaredSpec = PortSpec ?? "";
		CircuitChipPortSpec.Declare( ports, declaredSpec );

		for ( var slot = 1; slot <= CircuitChipPortSpec.NativeSlots; slot++ )
		{
			nativeInputs[slot - 1] = CircuitChipPortSpec.NativeName( declaredSpec, true, slot );
			nativeOutputs[slot - 1] = CircuitChipPortSpec.NativeName( declaredSpec, false, slot );
		}
	}

	protected override SignalOutput NativeOutput( string id )
	{
		for ( var slot = 1; slot <= CircuitChipPortSpec.NativeSlots; slot++ )
		{
			if ( string.Equals( nativeOutputs[slot - 1], id, StringComparison.OrdinalIgnoreCase ) ) return OutputSlot( slot );
		}

		return null;
	}

	SignalOutput OutputSlot( int slot )
	{
		switch ( slot )
		{
			case 1: return Out1;
			case 2: return Out2;
			case 3: return Out3;
			case 4: return Out4;
			case 5: return Out5;
			case 6: return Out6;
			case 7: return Out7;
			default: return Out8;
		}
	}

	float NativeIn( int slot )
	{
		var name = nativeInputs[slot - 1];
		return name is null ? 0 : (float)Number( name );
	}

	void NativeSet( int slot, float value )
	{
		var name = nativeInputs[slot - 1];
		if ( name is not null ) Receive( name, value );
	}

	protected override void Evaluate() => CircuitChipHost.Hooks().Evaluate( this );

	protected override void Think( float delta ) => CircuitChipHost.Hooks().Think( this, delta );

	protected override void OnDisabled()
	{
		if ( Networking.IsHost ) CircuitChipHost.Hooks().Removed( this );

		label.Clear();
		base.OnDisabled();
	}

	// Also runs for a chip that was already disabled, as an undo leaves it, or never enabled.
	protected override void OnDestroy()
	{
		CircuitChipHost.Hooks().Destroyed( this );
		base.OnDestroy();
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();

		if ( !Networking.IsHost ) Redeclare();
		label.Show( GameObject, Error );
	}
}
