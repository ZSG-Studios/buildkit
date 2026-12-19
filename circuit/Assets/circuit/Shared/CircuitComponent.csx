/// <summary>
/// Anything Circuit can wire: gates now, sensors, screens and controls later. A component declares
/// its ports in <see cref="DefinePorts"/>, reads its inputs and sets its outputs in
/// <see cref="Evaluate"/>, and may run every tick in <see cref="Think"/>. The host's CircuitSystem
/// calls Evaluate whenever an input changes, at most a few times per tick.
///
/// Number and Bool ports are also real Sandbox signal ports: declare a <c>[SignalInput.Analog]</c>
/// float property whose setter calls <see cref="Receive(string, float)"/>, and a
/// <c>[SignalOutput.Analog]</c> SignalOutput property, declare its port with native: true and
/// return the property from <see cref="NativeOutput"/>.
/// </summary>
[Icon( "memory" )]
public class CircuitComponent : Component
{
	CircuitPorts ports;

	/// <summary>
	/// This component's ports, declared by <see cref="DefinePorts"/> on first use.
	/// </summary>
	public CircuitPorts Ports
	{
		get
		{
			if ( ports is null )
			{
				ports = new CircuitPorts();
				DefinePorts( ports );
			}

			return ports;
		}
	}

	/// <summary>
	/// The wires feeding this component's inputs. Saved, so dupes and saves keep them.
	/// </summary>
	[Property, Hide]
	public List<CircuitWire> Wires { get; set; } = new();

	/// <summary>
	/// Which catalogue entry this component was made from, so tools can copy it. Set by the spawner.
	/// </summary>
	[Property, Hide]
	public string CatalogId { get; set; }

	/// <summary>
	/// The live port values as one line, kept current by the host for the inspect tool.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public string Readout { get; set; }

	/// <summary>
	/// Whether <see cref="Think"/> should run every tick (timers, pulses, delays).
	/// </summary>
	public virtual bool Thinks => false;

	/// <summary>
	/// Declare the inputs and outputs here, in display order.
	/// </summary>
	protected virtual void DefinePorts( CircuitPorts ports ) { }

	/// <summary>
	/// Read the inputs and set the outputs. Runs on the host when an input changed.
	/// </summary>
	protected virtual void Evaluate() { }

	/// <summary>
	/// Runs on the host once per tick when <see cref="Thinks"/> is true.
	/// </summary>
	protected virtual void Think( float delta ) { }

	/// <summary>
	/// Runs <see cref="Evaluate"/>. Called by the host's CircuitSystem.
	/// </summary>
	public void RunEvaluate() => Evaluate();

	/// <summary>
	/// Runs <see cref="Think"/> for one tick of <paramref name="delta"/> seconds. Called by the host's CircuitSystem.
	/// </summary>
	public void RunThink( float delta ) => Think( delta );

	/// <summary>
	/// Runs on the host when another component sends <paramref name="value"/> in
	/// <paramref name="slot"/> on the channel this one joined (see <see cref="CircuitHostHooks.Join"/>).
	/// </summary>
	public virtual void Hear( string channel, string slot, CircuitValue value ) { }

	/// <summary>
	/// The player who owns this component's object (its Ownable), or null.
	/// </summary>
	public Connection Owner => GetComponentInParent<Ownable>( true )?.Owner;

	/// <summary>
	/// The value of an input, or null when there's no such input.
	/// </summary>
	public CircuitValue Input( string id ) => Ports.FindInput( id )?.Value;

	/// <summary>
	/// The value of an output, or null when there's no such output.
	/// </summary>
	public CircuitValue Output( string id ) => Ports.FindOutput( id )?.Value;

	/// <summary>
	/// The wire feeding an input, or null.
	/// </summary>
	public CircuitWire WireInto( string inputId )
	{
		foreach ( var wire in Wires )
		{
			if ( wire is not null && string.Equals( wire.Input, inputId, StringComparison.OrdinalIgnoreCase ) ) return wire;
		}

		return null;
	}

	/// <summary>
	/// Puts a delivered value into an input, converted to the input's kind. Returns whether the
	/// input changed. Called by the host's CircuitSystem; doesn't evaluate by itself.
	/// </summary>
	public bool Accept( string inputId, CircuitValue value )
	{
		var port = Ports.FindInput( inputId );
		if ( port is null || value is null ) return false;

		var converted = value.To( port.Type );
		if ( port.Value.Same( converted ) ) return false;

		port.Value = converted;
		return true;
	}

	/// <summary>
	/// Sends every Number and Bool output to its stock Sandbox wires again. Sandbox inputs such as
	/// thrusters act on each delivery, so the host repeats this every tick.
	/// </summary>
	public void EmitNative()
	{
		foreach ( var port in Ports.Outputs ) Emit( port );
	}

	/// <summary>
	/// Every port and its value on one line: "A = 1, B = 2 → Out = 3".
	/// </summary>
	public string Describe()
	{
		var inputs = string.Join( ", ", Ports.Inputs.Select( x => $"{x.Id} = {x.Value}" ) );
		var outputs = string.Join( ", ", Ports.Outputs.Select( x => $"{x.Id} = {x.Value}" ) );
		if ( inputs.Length == 0 ) return outputs;
		if ( outputs.Length == 0 ) return inputs;

		return inputs + " → " + outputs;
	}

	/// <summary>
	/// An input as a number (Bool inputs read 1 or 0).
	/// </summary>
	protected double Number( string id ) => Input( id )?.Number ?? 0;

	/// <summary>
	/// An input as on or off.
	/// </summary>
	protected bool Bool( string id ) => Input( id )?.IsOn ?? false;

	/// <summary>
	/// A String input.
	/// </summary>
	protected string Text( string id ) => Input( id )?.Text ?? "";

	/// <summary>
	/// A Vector input.
	/// </summary>
	protected Vector3 Vector( string id ) => Input( id )?.Vector ?? Vector3.Zero;

	/// <summary>
	/// An Angle input.
	/// </summary>
	protected Angles Angle( string id ) => Input( id )?.Angle ?? Angles.Zero;

	/// <summary>
	/// Sets an output. When the value changed, the host delivers it down the output's wires.
	/// </summary>
	protected void Set( string id, CircuitValue value )
	{
		var port = Ports.FindOutput( id );
		if ( port is null || value is null ) return;

		var converted = value.To( port.Type );
		if ( port.Value.Same( converted ) ) return;

		port.Value = converted;
		Emit( port );
		CircuitHost.Hooks().OutputChanged?.Invoke( this, port );
	}

	/// <summary>
	/// Sets a Number (or Bool) output.
	/// </summary>
	protected void Set( string id, double value ) => Set( id, CircuitValue.Of( value ) );

	/// <summary>
	/// Sets a Bool (or Number) output.
	/// </summary>
	protected void Set( string id, bool value ) => Set( id, CircuitValue.Of( value ) );

	/// <summary>
	/// Sets a String output.
	/// </summary>
	protected void Set( string id, string value ) => Set( id, CircuitValue.Of( value ) );

	/// <summary>
	/// Sets a Vector output.
	/// </summary>
	protected void Set( string id, Vector3 value ) => Set( id, CircuitValue.Of( value ) );

	/// <summary>
	/// Sets an Angle output.
	/// </summary>
	protected void Set( string id, Angles value ) => Set( id, CircuitValue.Of( value ) );

	/// <summary>
	/// For the setter of a native <c>[SignalInput]</c> property: a stock Sandbox wire delivered a number.
	/// </summary>
	protected void Receive( string id, float value ) => Receive( id, CircuitValue.Of( (double)value ) );

	/// <summary>
	/// For the setter of a native <c>[SignalInput]</c> property: a stock Sandbox wire delivered on or off.
	/// </summary>
	protected void Receive( string id, bool value ) => Receive( id, CircuitValue.Of( value ) );

	void Receive( string id, CircuitValue value )
	{
		if ( Accept( id, value ) ) CircuitHost.Hooks().InputChanged?.Invoke( this );
	}

	/// <summary>
	/// Asks the host to evaluate this component again, for a setting that changed. Does nothing
	/// on clients or while the component isn't live.
	/// </summary>
	protected void Refresh()
	{
		if ( Networking.IsHost ) CircuitHost.Hooks().InputChanged?.Invoke( this );
	}

	/// <summary>
	/// <paramref name="value"/> clamped to <paramref name="min"/>…<paramref name="max"/>, or
	/// <paramref name="fallback"/> when it isn't a real number.
	/// </summary>
	protected static float Clean( float value, float min, float max, float fallback )
	{
		return float.IsFinite( value ) ? Math.Clamp( value, min, max ) : fallback;
	}

	/// <summary>
	/// The Sandbox signal output mirroring the native output <paramref name="id"/>. Components with
	/// native outputs override this. It's a method, not a stored delegate, because the script host
	/// won't run a component's lambda from another script file.
	/// </summary>
	protected virtual SignalOutput NativeOutput( string id ) => null;

	void Emit( CircuitPort port )
	{
		if ( !Networking.IsHost || !port.Native ) return;

		var output = NativeOutput( port.Id );
		if ( output is null ) return;

		if ( port.Type == CircuitType.Bool ) output.Emit( this, port.Value.IsOn );
		else output.Emit( this, (float)port.Value.Number );
	}

	protected override void OnEnabled()
	{
		base.OnEnabled();

		if ( Networking.IsHost ) CircuitHost.Hooks().Attach?.Invoke( this );
	}

	protected override void OnDisabled()
	{
		if ( Networking.IsHost ) CircuitHost.Hooks().Detach?.Invoke( this );

		base.OnDisabled();
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost ) CircuitHost.Hooks().Tick?.Invoke();
	}
}
