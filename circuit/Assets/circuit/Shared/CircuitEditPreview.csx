/// <summary>Local port layout. Only a matching host receipt can arm a destructive change.</summary>
public sealed class CircuitEditPreview
{
	CircuitComponent current;
	string previous;
	string proposal;
	string settings;
	string wires;
	float scale;
	bool multiple;
	string ports;
	string summary;
	int revision;
	Guid owner;
	Guid pending;
	double requested;
	string rows;
	string confirmedSummary;

	public bool Removes { get; private set; }
	public string Ports => ports;
	// Use the real proposed layout, even when editing a different device.
	public IReadOnlyList<CircuitPort> MotionOutputs => proposal != "sensor.gps" || !current.IsValid()
		? null : previous == proposal ? current.Ports.Outputs : cachedMotion;
	public string Summary => Waiting ? confirmedSummary : summary;
	public string LossRows => Waiting ? rows : null;
	public bool Waiting => WaitingAt( Time.NowDouble );
	public bool HasTarget => current.IsValid();

	public void Clear()
	{
		current = null;
		ports = null;
		summary = null;
		Disarm();
		Removes = false;
	}

	public static bool Allowed( CircuitComponent part, string next )
	{
		if ( !part.IsValid() || !part.Active || part.GameObject.IsDestroyed ) return false;
		var before = CircuitCatalog.Find( part.CatalogId );
		var after = CircuitCatalog.Find( next );
		return before is not null && after is not null && before.IsGate == after.IsGate &&
			(before == after || (!before.IsExtension && !after.IsExtension)) &&
			before.Id != "chip" && after.Id != "chip" && before.Id != "control.fading_door" && after.Id != "control.fading_door";
	}

	static Rotation Facing( CircuitComponent part, Transform basePose ) => part.WorldRotation * basePose.Rotation.Inverse;

	public static Transform Pose( CircuitComponent part, CircuitLookEntry next, float factor )
	{
		var old = CircuitLooks.Find( part.CatalogId, CircuitDistrict.Read( part.GameObject ) );
		var basePose = CircuitLooks.Place( new Transform( Vector3.Zero, Rotation.Identity ), old );
		var facing = Facing( part, basePose );
		// Recover the full legacy offset (including pivot) before clamping the new proposal.
		var surface = new Transform( part.WorldPosition - facing * (basePose.Position * CircuitTvSize.Read( part )), facing );
		return CircuitTvSize.Place( surface, next, factor );
	}

	public static bool Clear( CircuitComponent part, CircuitLookEntry next, Transform pose )
	{
		if ( !part.IsValid() || next is null || next.Model() is null || next.Model().IsError ) return false;
		var old = CircuitLooks.Find( part.CatalogId, CircuitDistrict.Read( part.GameObject ) );
		if ( old is null ) return false;
		var facing = Facing( part, CircuitLooks.Place( new Transform( Vector3.Zero, Rotation.Identity ), old ) );
		var center = pose.PointToWorld( CircuitField.ColliderCenter( next ) );
		var size = CircuitField.ColliderSize( next ) * pose.Scale * 0.94f;
		if ( !CircuitPlacement.IsFinite( center ) || !CircuitPlacement.IsFinite( size ) ||
			!CircuitPlacement.IsFinite( facing ) || !CircuitPlacement.IsFinite( pose.Rotation ) ) return false;
		var go = part.GameObject;
		var trace = go.Scene.Trace.Box( size, center, center + facing.Forward * 0.01f )
			.Rotated( pose.Rotation ).IgnoreGameObjectHierarchy( go ).Run();
		return !trace.StartedSolid && !trace.Hit;
	}

	public static bool Changes( CircuitComponent part, string id, string data )
	{
		if ( part.CatalogId != id ) return true;
		if ( part is not CircuitMagnet magnet || string.IsNullOrEmpty( data ) ) return false;
		try
		{
			var json = System.Text.Json.Nodes.JsonNode.Parse( data ).AsObject();
			return json["Multiple"] is not null && Json.FromNode<bool>( json["Multiple"] ) != magnet.Multiple;
		}
		catch { return true; }
	}

	public static string Describe( CircuitPorts layout )
	{
		var inputs = new List<string>();
		var outputs = new List<string>();
		foreach ( var p in layout.Inputs ) inputs.Add( p.Id + " · " + p.Type );
		foreach ( var p in layout.Outputs ) outputs.Add( p.Id + " · " + p.Type );
		return "→ " + string.Join( ", ", inputs ) + "\n← " + string.Join( ", ", outputs );
	}

	// Read the real port definition once per proposed function. The temporary
	// root never activates, registers with Circuit, joins the network or saves.
	string cachedId;
	string cachedPorts;
	IReadOnlyList<CircuitPort> cachedMotion;
	string ProposedPorts( string id )
	{
		if ( id == cachedId ) return cachedPorts;
		var root = new GameObject( false, "Circuit port preview" );
		try
		{
			root.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			root.NetworkMode = NetworkMode.Never;
			var part = CircuitCatalog.Find( id ).Create( root );
			part.CatalogId = id;
			cachedPorts = Describe( part.Ports );
			cachedMotion = part is CircuitGps ? part.Ports.Outputs : null;
			cachedId = id;
			return cachedPorts;
		}
		finally { root.DestroyImmediate(); }
	}

	public bool Update( CircuitComponent part, string id, string data, float factor )
	{
		if ( !Allowed( part, id ) ) { Clear(); return false; }
		var multi = part is CircuitMagnet magnet && magnet.Multiple;
		if ( Matches( part, id, data, factor ) ) return true;
		Disarm();
		revision = part.WireRevision;
		owner = part.Owner?.Id ?? Guid.Empty;
		current = part;
		previous = part.CatalogId;
		proposal = id;
		settings = data;
		scale = factor;
		multiple = multi;
		wires = part.WireEnds;
		Removes = Changes( part, id, data );
		ports = previous == id ? Describe( part.Ports ) : ProposedPorts( id );
		summary = Removes ? "−?  ·  " + previous + " → " + id :
			"✓ " + (wires ?? "").Split( ' ', StringSplitOptions.RemoveEmptyEntries ).Length;
		return true;
	}

	public bool Matches( CircuitComponent target, string id, string data, float factor )
	{
		return target.IsValid() && target.Active && !target.GameObject.IsDestroyed && current == target &&
			previous == target.CatalogId && proposal == id && settings == data && factor == scale &&
			wires == target.WireEnds && revision == target.WireRevision && owner == (target.Owner?.Id ?? Guid.Empty) &&
			multiple == (target is CircuitMagnet magnet && magnet.Multiple);
	}

	void Disarm()
	{
		pending = Guid.Empty;
		rows = null;
		confirmedSummary = null;
	}

	bool Live( double now ) => pending != Guid.Empty && now >= requested && now - requested < 6 &&
		Matches( current, proposal, settings, scale );

	public bool WaitingAt( double now ) => rows is not null && Live( now );

	public Guid Press() => Press( Time.NowDouble );

	public Guid Press( double now )
	{
		var confirm = WaitingAt( now ) ? pending : Guid.Empty;
		Disarm();
		if ( confirm != Guid.Empty ) return confirm;
		if ( !Removes || !Matches( current, proposal, settings, scale ) ) return Guid.Empty;
		requested = now;
		pending = Guid.NewGuid();
		return pending;
	}

	// Only the caller receives this notice. "!" cannot occur in canonical wire rows.
	// Keep the wire payload and its existing bounds independent of the pair flags.
	public static string PackLoss( string rows, int pairLoss )
	{
		if ( pairLoss < 0 || pairLoss > 2 || CountWires( rows, 0 ) < 0 ) return null;
		if ( pairLoss == 0 ) return rows;
		return (pairLoss == 1 ? "!1:" : "!2:") + rows;
	}

	static int Header( string text )
	{
		if ( text is null || text.Length > 30003 ) return -1;
		if ( text.Length == 0 || text[0] != '!' ) return 0;
		if ( text.Length < 3 || text[2] != ':' || (text[1] != '1' && text[1] != '2') ) return -1;
		return text[1] == '1' ? 1 : 2;
	}

	public static int PairKind( string text ) => RowCount( text ) < 0 ? -1 : Header( text );

	public static string WireRows( string text )
	{
		var kind = PairKind( text );
		if ( kind < 0 ) return null;
		return kind == 0 ? text : text.Substring( 3 );
	}

	public static int RowCount( string text )
	{
		var kind = Header( text );
		if ( kind < 0 ) return -1;
		return CountWires( text, kind == 0 ? 0 : 3 );
	}

	static int CountWires( string text, int start )
	{
		if ( text is null || text.Length - start > 30000 ) return -1;
		if ( text.Length == start ) return 0;
		var count = 1;
		for ( var i = start; i < text.Length; ++i )
		{
			if ( text[i] == '\r' || text[i] == '!' ) return -1;
			if ( text[i] != '\n' ) continue;
			if ( i == start || count == 128 ) return -1;
			count++;
			start = i + 1;
		}
		return start == text.Length ? -1 : count;
	}

	public bool ReceiveWarned( Guid nonce, string text, string fallback )
	{
		if ( pending != nonce || nonce == Guid.Empty || rows is not null ) return false;
		if ( !Live( Time.NowDouble ) || !CircuitEditWarning.Show( text, fallback ) )
		{
			Disarm();
			return false;
		}
		return Receive( nonce, text );
	}

	public bool Receive( Guid nonce, string text ) => Receive( nonce, text, Time.NowDouble );

	public bool Receive( Guid nonce, string text, double now )
	{
		if ( pending != nonce || nonce == Guid.Empty || rows is not null ) return false;
		var count = RowCount( text );
		if ( !Live( now ) || count < 0 ) { Disarm(); return false; }
		rows = text;
		confirmedSummary = "−" + count + "  ·  " + previous + " → " + proposal;
		return true;
	}
}
