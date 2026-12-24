/// <summary>
/// Test helper: places an example through the helper's own call (the real host RPC), hands back
/// its parts, and removes everything afterwards.
/// </summary>
public sealed class CircuitExampleRig
{
	readonly List<GameObject> made = new();
	public CircuitCheck Check { get; set; } = new();

	public bool Place( string id )
	{
		CircuitLimits.Reset();
		CircuitExamples.Spawn( id );
		var builder = CircuitExampleBuilder.Instance;
		made.AddRange( builder.Last );
		Check.True( builder.LastRefusal is null && builder.Last.Count > 1, $"{id} is placed (refused: {builder.LastRefusal})" );
		foreach ( var go in made )
			Check.True( go.GetComponent<Ownable>( true )?.Owner == Connection.Local, $"the player owns {go.Name}" );
		return builder.LastRefusal is null;
	}

	/// <summary>The part with this device label.</summary>
	public CircuitComponent Part( string label )
	{
		foreach ( var go in made )
			if ( go.GetComponent<CircuitComponent>() is { } part && part.WireLabel == label ) return part;
		return null;
	}

	public IEnumerable<GameObject> Objects => made;

	public static void Run( int ticks = 4 )
	{
		for ( var i = 0; i < ticks; i++ ) CircuitSystem.Step( 0.02f );
	}

	/// <summary>Presses a button the way Use does.</summary>
	public void Press( CircuitButton button )
	{
		CircuitLimits.Reset();
		button.PressFrom( Connection.Local, true );
		Run();
	}

	public void Release( CircuitButton button )
	{
		button.PressFrom( Connection.Local, false );
		Run();
	}

	public string Finish()
	{
		foreach ( var go in made )
			if ( go.IsValid() && !go.IsDestroyed ) go.DestroyImmediate();
		CircuitLimits.Reset();
		return Check.Result();
	}
}
