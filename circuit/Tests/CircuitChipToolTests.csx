/// <summary>
/// The chip tool's host RPCs for the local player: uploads arrive in ordered chunks; Upload
/// places an owned, tracked, undoable chip running the program (or reprograms the chip it hits,
/// keeping wires only with identical ports); Check reports errors without changing anything; Copy sends a
/// chip's program back to the editor; Reset restarts a halted chip. Refusals (cancelled action,
/// errors, missing or damaged upload, too big, chip limit, nothing there)
/// change nothing and post nothing.
/// </summary>
public static class CircuitChipToolTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitChipTestRig();
		var player = Player.FindLocalPlayer();
		check.True( player.IsValid(), "the local player is there" );
		if ( !player.IsValid() ) return check.Result();

		var policy = CircuitChipPolicy.Current();
		var circuitPolicy = CircuitPolicy.Current();
		var spawnRate = circuitPolicy.SpawnsPerSecond;
		var holder = new GameObject( player.GameObject, true, "circuit_test_chip_tool" );
		var tool = holder.AddComponent<CircuitChipTool>( false );
		var listener = rig.Circuit.Object( "circuit_test_chip_listener" ).AddComponent<CircuitTestListener>();
		try
		{
			CircuitLimits.Reset();
			CircuitChipUploads.Compiles().Clear();
			circuitPolicy.SpawnsPerSecond = 0;
			policy.CompilesPerSecond = 0;
			policy.ChunksPerSecond = 0;
			var surface = rig.Circuit.Object( "circuit_test_chip_surface", new Vector3( 0, 3000, 500 ) );
			surface.Tags.Add( "world" );
			var point = new ToolMode.SelectionPoint { GameObject = surface, LocalTransform = new Transform( Vector3.Zero, Rotation.LookAt( Vector3.Up ) ) };

			// Chunks.
			tool.Source = "@outputs Out\nOut = 7";
			var packed = tool.PackedBundle();
			Send( tool, packed, 3 );
			tool.Check();
			check.Equal( null, tool.Refusal, "a whole upload checks" );
			check.Equal( "", tool.Diagnostics, "with no errors" );
			tool.Part( 0, 2, "chip1 0\n" );
			tool.Part( 0, 2, "x" );
			tool.Part( 2, 2, "y" );
			tool.Check();
			check.Equal( "circuit.chip.refuse.bad_upload", tool.Refusal, "chunks out of order are refused" );
			tool.Part( 0, policy.MaxChunks + 1, "x" );
			tool.Check();
			check.Equal( "circuit.chip.refuse.bad_upload", tool.Refusal, "too many chunks are refused" );
			tool.Part( 0, 1, new string( 'x', policy.ChunkChars + 1 ) );
			tool.Check();
			check.Equal( "circuit.chip.refuse.bad_upload", tool.Refusal, "an oversized chunk is refused" );
			tool.Check();
			check.Equal( "circuit.chip.refuse.bad_upload", tool.Refusal, "an upload is used once" );

			Send( tool, new CircuitChipBundle { Source = "X = nope()" }.Pack(), 1 );
			tool.Check();
			check.Equal( "circuit.chip.refuse.errors", tool.Refusal, "Check reports errors" );
			var errors = CircuitChipDiagnostic.Unpack( tool.Diagnostics );
			check.True( errors.Count == 1 && errors[0].Line == 1 && errors[0].Message.Contains( "nope" ), "with their lines" );

			// A cancelled action places nothing.
			listener.Cancel = true;
			Send( tool, packed, 1 );
			tool.Upload( point );
			check.Equal( 1, listener.Started, "the tool action fired" );
			check.Equal( 0, listener.Posted, "a cancelled upload posts nothing" );
			listener.Cancel = false;

			// Place the authored Chip and keep its renderer through reprogramming.
			Send( tool, packed, 1 );
			tool.Upload( point );
			check.Equal( 1, listener.Posted, "an upload posts one tool action" );
			var go = rig.Circuit.Keep( listener.Created?.FirstOrDefault() );
			var chip = go?.Components.Get<CircuitChipComponent>( FindMode.EverythingInSelf );
			check.True( chip is not null && go.Enabled, "it placed an enabled chip" );
			check.Equal( Connection.Local.Id, chip?.Owner?.Id, "owned by the player" );
			check.Equal( "chip", chip?.CatalogId, "under the chip catalogue id" );
			check.Equal( 7.0, chip is null ? -1 : CircuitTestRig.Number( chip ), "running the program" );
			check.Equal( null, tool.Refusal, "the tool hears it worked" );
			if ( chip is null ) return check.Result();
			var housing = go.GetComponent<ModelRenderer>();
			var body = CircuitLooks.Find( "chip" )?.Model();
			check.True( body is not null && !body.IsError && body.Name == "circuit/field/chip.vmdl" &&
				housing.IsValid() && housing.Model == body, "upload uses the authored Chip housing" );

			// Reprogramming keeps wires that still fit.
			var reader = rig.Circuit.Spawn( "gate.negate" );
			Ownable.Set( reader.GameObject, Connection.Local );
			rig.Circuit.Wire( chip, "Out", reader, "A" );
			rig.Run( 1 );
			check.Equal( -7.0, CircuitTestRig.Number( reader ), "wired" );
			var chipPoint = new ToolMode.SelectionPoint { GameObject = go, LocalTransform = new Transform() };
			Send( tool, new CircuitChipBundle { Source = "@outputs Out\nOut = 9" }.Pack(), 1 );
			tool.Upload( chipPoint );
			rig.Run( 1 );
			check.Equal( 2, listener.Posted, "reprogramming posts" );
			check.True( body is not null && housing.IsValid() && go.GetComponent<ModelRenderer>() == housing && housing.Model == body, "reprogramming preserves the housing" );
			check.True( reader.WireInto( "A" )?.Source == chip, "the wire survives the new program" );
			check.Equal( -9.0, CircuitTestRig.Number( reader ), "and carries the new value" );
			Send( tool, new CircuitChipBundle { Source = "@outputs Out Extra\nOut = 9" }.Pack(), 1 );
			tool.Upload( chipPoint );
			check.True( reader.WireInto( "A" )?.Source == chip && chip.Ports.FindOutput( "Extra" ) is null, "layout preview preserves program and wiring" );
			Send( tool, new CircuitChipBundle { Source = "@outputs Out Extra\nOut = 9" }.Pack(), 1 );
			tool.Upload( chipPoint );
			rig.Run( 1 );
			check.True( reader.WireInto( "A" ) is null, "confirmed layout change clears compatible wire" );
			check.True( chip.Ports.FindOutput( "Extra" ) is not null, "new ports appear" );

			Send( tool, new CircuitChipBundle { Source = "@outputs Out:string\nOut = \"x\"" }.Pack(), 1 );
			tool.Upload( chipPoint );
			check.Equal( "circuit.refuse.chip_layout", tool.Refusal, "confirm layout changes even without wires" );
			Send( tool, new CircuitChipBundle { Source = "@outputs Out:string\nOut = \"x\"" }.Pack(), 1 );
			tool.Upload( chipPoint );
			rig.Run( 1 );
			check.True( reader.WireInto( "A" ) is null, "a port that changed kind loses its wire" );

			// Copy.
			tool.Source = "";
			chip.Includes = new List<CircuitChipInclude> { new() { Path = "lib", Source = "function f() { }" } };
			tool.Copy( chipPoint );
			check.Equal( "@outputs Out:string\nOut = \"x\"", tool.Source, "Copy puts the chip's program in the editor" );
			check.True( tool.CopiedIncludes.ContainsKey( "lib" ), "with its includes" );
			check.Equal( 5, listener.Posted, "Copy posts" );

			// Reset.
			Send( tool, new CircuitChipBundle { Source = "@persist R\nR++\nif (R > 1) { error(\"twice\") }\ninterval(20)" }.Pack(), 1 );
			tool.Upload( chipPoint );
			check.Equal( "circuit.refuse.chip_layout", tool.Refusal, "confirm layout changes even without wires" );
			Send( tool, new CircuitChipBundle { Source = "@persist R\nR++\nif (R > 1) { error(\"twice\") }\ninterval(20)" }.Pack(), 1 );
			tool.Upload( chipPoint );
			rig.Run( 2 );
			check.True( !chip.Running, "the chip halted" );
			tool.Reset( chipPoint );
			check.True( chip.Running, "Reset restarts it" );
			check.Equal( 1.0, CircuitChipTestRig.Number( chip, "R" ), "from scratch" );

			// Undo.
			Player.RunUndo( Connection.Local );
			check.True( listener.Undone?.Contains( go ) == true, "the player's undo removes the chip" );

			// Refusals.
			var posted = listener.Posted;
			Send( tool, new CircuitChipBundle { Source = "X = nope()" }.Pack(), 1 );
			tool.Upload( point );
			check.Equal( "circuit.chip.refuse.errors", tool.Refusal, "a program with errors isn't placed" );
			check.True( CircuitChipDiagnostic.Unpack( tool.Diagnostics ).Count == 1, "and the errors come back" );
			tool.Upload( point );
			check.Equal( "circuit.chip.refuse.bad_upload", tool.Refusal, "no upload" );
			Send( tool, packed, 1 );
			tool.Upload( default );
			check.Equal( "circuit.refuse.no_surface", tool.Refusal, "nothing there" );

			policy.MaxSourceChars = 10;
			policy.CompilesPerSecond = 0;
			policy.ChunksPerSecond = 0;
			Send( tool, packed, 1 );
			tool.Upload( point );
			check.Equal( "circuit.chip.refuse.too_big", tool.Refusal, "too big" );
			policy.Reset();

			var mine = rig.Chip( "@persist R", new Vector3( 0, 3000, 600 ) );
			policy.MaxChipsPerPlayer = CircuitChipSystem.ChipsOf( Connection.Local );
			policy.CompilesPerSecond = 0;
			policy.ChunksPerSecond = 0;
			Send( tool, packed, 1 );
			tool.Upload( point );
			check.Equal( "circuit.chip.refuse.limit", tool.Refusal, "at the chip limit" );
			policy.Reset();

			// Compiles and chunks are rate limited per player.
			policy.CompilesPerSecond = 2;
			policy.ChunksPerSecond = 0;
			CircuitChipUploads.Compiles().Clear();
			Send( tool, packed, 1 );
			tool.Check();
			check.Equal( null, tool.Refusal, "the first compile in a second is fine" );
			Send( tool, packed, 1 );
			tool.Check();
			check.Equal( null, tool.Refusal, "so is the second" );
			Send( tool, packed, 1 );
			tool.Check();
			check.Equal( "circuit.refuse.too_fast", tool.Refusal, "a third Check in the same second is refused" );
			Send( tool, packed, 1 );
			tool.Upload( point );
			check.Equal( "circuit.refuse.too_fast", tool.Refusal, "and so is an Upload" );
			tool.Reset( new ToolMode.SelectionPoint { GameObject = mine.GameObject, LocalTransform = new Transform() } );
			check.Equal( "circuit.refuse.too_fast", tool.Refusal, "and a Reset" );
			check.Equal( 2, CircuitChipUploads.Compiles().Count( Connection.Local.Id ), "only the allowed compiles are on record" );
			CircuitChipUploads.Compiles().Clear();
			policy.CompilesPerSecond = 0;
			policy.ChunksPerSecond = 2;
			Send( tool, packed, 1 );
			Send( tool, packed, 1 );
			Send( tool, packed, 1 );
			tool.Check();
			check.Equal( "circuit.chip.refuse.bad_upload", tool.Refusal, "a chunk over ChunksPerSecond spoils the upload" );
			tool.Source = "";
			tool.Copy( new ToolMode.SelectionPoint { GameObject = mine.GameObject, LocalTransform = new Transform() } );
			check.True( tool.Source == "" && tool.Refusal == "circuit.refuse.too_fast", "a Copy counts against ChunksPerSecond too" );
			policy.Reset();

			check.Equal( posted, listener.Posted, "refusals post nothing" );
			check.True( mine.IsValid(), "the chip that filled the limit is untouched" );
		}
		finally
		{
			policy.Reset();
			circuitPolicy.SpawnsPerSecond = spawnRate;
			CircuitLimits.Reset();
			CircuitChipUploads.Compiles().Clear();
			holder.DestroyImmediate();
			rig.Dispose();
		}

		return check.Result();
	}

	/// <summary>
	/// Sends <paramref name="packed"/> to the tool in <paramref name="parts"/> chunks.
	/// </summary>
	static void Send( CircuitChipTool tool, string packed, int parts )
	{
		var size = Math.Max( 1, (packed.Length + parts - 1) / parts );
		var count = (packed.Length + size - 1) / size;
		for ( var i = 0; i < count; i++ ) tool.Part( i, count, packed.Substring( i * size, Math.Min( size, packed.Length - i * size ) ) );
	}
}
