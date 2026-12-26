/// <summary>Per-request proof of a one-to-one match between incident Sandbox
/// signal rows and dedicated, reciprocal ManualLink pairs. Never retained.</summary>
public sealed class CircuitNativeResetPairs
{
	readonly List<ManualLink> carriers = new();
	readonly List<ManualLink> counterparts = new();
	readonly List<ManualLink> matched = new();
	readonly List<Component> producers = new();
	int remaining = 1024;
	bool authorized;

	static bool Group( ManualLink link )
	{
		// A deferred group release may no longer resolve through GetComponent.
		// The stamp itself holds the exact partner on both sides.
		var partner = link.SignalTarget as ManualLink;
		return partner is not null && partner != link && link.SignalSource == link &&
			partner.SignalSource == partner && partner.SignalTarget == link &&
			link.Body == partner.GameObject && partner.Body == link.GameObject &&
			string.IsNullOrEmpty( link.SignalInputId ) && string.IsNullOrEmpty( link.SignalOutputId ) &&
			string.IsNullOrEmpty( partner.SignalInputId ) && string.IsNullOrEmpty( partner.SignalOutputId );
	}

	static bool Dedicated( ManualLink link, GameObject root )
	{
		var go = link.GameObject;
		if ( !link.Active || link.IsProxy || go.IsDestroyed || go.Parent != root || go.Name != "link" ||
			go.Children.Count != 0 || go.Tags.Has( CircuitGrouping.Tag ) || CircuitLimits.IsPendingRoot( go ) ) return false;
		foreach ( var item in go.Components.GetAll<Component>( FindMode.EverythingInSelf ) )
			if ( item != link ) return false;
		return true;
	}

	// A wire to a Sandbox part leaves from a bridge on the Circuit part, and one from a Sandbox button ends at a
	// receiver on it. Both are that part's own wires: a reset lists and cuts them like a direct one.
	static bool From( Component source, CircuitComponent part ) =>
		source == part || (source is CircuitWireBridge bridge && bridge.Source == part);

	static bool Into( Component target, CircuitComponent part ) =>
		target == part || (target is CircuitWireReceiver receiver && receiver.Part == part);

	static bool Input( Component target, string id, Component source )
	{
		if ( target is CircuitWireReceiver ) return id == nameof( CircuitWireReceiver.In );
		if ( source is CircuitWireBridge ) return CircuitSandboxWire.Inputs( target ).Contains( id );
		if ( target is CircuitNotGate || target is CircuitUnaryNumberGate ) return id == "A";
		// Extra native setters exist only on the expandable subclasses. A
		// disconnected slot may be hidden from the current Circuit port list.
		if ( target is CircuitExpandableNumberGate || target is CircuitExpandableLogicGate )
			return id is not null && id.Length == 1 && id[0] >= 'A' && id[0] <= 'H';
		if ( target is CircuitBinaryNumberGate || target is CircuitBinaryLogicGate ) return id == "A" || id == "B";
		if ( target is PointLightEntity ) return id == "On";
		return target is CircuitChipComponent && id is not null && id.Length == 3 &&
			id.StartsWith( "In" ) && id[2] >= '1' && id[2] <= '8';
	}

	static bool Authorized( Component end, Connection caller )
	{
		if ( !end.IsValid() || !end.Active || end.GameObject.IsDestroyed || CircuitLimits.IsPendingRoot( end.GameObject.Root ) ) return false;
		if ( end is CircuitComponent part && !CircuitSystem.State().Live.Contains( part ) ) return false;
		return caller is null || CircuitServerAdapter.CanBuild( caller, end.GameObject );
	}

	bool InspectLink( ManualLink link, CircuitComponent part, Connection caller )
	{
		if ( Group( link ) ) return true;
		if ( !link.Body.IsValid() || link.Body.IsDestroyed || link.GameObject.IsDestroyed ) return false;
		var partner = link.Body.GetComponent<ManualLink>( true );
		if ( !partner.IsValid() || partner.Body != link.GameObject ) return false;
		var source = link.SignalSource;
		var target = link.SignalTarget;
		if ( !From( source, part ) && !Into( target, part ) ) return !From( partner.SignalSource, part ) && !Into( partner.SignalTarget, part );
		if ( partner.SignalSource != source || partner.SignalTarget != target || partner.SignalInputId != link.SignalInputId ||
			partner.SignalOutputId != link.SignalOutputId || !Authorized( source, caller ) || !Authorized( target, caller ) ||
			!Input( target, link.SignalInputId, source ) ) return false;
		var from = source.GameObject.Root;
		var to = target.GameObject.Root;
		if ( from == to ) return false;
		if ( link.GameObject.Parent == to )
		{
			if ( !Dedicated( link, to ) || !Dedicated( partner, from ) ) return false;
			counterparts.Add( partner );
			return true;
		}
		var policy = CircuitPolicy.Current();
		if ( !Dedicated( link, from ) || !Dedicated( partner, to ) ||
			carriers.Count >= Math.Min( 16, policy.MaxNativeResetPairs ) ||
			(policy.RemoveObjectsPerTick > 0 && carriers.Count >= policy.RemoveObjectsPerTick / 2) ) return false;
		// A direct input has one driver. Several bridges may drive one Sandbox input, and several buttons one receiver.
		var shared = source is CircuitWireBridge || target is CircuitWireReceiver;
		foreach ( var existing in carriers )
			if ( existing.SignalTarget == target && existing.SignalInputId == link.SignalInputId &&
				(!shared || existing.SignalSource == source) ) return false;
		carriers.Add( link );
		return true;
	}

	bool Rows( CircuitComponent part, Component source, string id, SignalOutput output )
	{
		if ( output?.Connections is null ) return false;
		foreach ( var row in output.Connections )
		{
			if ( --remaining < 0 || row is null || !row.Target.IsValid() ) return false;
			if ( !From( source, part ) && !Into( row.Target, part ) ) continue;
			ManualLink found = null;
			foreach ( var link in carriers )
				if ( link.SignalSource == source && link.SignalOutputId == id && link.SignalTarget == row.Target &&
					link.SignalInputId == row.Input ) found = link;
			if ( found is null || matched.Contains( found ) ) return false;
			matched.Add( found );
		}
		return true;
	}

	bool Outputs( CircuitComponent part, Component source )
	{
		if ( source is CircuitChipComponent chip )
			return Rows( part, chip, "Out1", chip.Out1 ) && Rows( part, chip, "Out2", chip.Out2 ) &&
				Rows( part, chip, "Out3", chip.Out3 ) && Rows( part, chip, "Out4", chip.Out4 ) &&
				Rows( part, chip, "Out5", chip.Out5 ) && Rows( part, chip, "Out6", chip.Out6 ) &&
				Rows( part, chip, "Out7", chip.Out7 ) && Rows( part, chip, "Out8", chip.Out8 );
		if ( source is CircuitBinaryLogicGate logic ) return Rows( part, source, "Out", logic.Out );
		if ( source is CircuitBinaryNumberGate number ) return Rows( part, source, "Out", number.Out );
		if ( source is CircuitUnaryNumberGate unary ) return Rows( part, source, "Out", unary.Out );
		if ( source is CircuitNotGate inverter ) return Rows( part, source, "Out", inverter.Out );
		if ( source is CircuitButton button ) return Rows( part, source, "Out", button.Out );
		if ( source is CircuitConstant constant ) return Rows( part, source, "Out", constant.Out );
		if ( source is CircuitWireBridge bridge ) return Rows( part, source, nameof( CircuitWireBridge.Out ), bridge.Out );
		if ( source is ButtonEntity stock ) return Rows( part, source, "Pressed", stock.Pressed );
		return source is CircuitComponent peer && !peer.NativeLinked();
	}

	static bool StockProp( Prop prop )
	{
		try { return prop.Serialize()?["__type"]?.ToString() == "Sandbox.Prop"; }
		catch ( Exception ) { return false; }
	}

	public string Inspect( CircuitComponent part, Connection caller )
	{
		authorized = false;
		if ( !Networking.IsHost || remaining != 1024 || !part.IsValid() ) return "host";
		var linked = new LinkedGameObjectBuilder();
		linked.AddConnected( part.GameObject );
		if ( !linked.Objects.Contains( part.GameObject.Root ) || linked.Objects.Count > 128 ) return "root";
		foreach ( var root in linked.Objects )
			foreach ( var item in root.GetComponentsInChildren<Component>( true, true ) )
			{
				if ( --remaining < 0 || item is null ) return "component limit";
				if ( item is ManualLink link )
				{
					if ( !InspectLink( link, part, caller ) ) return "carrier";
					continue;
				}
				if ( item is Ownable || item is ModelRenderer || item is Collider || item is Rigidbody ||
					item is Joint || item is PointLight || item is PointLightEntity ) continue;
				if ( !item.IsValid() || item.GameObject.IsDestroyed ) return "retiring producer";
				// Prop is extensible. A derived prop may contribute additional native signal rows.
				if ( item is BuilderProp || (item is Prop prop && StockProp( prop )) ) continue;
				if ( item is not CircuitComponent && item is not ButtonEntity && item is not CircuitWireBridge )
				{
					// No signal output, so it can't be the source of a wire. A wire into it is still found above, by its link
					// or by the row on this part.
					if ( CircuitPassiveParts.Known( item ) || CircuitServerAdapter.Passive( item ) ) continue;
					return "unknown producer";
				}
				producers.Add( item );
			}
		if ( !producers.Contains( part ) ) return "missing subject";
		foreach ( var source in producers )
			if ( !Outputs( part, source ) ) return "unmatched row";
		if ( carriers.Count != matched.Count || counterparts.Count != carriers.Count ) return "unmatched stamp";
		foreach ( var link in carriers )
			if ( !counterparts.Contains( link ) ) return "unmatched partner";
		authorized = caller is not null && caller.Id != Guid.Empty && Authorized( part, caller );
		return null;
	}

	public string Signature( CircuitEditLoss loss = null )
	{
		var result = "";
		foreach ( var link in carriers )
		{
			// Inspect matched each source carrier to exactly one reciprocal end and signal row.
			// The player sees the port they wired, not the bridge or receiver behind it.
			Component source = link.SignalSource;
			var output = link.SignalOutputId;
			if ( source is CircuitWireBridge bridge ) { source = bridge.Source; output = bridge.Port; }
			Component target = link.SignalTarget;
			var input = link.SignalInputId;
			if ( target is CircuitWireReceiver receiver ) { target = receiver.Part; input = receiver.Port; }
			if ( loss is not null && (!authorized || !loss.Add( source, output, target, input, true )) ) return null;
			var from = link.SignalSource.GameObject.Root.GetComponent<Ownable>( true )?.Owner;
			var to = link.SignalTarget.GameObject.Root.GetComponent<Ownable>( true )?.Owner;
			result += $"|{link.GameObject.Id}/{link.Body.Id}/{link.SignalSource.Id}/{link.SignalOutputId}/{link.SignalTarget.Id}/{link.SignalInputId}/{from?.Id}/{to?.Id}";
		}
		return result;
	}

	public string Remove()
	{
		if ( !authorized || !Networking.IsHost ) return "circuit.refuse.not_yours";
		authorized = false;
		if ( carriers.Count == 0 ) return null;

		// Both direct children must fit before either port changes. The queue
		// shares this window with undo and any earlier resets in the same step.
		var queue = CircuitRemoval.Queue();
		var budget = CircuitSystem.State().Removal;
		if ( !queue.TryBeginImmediate( budget, CircuitPolicy.Current().RemoveObjectsPerTick, carriers.Count * 2 ) )
			return "circuit.refuse.too_fast";
		var mark = CircuitClock.Now();
		try
		{
			// Sandbox disconnects the signal and retires the reciprocal end.
			foreach ( var link in carriers ) link.GameObject.DestroyImmediate();
		}
		finally { queue.EndImmediate( budget, CircuitClock.Now() - mark ); }
		return null;
	}
}
