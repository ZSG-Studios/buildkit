using Sandbox.UI;

/// <summary>
/// Ports are visible and can be added without knowing the syntax: the editor lists the draft's
/// @inputs/@outputs, its buttons write them, the added ports reach a chip through a real upload,
/// and the tool's status names the aimed chip's ports. Commas read; names differing only in case
/// are refused instead of losing a port. Run in Play over several frames, because the real
/// panel receives its queued clicks on the next one.
/// </summary>
public sealed class CircuitChipPortEditTests
{
	static readonly CircuitChipPortEditTests test = new();
	CircuitCheck check;
	CircuitChipTestRig rig;
	CircuitChipPolicy policy;
	int compiles, chunks;
	GameObject holder;
	CircuitChipTool tool;
	CircuitChipEditor panel;
	int step;

	public static string Run() => test.Advance();

	public static string Cleanup()
	{
		if ( test.rig is not null )
		{
			test.policy.CompilesPerSecond = test.compiles;
			test.policy.ChunksPerSecond = test.chunks;
			test.panel?.Delete( true );
			test.holder.Destroy();
			test.rig.Dispose();
			test.rig = null;
			test.holder = null;
			test.tool = null;
			test.panel = null;
		}

		test.step = 0;
		return "";
	}

	string Advance()
	{
		var player = Player.FindLocalPlayer();
		if ( !Networking.IsHost || !player.IsValid() ) return "Requires a local host";
		switch ( step++ )
		{
			case 0: return Setup( player );
			// One click per frame, so each is handled before the next is queued.
			case 1: return Name( "speed", "add_input" );
			case 2: return Click( Type( "vector" ) );
			case 3: return Name( "Target", "add_input" );
			case 4: return Click( Type( "bool" ) );
			case 5: return Name( "On", "add_output" );
			default: return Verify( player );
		}
	}

	string Setup( Player player )
	{
		check = new CircuitCheck();
		rig = new CircuitChipTestRig();
		holder = new GameObject( player.GameObject, true, "chip_port_edit_test" );
		holder.NetworkMode = NetworkMode.Never;
		holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked;
		policy = CircuitChipPolicy.Current();
		compiles = policy.CompilesPerSecond;
		chunks = policy.ChunksPerSecond;
		policy.CompilesPerSecond = 0;
		policy.ChunksPerSecond = 0;

		check.Equal( "", CircuitChipTestRig.Errors( "@inputs A, B:vector, [X, Y]:bool\n@outputs Out" ), "commas separate names" );
		check.True( CircuitChipTestRig.Errors( "@inputs Ab AB" ).Contains( "twice" ), "names differing in case are refused" );
		check.True( CircuitChipTestRig.Errors( "@outputs Ab\n@outputs AB:string" ).Contains( "twice" ), "also across lines" );

		check.Equal( "@inputs A\nX = 1", CircuitChipPortScan.Add( "X = 1", true, "A", "number" ), "adds a missing line" );
		check.Equal( "@name N\n@outputs O:vector\n", CircuitChipPortScan.Add( "@name N\n", false, "O", "vector" ), "after the directives" );
		check.Equal( "@inputs A B:bool # why\n", CircuitChipPortScan.Add( "@inputs A # why\n", true, "B", "bool" ), "before a comment" );
		check.Equal( null, CircuitChipPortScan.Add( "@inputs A\n", false, "a", "number" ), "a lower case name is refused" );
		check.Equal( null, CircuitChipPortScan.Add( "@inputs A\n", false, "A", "number" ), "a taken name is refused" );

		var screen = holder.AddComponent<ScreenPanel>();
		tool = holder.AddComponent<CircuitChipTool>( false );
		check.True( ToolsTab.HasSettings( tool ), "the Tools tab builds the chip editor" );
		tool.Source = "@name P\n@inputs\n@outputs\n";
		panel = new CircuitChipEditor( tool );
		screen.GetPanel().AddChild( panel );
		panel.Tick();
		check.Equal( 0, Rows().Count, "an empty program lists no ports" );
		return "WAIT";
	}

	string Verify( Player player )
	{
		check.Equal( "@name P\n@inputs Speed Target:vector\n@outputs On:bool\n", tool.Source, "the buttons write the directives" );
		check.Equal( "Speed : number  (In1)|Target : vector|On : bool  (Out1)", string.Join( "|", Rows() ), "and the list shows them" );
		check.True( tool.Status.ToString().Length > 0, "the tool has a status" );

		// A real upload through the tool's RPCs gives the chip those ports.
		var chip = rig.Chip( "@outputs Old\nOld = 1", player.EyeTransform.Position + Vector3.Up * 240 );
		var point = new ToolMode.SelectionPoint { GameObject = chip.GameObject, LocalTransform = new Transform() };
		tool.Part( 0, 1, tool.PackedBundle() );
		tool.Upload( point, tool.BeginProgramRequest() );
		if ( tool.Refusal == "circuit.refuse.chip_layout" )
		{
			var review = tool.BeginProgramRequest();
			var first = review - 1;
			tool.Part( 0, 1, tool.PackedBundle() );
			tool.Upload( point, review, first );
		}

		check.Equal( "Speed:Number Target:Vector", string.Join( " ", chip.Ports.Inputs.Select( x => x.Id + ":" + x.Type ) ), "chip inputs" );
		check.Equal( "On:Bool", string.Join( " ", chip.Ports.Outputs.Select( x => x.Id + ":" + x.Type ) ), "chip outputs" );

		tool.Source = "@inputs Other\n";
		tool.Aim( point );
		var aimed = CircuitChipPortSpec.Parse( chip.PortSpec );
		check.Equal( "Speed, Target:vector", CircuitChipPortScan.Summary( aimed, true ), "the aimed chip's inputs" );
		return check.Result();
	}

	List<string> Rows() => panel.Descendants.OfType<Label>()
		.Where( x => x.HasClass( "port-row" ) && !x.IsDeleting ).Select( x => x.Text ).ToList();

	Panel Type( string type ) => panel.Descendants.Single( x => x.HasClass( "port-type" ) && x.UserData as string == type );

	string Name( string name, string action )
	{
		panel.Descendants.OfType<TextEntry>().Single( x => x.HasClass( "port-name" ) ).Text = name;
		return Click( panel.Descendants.Single( x => x.HasClass( action ) ) );
	}

	static string Click( Panel panel )
	{
		panel.CreateEvent( new MousePanelEvent( "onclick", panel, "mouseleft" ) );
		return "WAIT";
	}
}
