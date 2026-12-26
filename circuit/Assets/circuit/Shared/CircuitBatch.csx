/// <summary>One source and up to four destination previews. Match by typed names, never arbitrary order.</summary>
public sealed class CircuitBatch
{
	public const int TargetLimit = 4;
	public const int InputLimit = 64;
	readonly List<CircuitBatch> extra = new();
	CircuitBatch parent;
	public string Notice;
	public CircuitComponent Source;
	public CircuitComponent Target;
	public readonly List<string> Selected = new();
	public string Ends;
	public string RawEnds;

	// Identical endpoint text can describe a later wire. Bind the preview to both
	// parts, the typed port layout and the host's input mutation counter.
	string Snapshot()
	{
		var rows = new List<string>();
		foreach ( var port in Source.Ports.Outputs )
			rows.Add( $"o{port.Id.Length}:{port.Id}:{(int)port.Type}:{port.Auto}" );
		foreach ( var port in Target.Ports.Inputs )
			rows.Add( $"i{port.Id.Length}:{port.Id}:{(int)port.Type}:{port.Auto}" );
		rows.Sort( StringComparer.Ordinal );
		return $"{Source.GameObject.Id:N}/{Target.GameObject.Id:N}/{Target.WireRevision}/" +
			string.Join( "/", rows ) + "/" + Target.WireEnds;
	}

	public bool Current()
	{
		return Source.IsValid() && Target.IsValid() && Ends == Snapshot();
	}
	public int Revision;

	public static CircuitPort Match( CircuitComponent from, CircuitPort input )
	{
		if ( !from.IsValid() || input is null || input.Auto ) return null;
		CircuitPort match = null;
		foreach ( var port in from.Ports.Outputs )
		{
			if ( port.Auto || !(port.Any || input.Any || CircuitTypes.Exact( port.Type, input.Type )) ) continue;
			if ( !string.Equals( port.Id, input.Id, StringComparison.OrdinalIgnoreCase ) &&
				!string.Equals( port.Id, "Out" + input.Id, StringComparison.OrdinalIgnoreCase ) ) continue;
			if ( match is not null ) return null;
			match = port;
		}
		return match;
	}

	// The first row retains the single-destination API. Subsequent rows keep their own snapshots.
	public List<CircuitBatch> Rows()
	{
		var rows = new List<CircuitBatch>();
		if ( Target is not null ) rows.Add( this );
		rows.AddRange( extra );
		return rows;
	}

	public bool AllCurrent()
	{
		if ( !Current() ) return false;
		foreach ( var row in extra )
			if ( row.Source != Source || !row.Current() ) return false;
		return true;
	}

	public int TotalSelected()
	{
		var count = Selected.Count;
		foreach ( var row in extra ) count += row.Selected.Count;
		return count;
	}

	public void Clear()
	{
		Source = null;
		ClearTargets();
	}

	public void ClearTargets()
	{
		foreach ( var row in extra ) row.parent = null;
		extra.Clear();
		Target = null;
		Ends = null;
		RawEnds = null;
		Notice = null;
		Selected.Clear();
		Revision++;
	}

	public void Preview( CircuitComponent target, bool replace )
	{
		ClearTargets();
		if ( target.IsValid() ) Capture( target, replace );
	}

	void Capture( CircuitComponent target, bool replace )
	{
		Selected.Clear();
		Target = target;
		RawEnds = target.WireEnds;
		Ends = Source.IsValid() ? Snapshot() : null;
		var owner = parent ?? this;
		var remaining = InputLimit - owner.TotalSelected();
		foreach ( var input in target.Ports.Inputs )
		{
			if ( Match( Source, input ) is null || (!replace && target.IsWired( input.Id )) ) continue;
			if ( remaining <= 0 ) { owner.Notice = "#circuit.batch.input_limit"; break; }
			Selected.Add( input.Id );
			remaining--;
		}
		Revision++;
	}

	bool Refuse( string reason )
	{
		Notice = reason;
		Revision++;
		return false;
	}

	public bool AddTarget( CircuitComponent target )
	{
		if ( !Source.IsValid() || !target.IsValid() || parent is not null ) return false;
		if ( target == Source ) return Refuse( "#circuit.batch.self" );
		foreach ( var row in Rows() )
			if ( row.Target == target ) return Refuse( "#circuit.batch.duplicate" );
		if ( Target is not null && !AllCurrent() ) return Refuse( "#circuit.refuse.stale_preview" );
		if ( extra.Count >= TargetLimit - 1 ) return Refuse( "#circuit.batch.target_limit" );
		Notice = null;
		if ( Target is null ) Capture( target, false );
		else
		{
			var next = new CircuitBatch { Source = Source, parent = this };
			next.Capture( target, false );
			extra.Add( next );
			Revision++;
		}
		return true;
	}

	public void RemoveTarget( CircuitBatch row )
	{
		if ( row is null ) return;
		if ( row == this )
		{
			if ( extra.Count == 0 ) { ClearTargets(); return; }
			// Promote the old second row without refreshing a stale preview or losing opt-ins.
			row = extra[0];
			Target = row.Target;
			Ends = row.Ends;
			RawEnds = row.RawEnds;
			Selected.Clear();
			Selected.AddRange( row.Selected );
		}
		if ( !extra.Remove( row ) ) return;
		row.parent = null;
		Notice = null;
		Revision++;
	}

	public void RefreshTargets( bool replace )
	{
		if ( !Source.IsValid() || !Target.IsValid() || (replace && !AllCurrent()) ) return;
		foreach ( var row in extra ) if ( !row.Target.IsValid() ) return;
		Notice = null;
		foreach ( var row in extra ) row.Selected.Clear();
		Capture( Target, replace );
		foreach ( var row in extra ) row.Capture( row.Target, replace );
	}

	public void Toggle( string id )
	{
		var owner = parent ?? this;
		if ( !owner.AllCurrent() || Match( Source, Target.Ports.FindInput( id ) ) is null ) return;
		owner.Notice = null;
		if ( !Selected.Remove( id ) )
		{
			if ( owner.TotalSelected() >= InputLimit ) { owner.Refuse( "#circuit.batch.input_limit" ); return; }
			Selected.Add( id );
		}
		Revision++;
		if ( parent is not null ) parent.Revision++;
	}
}
