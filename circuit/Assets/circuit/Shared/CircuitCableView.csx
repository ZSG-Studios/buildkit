/// <summary>Local visual for opted-in wires. No networked physics objects per bend.</summary>
[Hide]
public sealed class CircuitCableView : Component
{
	[Property] public List<CircuitWire> Paths { get; set; } = new();
	readonly List<GameObject> nodes = new();
	readonly List<CircuitWire> built = new();

	public static string Snapshot( CircuitComponent part ) => $"{part.Id:N}/{part.WireRevision}/{part.WireEnds}";

	public static void ResetHeld()
	{
		var state = CircuitWireRegistry.State();
		state.HeldTime = Time.NowDouble;
		state.HeldSegments = 0;
	}

	public static bool AdmitHeld( int segments )
	{
		if ( segments < 1 || segments > 17 ) return false;
		var state = CircuitWireRegistry.State();
		if ( state.HeldTime != Time.NowDouble ) ResetHeld();
		if ( state.HeldSegments + segments > 512 ) return false;
		state.HeldSegments += segments;
		return true;
	}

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
		Release();
		Paths = part.Wires.Where( w => w?.Route?.Custom == true && w.IsLive ).ToList();
		if ( GameObject.Network.Active ) GameObject.Network.Refresh( this );
	}

	GameObject Point( Vector3 pos )
	{
		var go = new GameObject( true, "Circuit cable" );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		go.WorldPosition = pos;
		nodes.Add( go );
		return go;
	}

	void Release()
	{
		var state = CircuitWireRegistry.State();
		state.CableSegments = Math.Max( 0, state.CableSegments - nodes.Count / 2 );
		foreach ( var go in nodes ) if ( go.IsValid() ) go.Destroy();
		nodes.Clear();
		built.Clear();
	}

	protected override void OnDisabled() { Release(); base.OnDisabled(); }

	protected override void OnUpdate()
	{
		if ( Paths.Count == 0 && nodes.Count == 0 ) return;
		if ( !Scene.Camera.IsValid() || !CircuitView.Near( WorldPosition ) )
		{
			if ( nodes.Count > 0 ) Release();
			return;
		}
		var count = 0;
		var segments = 0;
		foreach ( var wire in Paths )
		{
			if ( wire is null || !wire.IsLive || wire.Route is null || !wire.Route.Visible ) continue;
			if ( wire.Route.Points is null || wire.Route.Points.Count > 16 ) continue;
			segments += wire.Route.Points.Count + 1;
			if ( count >= built.Count || built[count] != wire ) { if ( nodes.Count > 0 ) Release(); }
			count++;
		}
		if ( count != built.Count || segments * 2 != nodes.Count ) Release();
		var state = CircuitWireRegistry.State();
		var held = Time.NowDouble <= state.ToolUntil;
		var capped = nodes.Count == 0 && segments + state.CableSegments > 512;
		if ( !held && (segments == 0 || capped) ) return;
		var index = 0;
		var create = nodes.Count == 0;
		foreach ( var wire in Paths )
		{
			if ( wire is null || !wire.IsLive || wire.Route?.Points is null || wire.Route.Points.Count > 16 ) continue;
			var route = wire.Route;
			if ( !held && !route.Visible ) continue;
			if ( (!route.Visible || capped) && !AdmitHeld( route.Points.Count + 1 ) ) continue;
			var a = CircuitWireEndpoint.Center( wire.Source.GameObject );
			var end = CircuitWireEndpoint.Center( GameObject );
			for ( int i = 0; i <= route.Points.Count; i++ )
			{
				var b = i == route.Points.Count ? end : route.Points[i].Resolve( a );
				if ( !route.Visible || capped ) CircuitWireLine.Draw( Scene, a, b, route.Paint );
				else if ( create )
				{
					state.CableSegments++;
					var start = Point( a );
					var finish = Point( b );
					RopeLook.AddLine( start, finish, RopeLook.RopeMaterial, Math.Clamp( route.Width, 0.05f, 0.8f ), CircuitRoute.Colour( route.Paint ), 0 );
				}
				else
				{
					nodes[index++].WorldPosition = a;
					nodes[index++].WorldPosition = b;
				}
				a = b;
			}
			if ( create && route.Visible && !capped ) built.Add( wire );
		}
	}
}
