/// <summary>
/// Test helper: spawns Circuit components on fresh objects, wires and feeds them the way the
/// host does, and destroys everything it made. Make one per test and call <see cref="Dispose"/>
/// in a finally block.
/// </summary>
public sealed class CircuitTestRig
{
	readonly List<GameObject> made = new();
	System.Func<double> realClock;
	bool driven;

	/// <summary>
	/// Puts Circuit on a clock that moves <paramref name="msPerReading"/> each time it is read, so a
	/// time budget lasts the same number of items on any PC and a stall can't use it up. It lasts until
	/// <see cref="RealClock"/> or <see cref="Dispose"/>; a test that spans frames ends it before each frame ends.
	/// </summary>
	public void DriveClock( double msPerReading )
	{
		RealClock();
		var clock = CircuitClock.State();
		var now = CircuitClock.Now();
		realClock = clock.Override;
		driven = true;
		clock.Override = () =>
		{
			now += msPerReading;
			return now;
		};
	}

	/// <summary>
	/// Puts the clock back that <see cref="DriveClock"/> replaced.
	/// </summary>
	public void RealClock()
	{
		if ( !driven ) return;
		CircuitClock.State().Override = realClock;
		realClock = null;
		driven = false;
	}

	/// <summary>
	/// A new enabled object at <paramref name="position"/> carrying the catalogue component <paramref name="id"/>.
	/// </summary>
	public CircuitComponent Spawn( string id, Vector3 position = default )
	{
		var go = Object( "circuit_test_" + id, position );
		var component = CircuitCatalog.Find( id ).Create( go );
		component.CatalogId = id;
		return component;
	}

	/// <summary>
	/// A new empty enabled object that is destroyed with the rig.
	/// </summary>
	public GameObject Object( string name, Vector3 position = default )
	{
		var go = new GameObject( true, name );
		go.WorldPosition = position;
		made.Add( go );
		return go;
	}

	/// <summary>
	/// Keeps <paramref name="go"/> to destroy with the rig.
	/// </summary>
	public GameObject Keep( GameObject go )
	{
		if ( go.IsValid() ) made.Add( go );
		return go;
	}

	/// <summary>
	/// Wires <c>source.output</c> into <c>target.input</c> as the local player, on the local
	/// player's plain undo group (0), the way the host does. A wire is data: there is no link pair
	/// to turn on. Returns the refusal reason, or null.
	/// </summary>
	public string Wire( CircuitComponent source, string output, CircuitComponent target, string input )
	{
		var result = CircuitWiring.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = source, Output = output, Target = target, Input = input } );
		return result.Reason;
	}

	/// <summary>
	/// Starts a new tick (so the loop guard doesn't hold back the evaluation), puts
	/// <paramref name="value"/> into an input as a wire would, and lets the host evaluate.
	/// </summary>
	public void Feed( CircuitComponent component, string input, CircuitValue value )
	{
		CircuitSystem.Step( 0 );
		if ( component.Accept( input, value ) ) CircuitSystem.InputChanged( component );
	}

	/// <summary>
	/// Feeds a number.
	/// </summary>
	public void Feed( CircuitComponent component, string input, double value ) => Feed( component, input, CircuitValue.Of( value ) );

	/// <summary>
	/// Feeds on or off.
	/// </summary>
	public void Feed( CircuitComponent component, string input, bool value ) => Feed( component, input, CircuitValue.Of( value ) );

	/// <summary>
	/// Feeds text.
	/// </summary>
	public void Feed( CircuitComponent component, string input, string value ) => Feed( component, input, CircuitValue.Of( value ) );

	/// <summary>
	/// Feeds a vector.
	/// </summary>
	public void Feed( CircuitComponent component, string input, Vector3 value ) => Feed( component, input, CircuitValue.Of( value ) );

	/// <summary>
	/// Feeds an angle.
	/// </summary>
	public void Feed( CircuitComponent component, string input, Angles value ) => Feed( component, input, CircuitValue.Of( value ) );

	/// <summary>
	/// Runs host ticks of <paramref name="delta"/> seconds.
	/// </summary>
	public void Run( int ticks, float delta )
	{
		for ( var i = 0; i < ticks; i++ ) CircuitSystem.Step( delta );
	}

	/// <summary>
	/// An output as a number.
	/// </summary>
	public static double Number( CircuitComponent component, string output = "Out" ) => component.Output( output )?.Number ?? double.NaN;

	/// <summary>
	/// An output as on or off.
	/// </summary>
	public static bool Bool( CircuitComponent component, string output = "Out" ) => component.Output( output )?.IsOn ?? false;

	/// <summary>
	/// An output as text.
	/// </summary>
	public static string Text( CircuitComponent component, string output = "Out" ) => component.Output( output )?.Text;

	/// <summary>
	/// An output as a vector.
	/// </summary>
	public static Vector3 Vector( CircuitComponent component, string output = "Out" ) => component.Output( output )?.Vector ?? Vector3.Zero;

	/// <summary>
	/// Destroys everything the rig made and lets the host forget it. The wire-undo tokens this
	/// rig's wires went into go too (their wires are gone with the roots).
	/// </summary>
	public void Dispose()
	{
		RealClock();
		foreach ( var go in made )
		{
			if ( go.IsValid() ) go.Destroy();
		}

		made.Clear();
		CircuitSystem.State().UndoTokens.Clear();
		CircuitSystem.Prune();
	}
}
