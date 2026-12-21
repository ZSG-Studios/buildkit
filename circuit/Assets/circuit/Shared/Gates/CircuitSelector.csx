[Hide]
public class CircuitSelector : CircuitComponent
{
	[Property, Hide, Sync( SyncFlags.FromHost )] public int Binding { get; set; }
	int applied = -1;
	// Host-only transient state. Output wires are saved on their consumers, which
	// can be enabled in a later slice of the same paste.
	public bool CheckSavedBinding { get; set; }
	public int SavedOutputBinding { get; set; }
	bool watchNative;
	ManualLink carrier;
	int nativeCursor;

	public void RestoreConsumer( CircuitPort input )
	{
		if ( Binding != 0 || input is null || input.Auto ) return;
		var kind = input.Type;
		// Number and Bool accept one another. Preserve the original output type
		// when an earlier sweep ran before the consumer became active.
		if ( SavedOutputBinding > 0 && SavedOutputBinding <= 8 &&
			CircuitTypes.Compatible( (CircuitType)(SavedOutputBinding - 1), kind ) )
			kind = (CircuitType)(SavedOutputBinding - 1);
		Bind( kind );
	}

	// Control links do not participate in inference. Native data pins are analog.
	bool NativeInput( ManualLink link )
	{
		if ( !link.IsValid() || link.GameObject.IsDestroyed || link.SignalTarget != this || string.IsNullOrEmpty( link.SignalInputId ) ) return false;
		var input = Ports.FindInput( link.SignalInputId );
		return input is not null && input.Id != "Condition" && input.Id != "Index";
	}

	bool NativePair( ManualLink link )
	{
		if ( !link.IsValid() || link.GameObject.IsDestroyed ) return false;
		return NativeInput( link ) || (link.Body.IsValid() && !link.Body.IsDestroyed && NativeInput( link.Body.GetComponent<ManualLink>( true ) ));
	}

	// Remember one witness only when a native connection retains a concrete type.
	public bool HasNativeData()
	{
		carrier = null;
		watchNative = false;
		if ( NativeLinked() )
		{
			watchNative = Binding != 0;
			return true;
		}
		foreach ( var link in GameObject.Root.GetComponentsInChildren<ManualLink>( true, true ) )
		{
			if ( !NativePair( link ) ) continue;
			if ( Binding != 0 )
			{
				carrier = link;
				watchNative = true;
			}
			return true;
		}
		return false;
	}

	// A steady zero need never invoke a setter. Visit at most eight direct
	// children per host sweep, including stock links stamped on the opposite end.
	bool FindNativeInput()
	{
		var children = GameObject.Children;
		if ( children.Count == 0 ) return false;
		if ( nativeCursor >= children.Count ) nativeCursor = 0;
		var stop = Math.Min( children.Count, nativeCursor + 8 );
		while ( nativeCursor < stop )
		{
			var child = children[nativeCursor];
			nativeCursor++;
			if ( !child.IsValid() || child.IsDestroyed ) continue;
			var link = child.Components.Get<ManualLink>( FindMode.EverythingInSelf );
			if ( !NativePair( link ) ) continue;
			carrier = link;
			nativeCursor = 0;
			return true;
		}
		return false;
	}

	// Ask ResetSelection to verify remaining wires only on a first delivery
	// without a known carrier or when the remembered witness disappears.
	public bool CheckNativeBinding()
	{
		if ( Binding == 0 )
		{
			if ( NativeLinked() || FindNativeInput() )
			{
				Bind( CircuitType.Number );
				watchNative = true;
			}
			return false;
		}
		if ( !watchNative ) return false;
		if ( NativeLinked() || (NativePair( carrier ) && carrier.GameObject.Root == GameObject.Root) ) return false;
		watchNative = false;
		carrier = null;
		return true;
	}

	public bool CanBind( CircuitType kind )
	{
		if ( (int)kind < 0 || (int)kind > (int)CircuitType.Table ) return false;
		if ( Binding != 0 ) return CircuitTypes.Compatible( (CircuitType)(Binding - 1), kind );
		return kind == CircuitType.Number || kind == CircuitType.Bool || !HasNativeData();
	}

	protected void ReceiveData( string id, float value )
	{
		if ( !Networking.IsHost ) return;
		if ( Binding == 0 )
		{
			Bind( CircuitType.Number );
			watchNative = true;
		}
		if ( Binding == 1 + (int)CircuitType.Number || Binding == 1 + (int)CircuitType.Bool ) Receive( id, value );
	}

	public void Bind( CircuitType kind )
	{
		if ( Binding != 0 || !CanBind( kind ) ) return;
		SavedOutputBinding = 0;
		Binding = 1 + (int)kind;
		// Ports applies the binding lazily on both host and replica.
		UpdateTypes( Ports );
	}

	public void UpdateTypes( CircuitPorts ports )
	{
		if ( applied == Binding ) return;
		applied = Binding;
		var kind = Binding > 0 && Binding <= 8 ? (CircuitType)(Binding - 1) : CircuitType.Number;
		foreach ( var input in ports.Inputs )
			if ( input.Id != "Condition" && input.Id != "Index" ) input.Bind( kind, Binding == 0 );
		ports.FindOutput( "Out" )?.Bind( kind, Binding == 0 );
	}
}
