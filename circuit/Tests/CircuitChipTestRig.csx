/// <summary>
/// Test helper for Chip: places chips running a program (owned by the local player), compiles
/// programs to read their errors, reads globals, and runs host ticks. Destroys everything it
/// made. Make one per test and call <see cref="Dispose"/> in a finally block.
/// </summary>
public sealed class CircuitChipTestRig
{
	readonly CircuitTestRig circuit = new();
	readonly List<CircuitChipComponent> chips = new();
	readonly int initialTotal = CircuitChipSystem.State().HologramsTotal;
	readonly int initialLocal = CircuitChipSystem.HologramsOf( Connection.Local );

	/// <summary>
	/// The Circuit rig underneath, for gates, wires and feeding inputs.
	/// </summary>
	public CircuitTestRig Circuit => circuit;

	/// <summary>
	/// A new chip at <paramref name="position"/> running <paramref name="source"/>, owned by the
	/// local player unless <paramref name="owned"/> is false.
	/// </summary>
	public CircuitChipComponent Chip( string source, Vector3 position = default, bool owned = true )
	{
		var go = new GameObject( false, "circuit_test_chip" );
		go.WorldPosition = position;
		circuit.Keep( go );

		var chip = go.AddComponent<CircuitChipComponent>();
		chips.Add( chip );
		chip.Source = source;
		chip.CatalogId = "chip";
		if ( owned ) Ownable.Set( go, Connection.Local );
		CircuitChipSystem.State().Fresh.Add( chip );

		go.Enabled = true;
		return chip;
	}

	/// <summary>
	/// A new chip running <paramref name="source"/> at <paramref name="position"/>, owned by nobody but
	/// keyed to the simulated owner <paramref name="owner"/> (CircuitOwners) before it comes alive, so
	/// Circuit counts it under that owner. The caller empties the seam (CircuitOwners.Clear) afterwards.
	/// </summary>
	public CircuitChipComponent ChipFor( Guid owner, string source, Vector3 position = default )
	{
		var go = new GameObject( false, "circuit_test_simulated_chip" );
		go.WorldPosition = position;
		circuit.Keep( go );

		var chip = go.AddComponent<CircuitChipComponent>();
		chips.Add( chip );
		chip.Source = source;
		chip.CatalogId = "chip";
		CircuitOwners.State().Simulated.Add( owner );
		CircuitOwners.State().Keys[go] = owner;
		CircuitChipSystem.State().Fresh.Add( chip );

		go.Enabled = true;
		return chip;
	}

	/// <summary>
	/// The program state of <paramref name="chip"/> (null when it isn't running).
	/// </summary>
	public static CircuitChipRuntime Runtime( CircuitChipComponent chip ) => CircuitChipSystem.Runtime( chip );

	/// <summary>
	/// The global <paramref name="name"/> of a running chip, or null.
	/// </summary>
	public static object Get( CircuitChipComponent chip, string name )
	{
		var machine = CircuitChipSystem.Machine( chip );
		var global = machine?.Code.Global( name );
		return global is null ? null : machine.Runtime.Globals[global.Slot];
	}

	/// <summary>
	/// The number global <paramref name="name"/> of a running chip, or NaN.
	/// </summary>
	public static double Number( CircuitChipComponent chip, string name ) => Get( chip, name ) is double d ? d : double.NaN;

	/// <summary>
	/// The string global <paramref name="name"/> of a running chip, or null.
	/// </summary>
	public static string Text( CircuitChipComponent chip, string name ) => Get( chip, name ) as string;

	/// <summary>
	/// Runs <paramref name="source"/> on a fresh chip and gives its persist global R (declare it
	/// with the type you want, e.g. "@persist R:string"). The chip is removed again, so many
	/// evaluations stay under the per-player chip limit.
	/// </summary>
	public object Eval( string source )
	{
		var chip = Chip( source );
		var result = Get( chip, "R" );
		chip.Enabled = false;
		chip.GameObject.Destroy();
		CircuitSystem.Prune();
		return result;
	}

	/// <summary>
	/// Evaluates the number expression <paramref name="expression"/> on a fresh chip.
	/// </summary>
	public double Num( string expression ) => Eval( "@persist R:number\nR = " + expression ) is double d ? d : double.NaN;

	/// <summary>
	/// Evaluates the string expression <paramref name="expression"/> on a fresh chip.
	/// </summary>
	public string Str( string expression ) => Eval( "@persist R:string\nR = " + expression ) as string;

	/// <summary>
	/// Runs <paramref name="statements"/> (which set the number R) on a fresh chip and gives R.
	/// </summary>
	public double NumOf( string statements ) => Eval( "@persist R:number\n" + statements ) is double d ? d : double.NaN;

	/// <summary>
	/// Runs <paramref name="statements"/> (which set the string R) on a fresh chip and gives R.
	/// </summary>
	public string StrOf( string statements ) => Eval( "@persist R:string\n" + statements ) as string;

	/// <summary>
	/// Runs <paramref name="statements"/> (which set the vector R) on a fresh chip and gives R.
	/// </summary>
	public Vector3 VecOf( string statements ) => Eval( "@persist R:vector\n" + statements ) is Vector3 v ? v : new Vector3( float.NaN );

	/// <summary>
	/// Evaluates the vector expression <paramref name="expression"/> on a fresh chip.
	/// </summary>
	public Vector3 Vec( string expression ) => Eval( "@persist R:vector\nR = " + expression ) is Vector3 v ? v : new Vector3( float.NaN );

	/// <summary>
	/// Compiles <paramref name="source"/> and gives its errors, one per line ("" when it compiles).
	/// </summary>
	public static string Errors( string source )
	{
		var code = CircuitChipCompiler.Compile( source );
		return string.Join( "\n", code.Diagnostics.Select( x => x.ToString() ) );
	}

	/// <summary>
	/// The halt reason of <paramref name="chip"/> ("" while it runs).
	/// </summary>
	public static string Error( CircuitChipComponent chip ) => chip.Error ?? "";

	/// <summary>
	/// Runs host ticks of <paramref name="delta"/> seconds.
	/// </summary>
	public void Run( int ticks, float delta = 0.02f ) => circuit.Run( ticks, delta );

	/// <summary>
	/// Destroys everything the rig made.
	/// </summary>
	public void Dispose()
	{
		var retained = 0;
		try
		{
			foreach ( var chip in chips )
			{
				var runtime = Runtime( chip );
				// Destroy is deferred past the next synchronous test. Let OnDisabled
				// release the slots before the underlying rig schedules destruction.
				if ( chip.IsValid() && chip.GameObject.IsValid() && !chip.GameObject.IsDestroyed )
					chip.Enabled = false;
				else if ( runtime is not null && runtime.Holograms.Count > 0 )
					// An earlier explicit Destroy can leave a machine awaiting OnDisabled.
					// The normal hook forgets it, so later teardown cannot fire it twice.
					CircuitChipHost.Hooks().Removed?.Invoke( chip );

				if ( runtime is not null ) retained += runtime.Holograms.Count;
			}
		}
		finally
		{
			chips.Clear();
			circuit.Dispose();
		}

		var total = CircuitChipSystem.State().HologramsTotal;
		var local = CircuitChipSystem.HologramsOf( Connection.Local );
		if ( retained != 0 || total != initialTotal || local != initialLocal )
			throw new Exception( $"Chip fixture retained {retained} slots, total {initialTotal} to {total}, local {initialLocal} to {local}" );
	}
}
