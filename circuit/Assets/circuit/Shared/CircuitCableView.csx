/// <summary>A target's routed wires, sent to every player. <see cref="CircuitWireScene"/> draws them.</summary>
[Hide]
public sealed class CircuitCableView : Component
{
	List<CircuitWire> paths = new();

	/// <summary>Every change arrives as a new list, on the host and on clients.</summary>
	[Property] public List<CircuitWire> Paths
	{
		get => paths;
		set
		{
			paths = value ?? new List<CircuitWire>();
			CircuitWireRegistry.State().Routes++;
		}
	}

	/// <summary>A live wire with a route this machine can draw, visible or not.</summary>
	public static bool Drawable( CircuitWire wire ) => wire is not null && wire.IsLive && wire.Route?.Points is not null && wire.Route.Points.Count <= 16;

	public static string Snapshot( CircuitComponent part ) => $"{part.Id:N}/{part.WireRevision}/{part.WireEnds}";

	// Legacy input-only calls must never pick a sibling on a combined input.
	static CircuitWire FindWire( CircuitComponent part, string input, CircuitComponent source, string output )
	{
		if ( (source is null) != (output is null) ) return null;
		CircuitWire found = null;
		foreach ( var wire in part.Wires )
		{
			if ( wire is null || !string.Equals( wire.Input, input, StringComparison.OrdinalIgnoreCase ) ) continue;
			if ( source is not null && (wire.Source != source || wire.Output != output) ) continue;
			if ( found is not null ) return null;
			found = wire;
		}
		return found;
	}

	// The tool checks access on both ends and all supports before calling.
	// Replace the route only. The wire and its undo identity stay intact.
	public static bool SetRoute( CircuitComponent part, string input, string snapshot, CircuitRoute route, CircuitComponent source = null, string output = null )
	{
		if ( !Networking.IsHost || !part.IsValid() || part.GameObject.IsDestroyed || Snapshot( part ) != snapshot ||
			route?.Points is null || route.Points.Count > 16 || !float.IsFinite( route.Width ) ||
			route.Width < 0.05f || route.Width > 0.8f ) return false;
		var wire = FindWire( part, input, source, output );
		if ( wire is null || !wire.IsLive ) return false;
		var copy = new CircuitRoute { Paint = wire.Route?.Paint ?? 0, Visible = route.Visible, Width = route.Width };
		foreach ( var bend in route.Points )
		{
			if ( bend is null || !CircuitPlacement.IsFinite( bend.Offset ) ) return false;
			if ( !bend.Fixed && (!bend.Anchor.IsValid() || bend.Anchor.IsDestroyed || bend.Anchor.Scene != part.Scene) ) return false;
			copy.Points.Add( new CircuitBend { Anchor = bend.Fixed ? null : bend.Anchor, Offset = bend.Offset, Fixed = bend.Fixed } );
		}
		wire.Route = copy;
		part.WireRevision++;
		var view = part.GameObject.GetComponent<CircuitCableView>( true );
		if ( !view.IsValid() ) view = part.GameObject.AddComponent<CircuitCableView>();
		view.Rebuild( part );
		return true;
	}

	public static bool SetVisibility( CircuitComponent part, string input, string snapshot, bool visible, CircuitComponent source = null, string output = null )
	{
		if ( !Networking.IsHost || !part.IsValid() || part.GameObject.IsDestroyed || Snapshot( part ) != snapshot ) return false;
		var wire = FindWire( part, input, source, output );
		if ( wire is null || !wire.IsLive ) return false;
		if ( wire.Route is null ) wire.Route = new CircuitRoute();
		wire.Route.Visible = visible;
		part.WireRevision++;
		var view = part.GameObject.GetComponent<CircuitCableView>( true );
		if ( !view.IsValid() ) view = part.GameObject.AddComponent<CircuitCableView>();
		view.Rebuild( part );
		return true;
	}

	public void Rebuild( CircuitComponent part )
	{
		Paths = part.Wires.Where( w => w?.Route?.Custom == true && w.IsLive ).ToList();
		if ( GameObject.Network.Active ) GameObject.Network.Refresh( this );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();
		var state = CircuitWireRegistry.State();
		if ( !state.Views.Contains( this ) ) state.Views.Add( this );
		state.Routes++;
	}

	protected override void OnStart()
	{
		base.OnStart();
		if ( !Scene.IsEditor ) CircuitWireScene.Ensure( Scene );
	}

	protected override void OnDisabled()
	{
		var state = CircuitWireRegistry.State();
		state.Views.Remove( this );
		state.Routes++;
		base.OnDisabled();
	}
}
