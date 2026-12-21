/// <summary>Keep the identity of every used input, including disconnected zeroes.</summary>
[Hide]
public class CircuitMultiGate : CircuitComponent
{
	public static readonly string[] Names = { "A", "B", "C", "D", "E", "F", "G", "H" };
	[Property, Hide, Sync( SyncFlags.FromHost )] public int Slots { get; set; }
	int displayed = -1;
	public virtual bool Expandable => false;

	public void Configure( CircuitPorts ports )
	{
		if ( displayed == Slots ) return;
		displayed = Slots;
		if ( !Expandable ) return;
		var type = ports.Inputs[0].Type;
		bool spare = (Slots & 3) != 3;
		for ( int i = 2; i < 8; i++ )
		{
			bool used = (Slots & (1 << i)) != 0;
			var name = Names[i];
			if ( used || !spare )
			{
				if ( ports.FindInput( name ) is null ) ports.Input( name, type );
				if ( !used ) spare = true;
			}
			else ports.RemoveInput( name );
		}
	}

	// Native setters are called even for zero. Register the slot before accepting
	// the value so newly exposed native inputs exist even when connected out of order.
	protected void Signal( int index, CircuitValue value )
	{
		if ( !Networking.IsHost ) return;
		var added = Expandable && (Slots & (1 << index)) == 0;
		if ( added ) Slots |= 1 << index;
		if ( Accept( Names[index], value ) || added ) Refresh();
	}

	public void Connected( string id )
	{
		var i = System.Array.IndexOf( Names, id );
		if ( !Expandable || i < 0 || (Slots & (1 << i)) != 0 ) return;
		Slots |= 1 << i;
		if ( i >= 2 ) Refresh();
	}

	// Only occupied expansion slots can be dismissed. Never run this during evaluation.
	public int ForgettableMask() => Available( 0xfc );

	int Available( int requested )
	{
		if ( !Expandable ) return 0;
		var mask = Slots & requested;
		if ( mask == 0 ) return 0;
		for ( int i = 2; i < Names.Length; i++ )
		{
			var bit = 1 << i;
			if ( (mask & bit) != 0 && IsWired( Names[i] ) ) mask &= ~bit;
		}
		if ( mask == 0 ) return 0;

		// Each native pair may have only one replicated stamp so far.
		// Include disabled links and inspect the partner without walking its hierarchy.
		foreach ( var link in GameObject.Root.GetComponentsInChildren<ManualLink>( true, true ) )
		{
			if ( !link.IsValid() ) continue;
			mask &= ~NativeBit( link );
			if ( mask == 0 ) break;
			var body = link.Body;
			if ( !body.IsValid() ) continue;
			var partner = body.GetComponent<ManualLink>( true );
			if ( partner.IsValid() ) mask &= ~NativeBit( partner );
			if ( mask == 0 ) break;
		}
		return mask;
	}

	int NativeBit( ManualLink link )
	{
		if ( link.SignalTarget != this ) return 0;
		var id = link.SignalInputId;
		for ( int i = 2; i < Names.Length; i++ )
			if ( string.Equals( id, Names[i], StringComparison.OrdinalIgnoreCase ) ) return 1 << i;
		return 0;
	}

	int RemovableBit( string id )
	{
		var i = System.Array.IndexOf( Names, id );
		return i < 2 ? 0 : Available( 1 << i );
	}

	public bool CanForget( string id ) => RemovableBit( id ) != 0;

	public bool Forget( string id )
	{
		if ( !Networking.IsHost ) return false;
		var bit = RemovableBit( id );
		if ( bit == 0 ) return false;
		var port = Ports.FindInput( id );
		if ( port is not null ) port.Value = CircuitValue.Default( port.Type );
		Slots &= ~bit;
		Refresh();
		return true;
	}
}
