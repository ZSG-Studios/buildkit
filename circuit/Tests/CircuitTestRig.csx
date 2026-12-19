/// <summary>
/// Test helper: spawns Circuit components on fresh objects, wires and feeds them the way the
/// host does, and destroys everything it made. Make one per test and call <see cref="Dispose"/>
/// in a finally block.
/// </summary>
public sealed class CircuitTestRig
{
	readonly List<GameObject> made = new();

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
	/// Wires <c>source.output</c> into <c>target.input</c> as the local player and turns the link
	/// pair on, as the wire tool does. Returns the refusal reason, or null.
	/// </summary>
	public string Wire( CircuitComponent source, string output, CircuitComponent target, string input )
	{
		var result = CircuitWiring.Link( new CircuitLinkRequest { Caller = Connection.Local, Source = source, Output = output, Target = target, Input = input } );
		if ( result.Ok ) Enable( result.Object );
		return result.Reason;
	}

	/// <summary>
	/// Turns on a link pair the host made disabled: the target side and its other end.
	/// </summary>
	public static void Enable( GameObject link )
	{
		if ( !link.IsValid() ) return;

		var other = link.Components.Get<ManualLink>( FindMode.EverythingInSelf )?.Body;
		if ( other.IsValid() ) other.Enabled = true;
		link.Enabled = true;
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
	/// Destroys everything the rig made and lets the host forget it.
	/// </summary>
	public void Dispose()
	{
		foreach ( var go in made )
		{
			if ( go.IsValid() ) go.Destroy();
		}

		made.Clear();
		CircuitSystem.Prune();
	}
}
