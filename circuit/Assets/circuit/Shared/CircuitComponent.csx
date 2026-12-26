/// <summary>
/// Anything Circuit can wire: gates now, sensors, screens and controls later. A component declares
/// its ports in <see cref="DefinePorts"/>, reads its inputs and sets its outputs in
/// <see cref="Evaluate"/>, and may run every tick in <see cref="Think"/>. The host's CircuitSystem
/// calls Evaluate whenever an input changes, at most a few times per tick.
///
/// Number and Bool ports are also real Sandbox signal ports: declare a <c>[SignalInput.Analog]</c>
/// float property whose setter calls <see cref="Receive(string, float)"/>, and a
/// <c>[SignalOutput.Analog]</c> SignalOutput property, declare its port with native: true and
/// return the property from <see cref="NativeOutput"/>.
/// </summary>
[Icon( "memory" )]
public class CircuitComponent : Component, IPhysgunEvent
{
	string wireLabel = "";

	CircuitPartMount.Lifted lifted;

	/// <summary>The host's reach for the range guide (<see cref="CircuitRangeSync"/>).</summary>
	[Sync( SyncFlags.FromHost )] public float GuideReach { get; set; }

	/// <summary>The physgun took hold: a part welded to a frozen support comes free.</summary>
	public void OnPhysgunPickup() => lifted = CircuitPartMount.Release( this );

	/// <summary>The physgun let go: a part that was never moved goes back on its weld.</summary>
	public void OnPhysgunDrop()
	{
		CircuitPartMount.Restore( this, lifted );
		lifted = null;
	}

	/// <summary>Optional device name, independent of Chip source and wire topology.</summary>
	[Property, Hide, Sync( SyncFlags.FromHost )]
	public string WireLabel
	{
		get => wireLabel;
		set => wireLabel = CleanLabel( value );
	}

	Color ownTagColor;
	/// <summary>The strip on the part's nameplate. Clear keeps the district's own accent.</summary>
	[Property, ClientEditable, Title( "#circuit.setting.tag_color" ), Sync( SyncFlags.FromHost )]
	public Color TagColor { get => ownTagColor; set { if ( MayEditSettings( Rpc.Caller ) ) ownTagColor = value; } }

	/// <summary>A paste receives the new object's identity. Never serialize the original ID as a label.</summary>
	public string WireUUID => GameObject.Id.ToString( "D" );

	/// <summary>Single-line plain text. Keep complete UTF-16 pairs within the 48-unit limit.</summary>
	public static string CleanLabel( string value )
	{
		if ( string.IsNullOrEmpty( value ) ) return "";
		var text = new System.Text.StringBuilder();
		var space = false;
		for ( var i = 0; i < value.Length && text.Length < 48; i++ )
		{
			var ch = value[i];
			if ( char.IsWhiteSpace( ch ) || char.IsControl( ch ) )
			{
				space = text.Length > 0;
				continue;
			}
			if ( ch == '<' || ch == '>' || (ch == '#' && text.Length == 0) ||
				(ch >= '\u202a' && ch <= '\u202e') || (ch >= '\u2066' && ch <= '\u2069') ||
				ch == '\u200e' || ch == '\u200f' || ch == '\ufeff' ||
				// Invisible on their own: a tag of only these would leave a blank nameplate.
				ch == '\u200b' || ch == '\u2060' || ch == '\u00ad' || char.IsLowSurrogate( ch ) ) continue;
			var pair = char.IsHighSurrogate( ch );
			if ( pair && (i + 1 == value.Length || !char.IsLowSurrogate( value[i + 1] )) ) continue;
			if ( text.Length + (space ? 1 : 0) + (pair ? 2 : 1) > 48 ) break;
			if ( space ) text.Append( ' ' );
			space = false;
			text.Append( ch );
			if ( pair ) text.Append( value[++i] );
		}
		return text.ToString();
	}

	CircuitPorts ports;
	bool dynamicPorts;

	/// <summary>
	/// This component's ports, declared by <see cref="DefinePorts"/> on first use.
	/// </summary>
	public CircuitPorts Ports
	{
		get
		{
			if ( ports is null )
			{
				ports = new CircuitPorts();
				DefinePorts( ports );
				dynamicPorts = this is CircuitMultiGate;
			}

			if ( !dynamicPorts ) return ports;
			if ( this is CircuitMultiGate multi ) multi.Configure( ports );
			return ports;
		}
	}

	/// <summary>
	/// The wires feeding this component's inputs. Saved, so dupes and saves keep them.
	/// </summary>
	[Property, Hide]
	public List<CircuitWire> Wires { get; set; } = new();

	/// <summary>
	/// Which catalogue entry this component was made from, so tools can copy it. Set by the spawner.
	/// </summary>
	[Property, Hide]
	public string CatalogId
	{
		get => catalogId;
		set
		{
			catalogId = value;
			CircuitFormat = 2;
		}
	}

	string catalogId;

	// Never serialized. Fresh placement proves its own factory result. Other instances
	// get one compatibility check, including when no definition is installed yet.
	CircuitCatalogEntry extensionRegistration;
	bool extensionChecked;

	public bool BindFreshExtension( CircuitCatalogEntry entry )
	{
		if ( !Networking.IsHost || extensionChecked || GameObject.Enabled ||
			entry is null || !entry.IsExtension || entry.Id != CatalogId ||
			CircuitExtensions.Find( CatalogId ) != entry ) return false;
		extensionChecked = true;
		extensionRegistration = entry;
		return true;
	}

	public bool MatchesExtension( CircuitCatalogEntry entry ) =>
		entry is not null && extensionRegistration == entry && CatalogId == entry.Id &&
		CircuitExtensions.Find( entry.Id ) == entry;

	// Assigned with the catalogue entry, so a fresh component's zero default is never the saved version.
	[Property, Hide]
	public int CircuitFormat { get; set; }

	/// <summary>
	/// Wire displays this line of live port values. The host sends
	/// it only to players whose tool watches this component (<see cref="CircuitHostHooks.Watch"/>).
	/// </summary>
	public string Readout { get; set; }

	/// <summary>
	/// Whether <see cref="Think"/> should run every tick (timers, pulses, delays).
	/// </summary>
	public virtual bool Thinks => false;

	/// <summary>
	/// Another addon's part states the nameplate modelled into its casing, in the space of its root model:
	/// x is the recess floor, y across, z up. Circuit's own casings need no statement.
	/// </summary>
	public virtual Vector3 NameplateCentre => default;

	/// <summary>The nameplate's clear width and height. Zero means no nameplate, and so no name tag.</summary>
	public virtual Vector2 NameplateSize => default;

	/// <summary>Degrees the recess leans back, so that it faces up as well as out. Zero faces straight along x.</summary>
	public virtual float NameplatePitch => 0f;

	/// <summary>
	/// Whether any output is native (a stock Sandbox signal), so the host re-sends it every tick.
	/// </summary>
	public virtual bool EmitsNative
	{
		get
		{
			// The host's sweep asks every part: no foreach, as each one allocates in a script.
			var outputs = Ports.Outputs;
			for ( var i = 0; i < outputs.Count; i++ )
			{
				if ( outputs[i].Native ) return true;
			}

			return false;
		}
	}

	/// <summary>
	/// Declare the inputs and outputs here, in display order.
	/// </summary>
	protected virtual void DefinePorts( CircuitPorts ports ) { }

	/// <summary>
	/// Read the inputs and set the outputs. Runs on the host when an input changed.
	/// </summary>
	protected virtual void Evaluate() { }

	/// <summary>
	/// Runs on the host once per tick when <see cref="Thinks"/> is true.
	/// </summary>
	protected virtual void Think( float delta ) { }

	// Only host-generated instrument readings. Never send PIN digits, private text or entity identifiers.
	[Sync( SyncFlags.FromHost ), Hide]
	public string FieldText { get; set; } = "";
	double nextSample;
	public void RunEvaluate()
	{
		Evaluate();
		if ( !Networking.IsHost ) return;
		if ( this is CircuitConstant c ) FieldText = c.Secret ? CircuitSecrets.Stars : $"{c.Value:0.###}";
		else if ( this is CircuitNumpadOutput key ) FieldText = $"{key.Pad}   {(key.On ? "ON" : "OFF")}";
		else if ( this is CircuitWeight ) FieldText = $"{Output( "Mass" ).Number:0.##}";
		else if ( this is CircuitHydraulicController actuator )
			FieldText = actuator.Driving && Output( "Count" ).Number > 0 ? $"{actuator.Length:0.#}" : "IDLE";
	}

	/// <summary>
	/// Runs <see cref="Think"/> for one tick of <paramref name="delta"/> seconds. Called by the host's CircuitSystem.
	/// </summary>
	public void RunThink( float delta )
	{
		Think( delta );
		if ( this is CircuitChipComponent || !Networking.IsHost || Time.NowDouble < nextSample ) return;
		nextSample = Time.NowDouble + 0.2;
		var read = CircuitField.Reading( this );
		if ( read is not null && read != FieldText ) FieldText = read;
	}

	/// <summary>
	/// Runs on the host when another component sends <paramref name="value"/> in
	/// <paramref name="slot"/> on the channel this one joined (see <see cref="CircuitHostHooks.Join"/>).
	/// </summary>
	public virtual void Hear( string channel, string slot, CircuitValue value ) { }

	/// <summary>Host: this part sets a PIN, itself or through other parts. <c>CircuitPinFeeds</c> keeps it.</summary>
	public bool FeedsPin { get; set; }

	/// <summary>What the host last saw of this part's wires. <c>CircuitPinFeeds</c> keeps both.</summary>
	public string PinWireKey { get; set; }
	public bool PinWired { get; set; }

	/// <summary>
	/// Whether <paramref name="caller"/> may change this part's settings. Sandbox lets whoever has access to
	/// an object edit them, so while the part feeds a PIN the host also asks who it is.
	/// </summary>
	public bool MayEditSettings( Connection caller ) => !FeedsPin || OwnerOrHost( caller );

	/// <summary>Whether <paramref name="caller"/> may change the wires of <paramref name="input"/>: a PIN, or any
	/// input of a part that feeds one, takes them from the owner or the server host only.</summary>
	public bool MayRewire( Connection caller, string input ) =>
		(!FeedsPin && !CircuitSecrets.IsPin( this, input )) || OwnerOrHost( caller );

	/// <summary>Someone has owned this part. Sandbox names no owner while that player is away, and gives the
	/// part back when they return, so until then only the host changes it. Synced so that a saved game keeps it.</summary>
	[Sync( SyncFlags.FromHost )]
	public bool HadOwner { get; set; }

	// A door fitted to the map has no owner; its installer stands in. Outside a request the caller is the host.
	protected bool OwnerOrHost( Connection caller )
	{
		if ( !Networking.IsHost || caller is null || caller.IsHost ) return true;
		if ( this is CircuitDoorDevice door && door.MapInstaller != Guid.Empty ) return caller.Id == door.MapInstaller;
		var owner = Owner;
		if ( owner is null ) return !HadOwner;
		HadOwner = true;
		return caller == owner;
	}

	/// <summary>
	/// The player who owns this component's object (its Ownable), or null.
	/// </summary>
	public Connection Owner => GetComponentInParent<Ownable>( true )?.Owner;

	/// <summary>
	/// The value of an input, or null when there's no such input.
	/// </summary>
	public CircuitValue Input( string id ) => Ports.FindInput( id )?.Value;

	/// <summary>
	/// The value of an output, or null when there's no such output.
	/// </summary>
	public CircuitValue Output( string id ) => Ports.FindOutput( id )?.Value;

	/// <summary>
	/// The ids of the wired inputs, comma separated (",A,B,"), set by the host whenever wires change.
	/// <see cref="Wires"/> isn't synced after spawn, so clients ask this instead (<see cref="IsWired"/>).
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string WiredInputs { get; set; } = "";

	/// <summary>
	/// The object id of each distinct live source of this component's wires, space separated, set
	/// by the host whenever wires change. The client's wire drawer draws one line from each listed
	/// source to here; a wire is data and no object carries it. Empty when nothing feeds this
	/// component. A component at the wire cap (64) carries about 2.4 KB.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string WireSources { get; set; } = "";

	/// <summary>One sourceId:paint per live wire, including plain siblings. Empty uses WireSources.</summary>
	[Sync( SyncFlags.FromHost )]
	public string WirePaints { get; set; } = "";

	/// <summary>Invalidate pending edits even when a replacement uses the same ports.</summary>
	[Sync( SyncFlags.FromHost )]
	public int WireRevision { get; set; }

	/// <summary>
	/// Every wire touching this component, as the wire tool's markers, listing line and settings
	/// pane read them (see <see cref="CircuitWireEnds"/>): one item per wire, space separated —
	/// <c>in:&lt;input&gt;=&lt;sourceId&gt;/&lt;output&gt;</c> for wires arriving into an input
	/// here and <c>out:&lt;output&gt;=&lt;targetId&gt;/&lt;input&gt;</c> for wires leaving an
	/// output of this component. Set by the host whenever wires change, at most
	/// <see cref="CircuitWireEnds.Max"/> ends per direction, so an output port can show that it
	/// has wires (a plain input can already from <see cref="WiredInputs"/>).
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string WireEnds { get; set; } = "";

	/// <summary>One input=mode per combined port. Missing ports are single.</summary>
	[Sync( SyncFlags.FromHost )]
	public string WireModes { get; set; } = "";

	/// <summary>The kinds that outputs taking any value carry now (<see cref="CircuitOutputKinds"/>). Set by the host.</summary>
	[Sync( SyncFlags.FromHost )]
	public string OutputKinds { get; set; } = "";

	/// <summary>
	/// The kind of value <paramref name="output"/> carries, the same on every machine: an If or a Select has the
	/// kind of what it passes on. Null while that has no value yet, comes from a Secret, or without such an output.
	/// </summary>
	public CircuitType? CarriedKind( string output )
	{
		var port = Ports.FindOutput( output );
		if ( port is null ) return null;
		if ( !port.Any ) return port.Type;
		var kind = CircuitOutputKinds.Find( OutputKinds, port.Id );
		if ( kind < 0 ) return null;
		return (CircuitType)kind;
	}

	public int InputMode( string input )
	{
		if ( string.IsNullOrEmpty( input ) ) return CircuitCombine.Single;
		if ( Networking.IsHost ) return WireInto( input )?.Combine ?? CircuitCombine.Single;
		if ( string.IsNullOrEmpty( WireModes ) ) return CircuitCombine.Single;
		foreach ( var item in WireModes.Split( ' ' ) )
		{
			if ( item.Length != input.Length + 2 || item[input.Length] != '=' ||
				!item.StartsWith( input, StringComparison.OrdinalIgnoreCase ) ) continue;
			var mode = item[input.Length + 1] - '0';
			if ( mode >= CircuitCombine.Any && mode <= CircuitCombine.Last ) return mode;
		}
		return CircuitCombine.Single;
	}

	/// <summary>
	/// Whether input <paramref name="inputId"/> has a wire: from <see cref="Wires"/> on the host,
	/// from the synced <see cref="WiredInputs"/> on clients.
	/// </summary>
	public bool IsWired( string inputId )
	{
		if ( string.IsNullOrEmpty( inputId ) ) return false;
		if ( Networking.IsHost ) return WireInto( inputId ) is not null;

		return (WiredInputs ?? "").Contains( "," + inputId + ",", StringComparison.OrdinalIgnoreCase );
	}

	/// <summary>
	/// The <see cref="WiredInputs"/> text for the current <see cref="Wires"/>.
	/// </summary>
	public string ListWiredInputs()
	{
		if ( Wires.Count == 0 ) return "";

		var ids = new List<string>();
		foreach ( var wire in Wires )
		{
			if ( wire is not null && !string.IsNullOrEmpty( wire.Input ) && !ids.Contains( wire.Input ) ) ids.Add( wire.Input );
		}

		return ids.Count == 0 ? "" : "," + string.Join( ",", ids ) + ",";
	}

	/// <summary>
	/// The <see cref="WireSources"/> text for the current <see cref="Wires"/>: each distinct live
	/// source's object id, space separated. Host only.
	/// </summary>
	public string ListWireSources()
	{
		if ( Wires.Count == 0 ) return "";

		var ids = new List<string>();
		foreach ( var wire in Wires )
		{
			if ( wire is null || !wire.IsLive || wire.Source is null ) continue;

			var go = wire.Source.GameObject;
			if ( go is null || go.IsDestroyed ) continue;

			var id = go.Id.ToString();
			if ( !ids.Contains( id ) ) ids.Add( id );
		}

		return ids.Count == 0 ? "" : string.Join( " ", ids );
	}

	/// <summary>
	/// The wire feeding an input, or null.
	/// </summary>
	public CircuitWire WireInto( string inputId )
	{
		for ( var i = 0; i < Wires.Count; i++ )
		{
			var wire = Wires[i];
			if ( wire is not null && string.Equals( wire.Input, inputId, StringComparison.OrdinalIgnoreCase ) ) return wire;
		}

		return null;
	}

	/// <summary>
	/// Puts a delivered value into an input, converted to the input's kind. Returns whether the
	/// input changed. Called by the host's CircuitSystem; doesn't evaluate by itself.
	/// <paramref name="source"/> is the part it came from, which may see a player this one can't.
	/// </summary>
	public bool Accept( string inputId, CircuitValue value ) => Accept( inputId, value, null );

	/// <summary>The same, told which part it came from: that part may see a player this one can't.</summary>
	public bool Accept( string inputId, CircuitValue value, CircuitComponent source )
	{
		// Native signal setters (including expandable gates) must not replace a
		// named reduction with an individual reading. Singles keep their fast path.
		if ( !string.IsNullOrEmpty( WireModes ) && InputMode( inputId ) != CircuitCombine.Single ) return false;
		var port = Ports.FindInput( inputId );
		if ( port is null || value is null ) return false;

		var converted = port.Any ? value : CircuitSight.Convert( source, this, value, port.Type );
		if ( converted is null || port.Value.Same( converted ) ) return false;

		port.Value = converted;
		return true;
	}

	/// <summary>
	/// Sends every Number and Bool output that has a stock Sandbox wire to it again. Sandbox inputs
	/// such as thrusters act on each delivery, so the host repeats this every tick for the components
	/// it knows are linked; outputs nobody wired are skipped (a change still emits at once, see
	/// <see cref="Set(string, CircuitValue)"/>). Returns whether any output was linked.
	/// </summary>
	public bool EmitNative()
	{
		var linked = false;
		var outputs = Ports.Outputs;
		for ( var i = 0; i < outputs.Count; i++ )
		{
			var port = outputs[i];
			if ( !port.Native ) continue;

			var output = NativeOutput( port.Id );
			if ( output?.Connections is null || output.Connections.Count == 0 ) continue;

			linked = true;
			Emit( port );
		}

		return linked;
	}

	/// <summary>
	/// Whether any native output has a stock Sandbox wire to it.
	/// </summary>
	public bool NativeLinked()
	{
		var outputs = Ports.Outputs;
		for ( var i = 0; i < outputs.Count; i++ )
		{
			var port = outputs[i];
			if ( !port.Native ) continue;

			var output = NativeOutput( port.Id );
			if ( output?.Connections is not null && output.Connections.Count > 0 ) return true;
		}

		return false;
	}

	/// <summary>
	/// Every port and its value on one line: "A = 1, B = 2 → Out = 3".
	/// </summary>
	public virtual string Describe()
	{
		var inputs = string.Join( ", ", Ports.Inputs.Select( x => $"{x.Id} = {CircuitSecrets.Shown( this, x )}" ) );
		var outputs = string.Join( ", ", Ports.Outputs.Select( x => $"{x.Id} = {CircuitSecrets.Shown( this, x )}" ) );
		if ( inputs.Length == 0 ) return outputs;
		if ( outputs.Length == 0 ) return inputs;

		return inputs + " → " + outputs;
	}

	/// <summary>
	/// Sends <paramref name="text"/> as this component's readout to <paramref name="viewer"/> only
	/// on the host's readout tick. Each machine retains only its own viewer's readout.
	/// </summary>
	public void SendReadout( Connection viewer, string text )
	{
		if ( !Networking.IsHost || viewer is null ) return;

		if ( viewer == Connection.Local )
		{
			Readout = text;
			return;
		}

		using ( Rpc.FilterInclude( viewer ) )
		{
			ShowReadout( text );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowReadout( string text )
	{
		// The host receives its own readout directly, never through a guest broadcast.
		if ( !Networking.IsHost ) Readout = text;
	}

	/// <summary>
	/// An input as a number (Bool inputs read 1 or 0).
	/// </summary>
	protected double Number( string id ) => Read( id, CircuitType.Number )?.Number ?? 0;

	// A typed port already holds its kind. Only a port that takes any value converts here.
	CircuitValue Read( string id, CircuitType type )
	{
		var port = Ports.FindInput( id );
		if ( port is null || !port.Any || port.Value.Type == type ) return port?.Value;
		return port.Value.To( type );
	}

	/// <summary>The value wired into a setting's input, else the setting itself. The part keeps its own limits.</summary>
	protected double SettingNumber( string id, double fallback ) => Replaced( id ) ? Number( id ) : fallback;

	/// <summary>The value wired into a setting's input, else the setting itself. The part keeps its own limits.</summary>
	protected float SettingNumber( string id, float fallback ) => Replaced( id ) ? (float)Number( id ) : fallback;

	/// <summary>The value wired into a setting's input, else the setting itself.</summary>
	protected bool SettingBool( string id, bool fallback ) => Replaced( id ) ? Bool( id ) : fallback;

	/// <summary>The value wired into a setting's input, else the setting itself.</summary>
	protected string SettingText( string id, string fallback ) => Replaced( id ) ? Text( id ) : fallback;

	/// <summary>The value wired into a setting's input, else the setting itself.</summary>
	protected Vector3 SettingVector( string id, Vector3 fallback ) => Replaced( id ) ? Vector( id ) : fallback;

	// Input values live on the host. A client keeps showing the setting unless the part syncs the result.
	bool Replaced( string id ) => Networking.IsHost && IsWired( id );

	/// <summary>Whether this part is a filter that lets <paramref name="candidate"/> through. Host only.</summary>
	public virtual bool FilterPasses( GameObject candidate ) => false;

	/// <summary>
	/// Whether the filter wired into input <paramref name="id"/> lets <paramref name="candidate"/> through:
	/// true when nothing is wired, false when the wire brings no filter. Host only.
	/// </summary>
	protected bool FilterAllows( string id, GameObject candidate ) =>
		!IsWired( id ) || CircuitFilters.Passes( Input( id )?.Entity, candidate );

	/// <summary>
	/// An input as on or off.
	/// </summary>
	protected bool Bool( string id ) => Input( id )?.IsOn ?? false;

	/// <summary>
	/// A String input.
	/// </summary>
	protected string Text( string id ) => Read( id, CircuitType.String )?.Text ?? "";

	/// <summary>
	/// A Vector input.
	/// </summary>
	protected Vector3 Vector( string id ) => Read( id, CircuitType.Vector )?.Vector ?? Vector3.Zero;

	/// <summary>
	/// An Angle input.
	/// </summary>
	protected Angles Angle( string id ) => Read( id, CircuitType.Angle )?.Angle ?? Angles.Zero;

	/// <summary>
	/// Sets an output. When the value changed, the host delivers it down the output's wires.
	/// </summary>
	protected void Set( string id, CircuitValue value ) => Store( Ports.FindOutput( id ), value );

	void Store( CircuitPort port, CircuitValue value )
	{
		if ( port is null || value is null ) return;

		var converted = port.Any ? value : value.Strict( port.Type );
		if ( port.Value.Same( converted ) ) return;

		port.Value = converted;
		Emit( port );
		CircuitHost.Hooks().OutputChanged( this, port );
	}

	/// <summary>
	/// Sets a Number (or Bool) output. An unchanged number allocates nothing.
	/// </summary>
	protected void Set( string id, double value )
	{
		var port = Ports.FindOutput( id );
		if ( port is null ) return;
		if ( port.Type == CircuitType.Number && double.IsFinite( value ) && port.Value.Number == value ) return;

		Store( port, CircuitValue.Of( value ) );
	}

	/// <summary>
	/// Sets a Bool (or Number) output. An unchanged value allocates nothing.
	/// </summary>
	protected void Set( string id, bool value )
	{
		var port = Ports.FindOutput( id );
		if ( port is null ) return;
		if ( port.Type == CircuitType.Bool && port.Value.Number == (value ? 1 : 0) ) return;

		Store( port, CircuitValue.Of( value ) );
	}

	/// <summary>
	/// Sets a String output.
	/// </summary>
	protected void Set( string id, string value ) => Set( id, CircuitValue.Of( value ) );

	/// <summary>
	/// Sets a Vector output. An unchanged vector allocates nothing.
	/// </summary>
	protected void Set( string id, Vector3 value )
	{
		var port = Ports.FindOutput( id );
		if ( port is null ) return;
		if ( port.Type == CircuitType.Vector && float.IsFinite( value.x ) && float.IsFinite( value.y ) && float.IsFinite( value.z ) && port.Value.Vector == value ) return;

		Store( port, CircuitValue.Of( value ) );
	}

	/// <summary>
	/// Sets an Angle output.
	/// </summary>
	protected void Set( string id, Angles value ) => Set( id, CircuitValue.Of( value ) );

	/// <summary>
	/// For the setter of a native <c>[SignalInput]</c> property: a stock Sandbox wire delivered a number.
	/// </summary>
	protected void Receive( string id, float value ) => Receive( id, CircuitValue.Of( (double)value ) );

	/// <summary>
	/// For the setter of a native <c>[SignalInput]</c> property: a stock Sandbox wire delivered on or off.
	/// </summary>
	protected void Receive( string id, bool value ) => Receive( id, CircuitValue.Of( value ) );

	void Receive( string id, CircuitValue value )
	{
		if ( Accept( id, value ) ) CircuitHost.Hooks().InputChanged( this );
	}

	/// <summary>
	/// Asks the host to evaluate this component again, for a setting that changed. Does nothing
	/// on clients or while the component isn't live.
	/// </summary>
	protected void Refresh()
	{
		if ( Networking.IsHost ) CircuitHost.Hooks().InputChanged( this );
	}

	/// <summary>
	/// Whether this component may run one physics query (a trace or a search) this tick, under its
	/// owner's and the server's per-tick budget. Counts it when allowed. Call from <see cref="Think"/>;
	/// when refused, keep the outputs as they are.
	/// </summary>
	protected bool MayQuery() => CircuitHost.Hooks().Query( this );

	/// <summary>
	/// Whether something rate limited to <paramref name="perSecond"/> times a second, last done at
	/// <paramref name="last"/>, may be done again at <paramref name="now"/> (0 or less: always; a
	/// clock that went back, after a map change, allows it at once).
	/// </summary>
	protected static bool RateDue( double last, double now, double perSecond ) => perSecond <= 0 || now - last >= 1.0 / perSecond || now < last;

	/// <summary>
	/// <paramref name="value"/> clamped to <paramref name="min"/>…<paramref name="max"/>, or
	/// <paramref name="fallback"/> when it isn't a real number.
	/// </summary>
	protected static float Clean( float value, float min, float max, float fallback )
	{
		return float.IsFinite( value ) ? Math.Clamp( value, min, max ) : fallback;
	}

	/// <summary>
	/// The Sandbox signal output mirroring the native output <paramref name="id"/>. Components with
	/// native outputs override this. It's a method, not a stored delegate, because the script host
	/// won't run a component's lambda from another script file.
	/// </summary>
	protected virtual SignalOutput NativeOutput( string id ) => null;

	void Emit( CircuitPort port )
	{
		if ( !Networking.IsHost || !port.Native ) return;

		var output = NativeOutput( port.Id );
		if ( output is null ) return;

		if ( port.Type == CircuitType.Bool ) output.Emit( this, port.Value.IsOn );
		else output.Emit( this, (float)(port.Any ? port.Value.To( CircuitType.Number ) : port.Value).Number );
	}

	CircuitLookPanels panelPool;

	/// <summary>Local activation stamp. No saved or replicated presentation state.</summary>
	public int FirstPanelRefresh { get; private set; }

	protected override void OnEnabled()
	{
		base.OnEnabled();

		if ( Networking.IsHost && !extensionChecked )
		{
			// Claim the attempt before calling addon code, even on rejection or re-entry.
			extensionChecked = true;
			var entry = CircuitCatalog.IsExcluded( CatalogId ) ? null : CircuitExtensions.Find( CatalogId );
			if ( entry is not null )
			{
				if ( CircuitExtensions.MatchesRestored( entry, this ) ) extensionRegistration = entry;
				if ( !this.IsValid() || GameObject.IsDestroyed || !Active ) return;
			}
		}

		// The client drawer reads synced WirePaints or WireSources ids against this machine's objects.
		CircuitWireRegistry.Register( this );
		// The client panel pool draws parts' names and screens' faces near the camera.
		panelPool = CircuitLookPanels.Ensure( GameObject.Scene );
		CircuitHelpDriver.Ensure( GameObject.Scene );
		if ( panelPool.IsValid() ) FirstPanelRefresh = panelPool.NextRefresh;
		// Every part wears a name board.
		CircuitLabelScreens.Ensure( GameObject.Scene );
		if ( Networking.IsHost ) CircuitHost.Hooks().Attached( this );
	}

	protected override void OnDisabled()
	{
		if ( panelPool.IsValid() ) panelPool.Retire( GameObject.Id, Id );
		panelPool = null;
		CircuitWireRegistry.Forget( this );
		if ( Networking.IsHost ) CircuitHost.Hooks().Detach( this );

		base.OnDisabled();
	}
}
