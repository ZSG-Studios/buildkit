/// <summary>Thin lines of neighbouring targets, ready to draw: one list per tone.</summary>
public sealed class CircuitWireLot
{
	public readonly List<CircuitWireHeld> Members = new();
	public readonly List<List<Line>> Lines = new();
	public BBox Bounds;
	public int Count;
	public bool Stale;
	/// <summary>Frames until the bounds are right again after a move. Drawn without a view test until then.</summary>
	public int Settle;
}

/// <summary>What one target part's thin lines were made from.</summary>
public sealed class CircuitWireHeld
{
	public GameObject Target;
	public CircuitComponent Part;
	public string Paints;
	public string Sources;
	public string Ends;
	public List<CircuitWire> Paths;
	public bool Cabled;
	/// <summary>Some of its wires take the colour of what they carry.</summary>
	public bool Automatic;
	public int Revision = -1;
	public int Routes = -1;
	public bool Near;
	/// <summary>A listed source has not arrived on this machine yet.</summary>
	public bool Missing;
	public CircuitWireLot Lot;
	public readonly List<CircuitWireStrand> Strands = new();
}

/// <summary>Cables drawn by one engine line object.</summary>
public sealed class CircuitCableBatch
{
	public SceneLineObject Object;
	public readonly List<CircuitWireStrand> Strands = new();
	public int Segments;
	public bool Stale;
	public int Settle;
}

/// <summary>One target's cables, in batches now.</summary>
public sealed class CircuitCableShown
{
	public CircuitCableView View;
	public List<CircuitWire> Paths;
	public int Segments;
	public readonly List<CircuitWireStrand> Strands = new();
}

/// <summary>
/// Draws every wire on this machine: cables always, thin lines while the Wire tool is held. Paths are kept and only
/// the wires on something that moved are worked out again. One per scene, made by Ensure; never saved or networked.
/// </summary>
[Hide]
public sealed class CircuitWireScene : Component
{
	/// <summary>Cable segments drawn on this machine at once. The rest are thin lines while Wire is held.</summary>
	public const int MaxCableSegments = 512;
	public const string ObjectName = "circuit_wire_scene";
	const int BatchSegments = 32;
	const int LotTargets = 32;
	const int ChecksPerFrame = 128;
	/// <summary>Taking out the tool in a big build fills in over a few frames, so none of them takes long.</summary>
	const int WiresBuiltPerFrame = 160;
	const int CableChecksPerFrame = 8;
	/// <summary>Parts whose Automatic wires are asked for their colour each frame: a setting can change a port's kind.</summary>
	const int ToneChecksPerFrame = 8;
	/// <summary>Wires from an If, a Select and the like, whose kind can change several times a second.</summary>
	const int VaryingChecksPerFrame = 32;
	const float ForgetAfter = 5;

	readonly CircuitWireStrands thin = new();
	readonly Dictionary<Guid, CircuitWireHeld> held = new();
	readonly List<CircuitWireLot> lots = new();
	readonly List<CircuitWireLot> visible = new();
	readonly List<Color> colours = new();
	int heldRevision = -1;
	int nextHeld;
	int built;
	int nextTone;
	readonly List<CircuitWireEnd> incoming = new();
	readonly HashSet<int> taken = new();

	readonly CircuitWireStrands thick = new();
	readonly Dictionary<CircuitCableView, CircuitCableShown> shown = new();
	readonly List<CircuitCableBatch> batches = new();
	int cableRevision = -1;
	int cableRoutes = -1;
	int nextCable;

	public static CircuitWireScene Ensure( Scene scene )
	{
		var existing = scene.GetAll<CircuitWireScene>().FirstOrDefault();
		if ( existing.IsValid() ) return existing;
		var go = new GameObject( true, ObjectName );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<CircuitWireScene>();
	}

	/// <summary>How many thin lines a held Wire tool has ready.</summary>
	public int ThinCount => lots.Sum( x => x.Count );
	public int CableCount => shown.Values.Sum( x => x.Segments );
	public int BatchCount => batches.Count;
	/// <summary>Wires worked out again by the last draw.</summary>
	public int ThinChanged => thin.Changed.Count;
	public int CableChanged => thick.Changed.Count;
	public bool HasCables( CircuitCableView view ) => view is not null && shown.ContainsKey( view );

	/// <summary>The points of a target's cables and thin lines now, for checks.</summary>
	public List<CircuitWireStrand> StrandsOf( GameObject target )
	{
		var found = new List<CircuitWireStrand>();
		foreach ( var item in held.Values ) if ( item.Target == target ) found.AddRange( item.Strands );
		foreach ( var item in shown.Values ) if ( item.View.IsValid() && item.View.GameObject == target ) found.AddRange( item.Strands );
		return found;
	}

	protected override void OnDisabled()
	{
		ForgetThin();
		foreach ( var item in shown.Values.ToArray() ) Hide( item );
		foreach ( var batch in batches ) batch.Object?.Delete();
		batches.Clear();
		thick.Clear();
		base.OnDisabled();
	}

	protected override void OnUpdate()
	{
		// Put away for a while: let go of every object, so nothing is kept for a tool nobody holds.
		if ( held.Count > 0 && Time.NowDouble > CircuitWireRegistry.State().ToolUntil + ForgetAfter ) ForgetThin();
	}

	protected override void OnPreRender() => DrawCables();

	// ---- Thin lines ----

	void ForgetThin()
	{
		thin.Clear();
		held.Clear();
		lots.Clear();
		heldRevision = -1;
	}

	/// <summary>Every thin line in view, for this frame. The Wire tool calls this while it is held.</summary>
	public void DrawThin()
	{
		var camera = Scene.Camera;
		if ( !camera.IsValid() ) return;
		var state = CircuitWireRegistry.State();
		if ( heldRevision != state.Revision )
		{
			heldRevision = state.Revision;
			foreach ( var id in held.Keys.ToArray() )
			{
				if ( CircuitWireRegistry.Find( id ) == held[id].Target ) continue;
				Release( held[id] );
				held.Remove( id );
			}
		}
		var count = state.Ids.Count;
		if ( count > 0 )
		{
			var eye = camera.WorldPosition;
			built = 0;
			for ( var i = Math.Min( count, ChecksPerFrame ); i > 0 && built < WiresBuiltPerFrame; i-- )
			{
				nextHeld = (nextHeld + 1) % count;
				Check( state, state.Ids[nextHeld], eye );
			}
		}
		for ( var i = Math.Min( count, ToneChecksPerFrame ); i > 0; i-- )
		{
			nextTone = (nextTone + 1) % count;
			if ( !held.TryGetValue( state.Ids[nextTone], out var item ) || !item.Automatic ) continue;
			foreach ( var strand in item.Strands ) if ( Retone( strand ) ) item.Lot.Stale = true;
		}
		RetoneVarying( thin );
		thin.Recheck( Math.Min( 32, thin.NodeCount / 30 + 1 ) );
		thin.Update();
		foreach ( var strand in thin.Changed ) Move( strand );

		if ( colours.Count == 0 ) for ( var i = 0; i < CircuitWireColour.Tones; i++ ) colours.Add( CircuitWireColour.Colour( i ) );
		var overlay = Scene.DebugOverlay;
		var view = camera.GetFrustum();
		visible.Clear();
		foreach ( var lot in lots )
		{
			if ( lot.Stale ) Fill( lot );
			else if ( lot.Settle > 0 && --lot.Settle == 0 ) Measure( lot );
			if ( lot.Count > 0 && (lot.Settle > 0 || view.IsInside( lot.Bounds, true )) ) visible.Add( lot );
		}
		// Where wires cross, the later line is on top. Tone by tone, that is the same every frame and for every player.
		// Automatic wires (0 and past 9) go first, so painted ones stay on top of them.
		for ( var i = 0; i < colours.Count; i++ ) if ( i is 0 or > 9 ) DrawTone( overlay, i );
		for ( var i = 1; i <= 9; i++ ) DrawTone( overlay, i );
	}

	void DrawTone( DebugOverlaySystem overlay, int tone )
	{
		var colour = colours[tone];
		foreach ( var lot in visible )
		{
			var lines = lot.Lines[tone];
			for ( var i = 0; i < lines.Count; i++ ) overlay.Line( lines[i], colour );
		}
	}

	/// <summary>Reads an Automatic wire's colour again. True when it changed.</summary>
	static bool Retone( CircuitWireStrand strand )
	{
		var tone = CircuitWireColour.Tone( strand.Paint, strand.Part as CircuitComponent, strand.Output );
		if ( tone == strand.Tone ) return false;
		strand.Tone = tone;
		return true;
	}

	static void SetOutput( CircuitWireStrands strands, CircuitWireStrand strand, Component part, string output )
	{
		strand.Part = part;
		strand.Output = output;
		Retone( strand );
		if ( strand.Paint is >= 1 and <= 9 || part is not CircuitComponent source || !source.IsValid() ) return;
		var port = source.Ports.FindOutput( output );
		if ( port is not null && (port.Any || port.Auto) ) strands.Varying.Add( strand );
	}

	static void RetoneVarying( CircuitWireStrands strands )
	{
		for ( var i = Math.Min( strands.Varying.Count, VaryingChecksPerFrame ); i > 0; i-- )
		{
			var strand = strands.NextVarying();
			if ( !Retone( strand ) ) continue;
			if ( strand.Lot is not null ) strand.Lot.Stale = true;
			if ( strand.Batch is not null ) strand.Batch.Stale = true;
		}
	}

	// The output behind a straight wire: the target's next listed wire from that source that has no path of its own.
	string OutputOf( CircuitWireInk ink, int row, List<CircuitWire> paths )
	{
		var source = ink.Sources[row].Source;
		var listed = ink.Sources.Count == incoming.Count;
		for ( var i = 0; i < incoming.Count; i++ )
		{
			var end = incoming[i];
			if ( taken.Contains( i ) || !Guid.TryParse( end.OtherId, out var id ) || id != source ) continue;
			if ( listed && ink.Sources[i].Paint is >= 1 and <= 9 ) continue;
			if ( paths is not null && paths.Any( x => CircuitCableView.Drawable( x ) && x.Source.GameObject.Id == source &&
				string.Equals( x.Output, end.OtherPort, StringComparison.OrdinalIgnoreCase ) &&
				string.Equals( x.Input, end.Port, StringComparison.OrdinalIgnoreCase ) ) ) continue;
			taken.Add( i );
			return end.OtherPort;
		}
		return null;
	}

	void Check( CircuitWireRegistryState state, Guid id, Vector3 eye )
	{
		if ( !held.TryGetValue( id, out var item ) )
		{
			var go = CircuitWireRegistry.Find( id );
			if ( go is null || go.IsDestroyed || go.Scene != Scene ) return;
			item = new CircuitWireHeld { Target = go };
			held[id] = item;
		}
		if ( !item.Target.IsValid() ) return;
		if ( !item.Part.IsValid() || !item.Part.Active )
		{
			item.Part = item.Target.GetComponent<CircuitComponent>( true );
			item.Revision = -1;
			if ( !item.Part.IsValid() ) return;
		}
		var part = item.Part;
		var paints = part.WirePaints;
		var sources = part.WireSources;
		var empty = string.IsNullOrEmpty( paints ) && string.IsNullOrEmpty( sources );
		if ( empty && item.Strands.Count == 0 ) { item.Paints = paints; item.Sources = sources; return; }
		var ends = part.WireEnds;
		var near = item.Target.WorldPosition.DistanceSquared( eye ) <= CircuitView.DrawDistance * CircuitView.DrawDistance;
		if ( paints == item.Paints && sources == item.Sources && ends == item.Ends && near == item.Near )
		{
			if ( item.Revision == state.Revision && item.Routes == state.Routes ) return;
			if ( Same( item ) )
			{
				item.Revision = state.Revision;
				item.Routes = state.Routes;
				return;
			}
		}
		item.Paints = paints;
		item.Sources = sources;
		item.Ends = ends;
		item.Near = near;
		item.Revision = state.Revision;
		item.Routes = state.Routes;
		Build( state, id, item, !empty && near );
	}

	// Another part came or went, or another target's cables changed. Usually nothing here did.
	bool Same( CircuitWireHeld item )
	{
		if ( item.Missing ) return false;
		var view = item.Target.GetComponent<CircuitCableView>();
		if ( (view.IsValid() ? view.Paths : null) != item.Paths || HasCables( view ) != item.Cabled ) return false;
		foreach ( var strand in item.Strands )
		{
			var source = strand.Source.Object;
			if ( !source.IsValid() || CircuitWireRegistry.Find( source.Id ) != source ) return false;
			if ( strand.Wire is not null && !strand.Wire.IsLive ) return false;
		}
		return true;
	}

	void Release( CircuitWireHeld item )
	{
		foreach ( var strand in item.Strands ) thin.Remove( strand );
		item.Strands.Clear();
		if ( item.Lot is null ) return;
		item.Lot.Members.Remove( item );
		item.Lot.Stale = true;
		item.Lot = null;
	}

	void Build( CircuitWireRegistryState state, Guid id, CircuitWireHeld item, bool draw )
	{
		var lot = item.Lot;
		Release( item );
		var view = item.Target.GetComponent<CircuitCableView>();
		item.Paths = view.IsValid() ? view.Paths : null;
		item.Cabled = HasCables( view );
		item.Missing = false;
		item.Automatic = false;
		if ( !draw )
		{
			state.Ink.Remove( id );
			return;
		}
		if ( !state.Ink.TryGetValue( id, out var ink ) )
		{
			ink = new CircuitWireInk();
			state.Ink[id] = ink;
		}
		ink.ReadTarget( item.Part, view );
		CircuitWireEnds.Parse( item.Ends, true, incoming );
		taken.Clear();
		for ( var row = 0; row < ink.Sources.Count; row++ )
		{
			var wire = ink.Sources[row];
			var source = CircuitWireRegistry.Find( wire.Source );
			if ( source is null || source.IsDestroyed || source.Scene != Scene )
			{
				item.Missing = true;
				continue;
			}
			if ( !CircuitWireDrawer.DrawIndex( ink, view, row ) ) continue;
			var strand = thin.Add( source, item.Target, null, null, wire.Paint );
			if ( wire.Paint is >= 1 and <= 9 ) strand.Tone = wire.Paint;
			else SetOutput( thin, strand, source.GetComponent<CircuitComponent>( true ), OutputOf( ink, row, item.Paths ) );
			item.Strands.Add( strand );
		}
		// A routed wire with no cable on screen, hidden or over the cable limit, shows as thin lines.
		if ( item.Paths is not null )
			foreach ( var wire in item.Paths )
			{
				if ( !CircuitCableView.Drawable( wire ) || (wire.Route.Visible && item.Cabled) ) continue;
				var strand = thin.Add( wire.Source.GameObject, item.Target, wire, wire.Route, wire.Route.Paint );
				SetOutput( thin, strand, wire.Source, wire.Output );
				item.Strands.Add( strand );
			}
		item.Automatic = item.Strands.Any( x => x.Paint is < 1 or > 9 );
		built += item.Strands.Count;
		if ( item.Strands.Count == 0 ) return;
		if ( lot is null || lot.Members.Count >= LotTargets ) lot = lots.FirstOrDefault( x => x.Members.Count < LotTargets );
		if ( lot is null )
		{
			lot = new CircuitWireLot();
			for ( var i = 0; i < CircuitWireColour.Tones; i++ ) lot.Lines.Add( new List<Line>() );
			lots.Add( lot );
		}
		lot.Members.Add( item );
		lot.Stale = true;
		item.Lot = lot;
	}

	static bool Drawn( Vector3 from, Vector3 to ) => from != to && CircuitPlacement.IsFinite( from ) && CircuitPlacement.IsFinite( to );

	static void Fill( CircuitWireLot lot )
	{
		lot.Stale = false;
		lot.Count = 0;
		foreach ( var lines in lot.Lines ) lines.Clear();
		foreach ( var item in lot.Members )
			foreach ( var strand in item.Strands )
			{
				var lines = lot.Lines[strand.Tone];
				var points = strand.Points;
				strand.Lot = lot;
				strand.First = lines.Count;
				strand.Whole = true;
				for ( var i = 1; i < points.Count; i++ )
				{
					if ( !Drawn( points[i - 1], points[i] ) ) { strand.Whole = false; continue; }
					lines.Add( new Line( points[i - 1], points[i] ) );
					lot.Count++;
				}
			}
		Measure( lot );
	}

	static void Measure( CircuitWireLot lot )
	{
		lot.Settle = 0;
		var first = true;
		foreach ( var lines in lot.Lines )
			foreach ( var line in lines )
			{
				if ( first ) lot.Bounds = new BBox( line.Start, line.Start );
				first = false;
				lot.Bounds = lot.Bounds.AddPoint( line.Start ).AddPoint( line.End );
			}
	}

	// Rewrites a moved wire where it is, unless a piece of it appears or vanishes.
	static void Move( CircuitWireStrand strand )
	{
		var lot = strand.Lot;
		if ( lot is null || lot.Stale ) return;
		if ( !strand.Whole ) { lot.Stale = true; return; }
		var lines = lot.Lines[strand.Tone];
		var points = strand.Points;
		var from = points[0];
		for ( var i = 1; i < points.Count; i++ )
		{
			var to = points[i];
			if ( !Drawn( from, to ) ) { lot.Stale = true; return; }
			lines[strand.First + i - 1] = new Line( from, to );
			from = to;
		}
		lot.Settle = 30;
	}

	// ---- Cables ----

	/// <summary>Brings the line objects up to date. Runs once a frame, after everything has moved.</summary>
	public void DrawCables()
	{
		var state = CircuitWireRegistry.State();
		if ( state.Views.Count == 0 && shown.Count == 0 && batches.Count == 0 ) return;
		if ( Scene.IsEditor || !Scene.Camera.IsValid() ) return;
		if ( cableRevision != state.Revision || cableRoutes != state.Routes )
		{
			// Everything outdated first, so the room it leaves goes to the parts in their own order.
			foreach ( var item in shown.Values.ToArray() )
				if ( !Current( item ) ) Hide( item );
			for ( var i = 0; i < state.Views.Count; i++ ) Check( state.Views[i] );
			cableRevision = state.Revision;
			cableRoutes = state.Routes;
		}
		else
			for ( var i = Math.Min( state.Views.Count, CableChecksPerFrame ); i > 0; i-- )
			{
				nextCable = (nextCable + 1) % state.Views.Count;
				Check( state.Views[nextCable] );
			}
		RetoneVarying( thick );
		thick.Recheck( Math.Min( 16, thick.NodeCount / 30 + 1 ) );
		thick.Update();
		foreach ( var strand in thick.Changed ) if ( strand.Batch is not null ) strand.Batch.Stale = true;
		for ( var i = batches.Count - 1; i >= 0; i-- )
		{
			var batch = batches[i];
			if ( batch.Strands.Count == 0 )
			{
				batch.Object?.Delete();
				batches.RemoveAt( i );
			}
			else if ( batch.Stale ) Fill( batch );
			else if ( --batch.Settle <= 0 )
			{
				// Ends the engine's own vertex work once the last change has been drawn.
				batch.Object.EndLine();
				batch.Settle = 120;
			}
		}
	}

	void Check( CircuitCableView view )
	{
		if ( !view.IsValid() || view.Scene != Scene ) return;
		if ( shown.TryGetValue( view, out var item ) )
		{
			if ( Current( item ) )
			{
				foreach ( var strand in item.Strands ) if ( Retone( strand ) && strand.Batch is not null ) strand.Batch.Stale = true;
				return;
			}
			Hide( item );
		}
		if ( !view.Active || !CircuitView.Near( view.WorldPosition ) || view.Paths is null || view.Paths.Count == 0 ) return;
		var segments = 0;
		foreach ( var wire in view.Paths )
			if ( CircuitCableView.Drawable( wire ) && wire.Route.Visible ) segments += wire.Route.Points.Count + 1;
		var state = CircuitWireRegistry.State();
		if ( segments == 0 || state.CableSegments + segments > MaxCableSegments ) return;
		item = new CircuitCableShown { View = view, Paths = view.Paths, Segments = segments };
		foreach ( var wire in view.Paths )
		{
			if ( !CircuitCableView.Drawable( wire ) || !wire.Route.Visible ) continue;
			var strand = thick.Add( wire.Source.GameObject, view.GameObject, wire, wire.Route, wire.Route.Paint );
			SetOutput( thick, strand, wire.Source, wire.Output );
			item.Strands.Add( strand );
			Place( strand );
		}
		shown[view] = item;
		state.CableSegments += segments;
		state.Routes++;
	}

	static bool Current( CircuitCableShown item )
	{
		var view = item.View;
		if ( !view.IsValid() || !view.Active || view.Paths != item.Paths || !CircuitView.Near( view.WorldPosition ) ) return false;
		foreach ( var strand in item.Strands )
			if ( !strand.Wire.IsLive || strand.Wire.Route != strand.Route || !strand.Route.Visible ) return false;
		return true;
	}

	void Hide( CircuitCableShown item )
	{
		foreach ( var strand in item.Strands )
		{
			thick.Remove( strand );
			var batch = strand.Batch;
			if ( batch is null ) continue;
			batch.Strands.Remove( strand );
			batch.Segments -= strand.Points.Count - 1;
			batch.Stale = true;
			strand.Batch = null;
		}
		shown.Remove( item.View );
		var state = CircuitWireRegistry.State();
		state.CableSegments = Math.Max( 0, state.CableSegments - item.Segments );
		state.Routes++;
	}

	void Place( CircuitWireStrand strand )
	{
		var segments = strand.Points.Count - 1;
		CircuitCableBatch batch = null;
		foreach ( var item in batches )
			if ( item.Segments + segments <= BatchSegments ) { batch = item; break; }
		if ( batch is null )
		{
			batch = new CircuitCableBatch();
			batches.Add( batch );
		}
		batch.Strands.Add( strand );
		batch.Segments += segments;
		batch.Stale = true;
		strand.Batch = batch;
	}

	// The look of a Sandbox rope: RopeLook.AddLine through the engine's LineRenderer.
	SceneLineObject Rope()
	{
		var rope = new SceneLineObject( Scene.SceneWorld );
		rope.Material = Material.Load( RopeLook.RopeMaterial );
		rope.Face = SceneLineObject.FaceMode.Cylinder;
		rope.TessellationLevel = 12;
		rope.Lighting = true;
		rope.Opaque = true;
		rope.Flags.CastShadows = true;
		rope.Flags.WantsPrePass = true;
		rope.Attributes.Set( "g_DepthFeather", 0f );
		rope.Attributes.Set( "g_FogStrength", 1f );
		rope.Attributes.SetCombo( "D_BLEND", 0 );
		rope.Attributes.Set( "g_bNonDirectionalDiffuseLighting", true );
		return rope;
	}

	// One line object draws one unbroken line. Between two cable pieces it runs at zero width, which draws nothing.
	const float Tip = 0.11f;

	void Fill( CircuitCableBatch batch )
	{
		batch.Stale = false;
		batch.Settle = 4;
		if ( batch.Object is null || !batch.Object.IsValid() ) batch.Object = Rope();
		var rope = batch.Object;
		rope.Transform = new Transform( batch.Strands[0].Points[0] );
		rope.StartLine();
		var any = false;
		var last = Vector3.Zero;
		var lastAlong = Vector3.Zero;
		var lastUp = Vector3.Zero;
		foreach ( var strand in batch.Strands )
		{
			var colour = CircuitWireColour.Colour( strand.Tone );
			var width = Math.Clamp( strand.Route.Width, 0.05f, 0.8f );
			var points = strand.Points;
			for ( var i = 1; i < points.Count; i++ )
			{
				var from = points[i - 1];
				var to = points[i];
				if ( !Drawn( from, to ) ) continue;
				var length = from.Distance( to );
				if ( length < 0.1f ) continue;
				var along = (to - from) / length;
				var up = MathF.Abs( along.z ) > 0.999f ? Vector3.Right : Vector3.Up;
				up = (up - along * Vector3.Dot( up, along )).Normal;
				var start = from - along * Tip;
				if ( any )
				{
					// The engine cannot turn exactly back on itself, so step aside first.
					var gap = start - last;
					var way = gap.Normal;
					if ( gap.LengthSquared < 0.04f || Vector3.Dot( way, lastAlong ) < -0.99f || Vector3.Dot( way, along ) < -0.99f )
						rope.AddLinePoint( last + Vector3.Cross( lastAlong, lastUp ) * 0.3f, lastUp, colour, 0f, 0f );
				}
				rope.AddLinePoint( start, up, colour, 0f, 0f );
				rope.AddLinePoint( from, up, colour, width, 0f );
				rope.AddLinePoint( to, up, colour, width, length / 32f );
				last = to + along * Tip;
				rope.AddLinePoint( last, up, colour, 0f, length / 32f );
				lastAlong = along;
				lastUp = up;
				any = true;
			}
		}
		rope.EndLine();
		rope.RenderingEnabled = any;
	}
}
