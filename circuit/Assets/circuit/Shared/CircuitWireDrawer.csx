//
// One client-side drawer for every Circuit wire in the scene.
//

/// <summary>
/// Draws every Circuit wire as a line from each of a component's live sources to the component,
/// the way the old per-wire beams did — but from one component for the whole scene instead of one
/// OnUpdate per wire, and only for components near the camera. The wire is data: a target carries
/// its sources in the synced <see cref="CircuitComponent.WireSources"/> (object ids, space
/// separated), and this drawer turns them into objects through <see cref="CircuitWireRegistry"/>.
/// <para>
/// Per frame it re-tests at most <see cref="RefreshPerFrame"/> components against
/// <see cref="CircuitView.Near"/> (round robin, so a big server walks all of them over a few
/// frames), re-parses a component's sources only when the string changed, draws at most
/// <see cref="MaxBeamsPerFrame"/> lines, and never caches an unresolved id as a miss (an object
/// that hasn't reached this machine yet is retried). On a machine without a view (a dedicated
/// server) it draws nothing.
/// </para>
/// </summary>
public sealed class CircuitWireDrawer : Component
{
	/// <summary>
	/// The drawer object's name.
	/// </summary>
	public const string ObjectName = "circuit_wire_drawer";

	/// <summary>
	/// How many components are tested against <see cref="CircuitView.Near"/> per frame.
	/// </summary>
	public const int RefreshPerFrame = 256;

	/// <summary>
	/// The most lines drawn per frame (a big hub spills over into the next frames' slice).
	/// </summary>
	public const int MaxBeamsPerFrame = 2000;

	readonly Dictionary<Guid, string> parsed = new();
	readonly Dictionary<Guid, List<Guid>> sourceIds = new();
	readonly List<GameObject> targets = new();
	int registryStamp = -1;
	int cursor;

	/// <summary>
	/// The scene's drawer, made if there isn't one. On a machine without a view (a dedicated
	/// server) it does nothing: its update returns at once while there is no camera.
	/// </summary>
	public static CircuitWireDrawer Ensure( Scene scene )
	{
		if ( scene is null ) return null;

		var existing = scene.GetAll<CircuitWireDrawer>().FirstOrDefault();
		if ( existing.IsValid() ) return existing;

		var go = new GameObject( true, ObjectName );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		go.Tags.Add( "circuit_drawer" );
		return go.AddComponent<CircuitWireDrawer>();
	}

	protected override void OnDestroy()
	{
		var registry = CircuitWireRegistry.State();
		if ( registry.Drawer == this ) registry.Drawer = null;
		targets.Clear();
		base.OnDestroy();
	}

	protected override void OnUpdate()
	{
		if ( Game.ActiveScene?.Camera is null || !CircuitWirePrefs.State().WantsWires ) return;

		var budget = MaxBeamsPerFrame;
		var registry = CircuitWireRegistry.State();

		// The walk list follows the registry (cheap to rebuild when something registered or left);
		// a rebuild also drops the parse caches, so entries for gone components don't linger.
		if ( registryStamp != registry.Revision )
		{
			registryStamp = registry.Revision;
			parsed.Clear();
			sourceIds.Clear();
			targets.Clear();
			foreach ( var go in registry.Objects.Values )
			{
				if ( go.IsValid() ) targets.Add( go );
			}

			cursor = 0;
		}

		var total = targets.Count;
		if ( total == 0 ) return;

		var visits = Math.Min( RefreshPerFrame, total );
		for ( var i = 0; i < visits && budget > 0; i++ )
		{
			var target = targets[(cursor + i) % total];
			if ( !target.IsValid() || target.IsDestroyed ) continue;

			// Round robin over the whole set, RefreshPerFrame a frame.
			if ( !CircuitView.Near( target.WorldPosition ) ) continue;

			var component = target.Components.Get<CircuitComponent>( FindMode.EverythingInSelf );
			if ( component is null ) continue;

			var text = component.WireSources ?? "";
			var id = target.Id;
			if ( !parsed.TryGetValue( id, out var known ) || known != text )
			{
				parsed[id] = text;
				sourceIds[id] = Parse( text );
			}

			var from = target.WorldPosition;
			var list = sourceIds[id];
			for ( var j = 0; j < list.Count && budget > 0; j++ )
			{
				// An id that doesn't resolve yet (an object still reaching this machine) is skipped,
				// never cached as a miss: it is retried next frame while it is still listed.
				var source = CircuitWireRegistry.Find( list[j] );
				if ( source is null || source.IsDestroyed ) continue;

				DebugOverlay.Line( source.WorldPosition, from, CircuitLook.Accent );
				budget--;
			}
		}

		cursor = (cursor + visits) % total;
	}

	// "id id id" → ids (anything unparseable is dropped).
	static List<Guid> Parse( string text )
	{
		var ids = new List<Guid>();
		if ( string.IsNullOrEmpty( text ) ) return ids;

		foreach ( var piece in text.Split( ' ', StringSplitOptions.RemoveEmptyEntries ) )
		{
			if ( Guid.TryParse( piece, out var id ) ) ids.Add( id );
		}

		return ids;
	}
}

/// <summary>
/// When Circuit draws wires: <see cref="Mode"/> is <c>always</c> (the default), <c>with_tool</c>
/// (only while the local player holds a Circuit wire or inspect tool) or <c>never</c>. Scripts
/// can't declare console variables (no static properties, no ConsoleSystem), so this is a setting
/// a host addon sets in code rather than a <c>buildkit.circuit.wires</c> ConVar.
/// </summary>
public sealed class CircuitWirePrefsState
{
	/// <summary>
	/// <c>always</c>, <c>with_tool</c> or <c>never</c>.
	/// </summary>
	public string Mode { get; set; } = "always";

	/// <summary>
	/// How many Circuit wire/inspect tools the local player holds right now (the tools count
	/// themselves in and out).
	/// </summary>
	public int ToolsOut;

	/// <summary>
	/// Whether the drawer should draw at all.
	/// </summary>
	public bool WantsWires
	{
		get
		{
			if ( string.Equals( Mode, "never", StringComparison.OrdinalIgnoreCase ) ) return false;
			if ( string.Equals( Mode, "with_tool", StringComparison.OrdinalIgnoreCase ) ) return ToolsOut > 0;
			return true;
		}
	}
}

/// <summary>
/// Where the drawer reads its setting from.
/// </summary>
public static class CircuitWirePrefs
{
	static readonly CircuitWirePrefsState state = new();

	/// <summary>
	/// The wire-drawing setting.
	/// </summary>
	public static CircuitWirePrefsState State() => state;
}
