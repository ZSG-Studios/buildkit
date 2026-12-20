using Sandbox.UI;

/// <summary>
/// Places non-gate Circuit components on a surface: welded to the prop it's
/// placed on, or frozen on the world. Secondary fire copies an existing component's kind and
/// settings, so the next one placed matches it. The component list is a searchable sheet.
/// <para>
/// A thin shell over <see cref="CircuitPlacer"/>, the placing behaviour it shares with the gate
/// tool. It derives from ToolMode directly so Sandbox's tool menu lists it: the two tools once
/// shared a hidden base class, and its [HiddenToolMode] marker (inherited, like every class
/// attribute) had the menu filter both of them out of the Circuit group.
/// </para>
/// </summary>
[Title( "#circuit.tool.spawn.name" )]
[Icon( "widgets" )]
[ClassName( "circuit_spawn" )]
[Group( "#circuit.group" )]
public sealed class CircuitSpawnTool : ToolMode, ICustomSettingsSheet
{
	readonly CircuitPlacer place = new CircuitPlacer( false );
	CircuitPlaceHooks hooks;

	/// <summary>
	/// The shared placing behaviour, for tests and the settings sheet.
	/// </summary>
	public CircuitPlacer Place => place;

	/// <summary>
	/// The catalogue id of what primary fire places.
	/// </summary>
	[Property, Title( "#circuit.setting.component" )]
	public string Entry { get => place.Entry; set => place.Entry = value; }

	/// <summary>
	/// Settings copied from a placed component with secondary fire, as JSON. Only the component's
	/// player-editable settings are applied, on the host.
	/// </summary>
	[Property, Hide]
	public string Settings { get => place.Settings; set => place.Settings = value; }

	/// <summary>
	/// The description shown in the tool picker.
	/// </summary>
	public override string Description => "#circuit.tool.spawn.description";

	/// <summary>
	/// Whether this tool only offers gates (it doesn't).
	/// </summary>
	public bool GatesOnly => place.GatesOnly;

	/// <summary>
	/// The entries this tool offers, in menu order.
	/// </summary>
	public IEnumerable<CircuitCatalogEntry> Choices => place.Choices;

	/// <summary>
	/// The entry primary fire places, or null when <see cref="Entry"/> isn't one this tool offers.
	/// </summary>
	public CircuitCatalogEntry Chosen => place.Chosen;

	/// <summary>
	/// Whether this tool offers the entry <paramref name="id"/>.
	/// </summary>
	public bool Offers( string id ) => place.Offers( id );

	/// <summary>
	/// Chooses what primary fire places, and forgets copied settings that belonged to something else.
	/// </summary>
	public void Choose( string id ) => place.Choose( id );

	/// <summary>
	/// The reload hint: Reset settings while settings copied with secondary fire apply, else none.
	/// </summary>
	public string ResetHint => place.ResetHint;

	/// <summary>
	/// Drops copied settings, so the next placement uses the entry's defaults.
	/// </summary>
	public void ResetSettings() => place.ResetSettings();

	/// <summary>
	/// The searchable component list.
	/// </summary>
	public void BuildSettingsSheet( Panel body ) => place.BuildSettingsSheet( body );

	protected override void OnEnabled()
	{
		base.OnEnabled();
		NormalizeRestoredChoice( place );
	}

	/// <summary>Maps a saved pre-split gate selection to Button without carrying over its gate settings.</summary>
	public static void NormalizeRestoredChoice( CircuitPlacer place )
	{
		if ( CircuitCatalog.Find( place.Entry )?.IsGate == true ) place.Choose( "input.button" );
	}

	string ReadPrimaryHint() => "#circuit.hint.place";
	string ReadSecondaryHint() => "#circuit.hint.copy";
	string ReadReloadHint() => ResetHint;
	bool ForwardFireToolAction( ToolInput input ) => FireToolAction( input );
	bool ForwardCanTarget( ToolMode.SelectionPoint point ) => CanTarget( point );
	void ForwardApply( Component component, string settings ) => ApplyConfiguration( component, settings );
	void ForwardSetOwner( GameObject go ) => SetOwner( go );
	void ForwardTrack( GameObject go ) => Track( go );
	void ForwardUndo( GameObject go, string title ) => AddUndoObject( go, title );
	void ForwardPost( ToolInput input ) => FirePostToolAction( input );

	protected override void OnStart()
	{
		base.OnStart();

		RegisterAction( ToolInput.Primary, ReadPrimaryHint, OnPlace );
		RegisterAction( ToolInput.Secondary, ReadSecondaryHint, OnCopy );
		RegisterAction( ToolInput.Reload, ReadReloadHint, ResetSettings );
	}

	/// <summary>
	/// Valid over any surface the player may build on while the chosen entry exists. Draws the
	/// placement ghost where primary fire would put the component, tinted valid or invalid.
	/// </summary>
	public override void OnControl()
	{
		var select = TraceSelect();
		IsValidState = place.Validity( select );

		base.OnControl();

		place.Ghost( this, select, IsValidState );
	}

	/// <summary>
	/// Places this tool's chosen entry at the surface under the crosshair.
	/// </summary>
	void OnPlace()
	{
		var select = place.Placement( this );
		if ( !select.IsValid() ) return;

		Spawn( select, Entry, Settings );
		ShootEffects( select );
	}

	/// <summary>
	/// Copies the aimed component's kind and settings when this tool offers it.
	/// </summary>
	void OnCopy() => place.Copy( this );

	/// <summary>
	/// Places <paramref name="entryId"/> at <paramref name="point"/> on the host, with the copied
	/// <paramref name="settings"/> (only the component's player-editable ones are applied).
	/// </summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Spawn( ToolMode.SelectionPoint point, string entryId, string settings )
	{
		place.Spawn( point, entryId, settings, Wiring() );
	}

	/// <summary>
	/// The ToolMode members the shared placer can't reach on its own, built once against this tool.
	/// </summary>
	CircuitPlaceHooks Wiring()
	{
		if ( hooks is not null ) return hooks;

		hooks = new CircuitPlaceHooks();
		hooks.FireToolAction = ForwardFireToolAction;
		hooks.CanTarget = ForwardCanTarget;
		hooks.Apply = ForwardApply;
		hooks.SetOwner = ForwardSetOwner;
		hooks.Track = ForwardTrack;
		hooks.Undo = ForwardUndo;
		hooks.Post = ForwardPost;
		return hooks;
	}
}
