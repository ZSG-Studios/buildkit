/// <summary>
/// A wired Circuit contraption (a constant feeding a NOT gate feeding a lamp, the NOT gate also driving
/// a stock point light) goes the long way through Blueprint: copied, saved to the file library,
/// forgotten on the host, loaded from the file, uploaded and pasted. The pasted wires point at the
/// pasted objects and the copy lights up on its own.
/// </summary>
public static class BuildkitBlueprintLibraryTests
{
	const string Root = "blueprint/__buildkit_integration__";

	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -6 );
		Clear();
		try
		{
			var constant = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Zero, "bk_lib_const" );
			constant.Value = 0;
			var not = (CircuitNotGate)rig.Circuit( "gate.not", new Vector3( 60f, 0f, 0f ), "bk_lib_not" );
			var lamp = (CircuitLamp)rig.Circuit( "display.lamp", new Vector3( 120f, 0f, 0f ), "bk_lib_lamp" );
			var light = rig.Prop( new Vector3( 120f, 60f, 0f ), "bk_lib_light" ).AddComponent<PointLightEntity>();
			light.On = false;
			check.Equal( null, rig.Wire( constant, "Out", not, "A" ), "the constant wires into NOT" );
			check.Equal( null, rig.Wire( not, "Out", lamp, "On" ), "NOT wires into the lamp" );
			BuildkitRig.StockWire( not, not.Out, "Out", light, "On" );
			CircuitSystem.Step( 0 );
			check.True( lamp.ShowingLit && light.On, "the original lights while the constant is 0" );

			var text = rig.Copy( constant.GameObject );
			check.True( text is not null, "the contraption copies: " + rig.LastReason );
			check.Equal( 4, rig.LastCount, "with all four props" );
			if ( text is null ) return check.Result();

			var library = new BlueprintLibrary( Root );
			check.Equal( null, library.Save( "circuits", "lamp", text ), "the blueprint saves to the library" );
			var loaded = library.Load( "circuits", "lamp" );
			check.Equal( text, loaded, "it loads back unchanged" );
			check.True( BlueprintData.Read( loaded ) is not null, "the file is a blueprint" );

			// The host forgets the copy, so the paste can only come from the file.
			check.True( !BlueprintHost.Hooks().Clear( rig.Caller ).Refused, "the held copy is dropped" );
			check.Equal( 0, rig.Paste( Vector3.Zero ).Count, "nothing pastes without a blueprint" );
			check.Equal( "blueprint.refuse.no_copy", rig.LastReason, "the paste is refused as nothing held" );
			check.Equal( null, rig.Upload( loaded, BlueprintPolicy.Current().ChunkChars ), "the loaded file uploads" );
			check.Equal( 4, rig.LastCount, "with all four props" );

			var roots = rig.Paste( new Vector3( 0f, 0f, 400f ) );
			check.Equal( 4, roots.Count, "the paste brings all four props: " + rig.LastReason );
			var copyConstant = BuildkitRig.CircuitOn( roots, "bk_lib_const" ) as CircuitConstant;
			var copyNot = BuildkitRig.CircuitOn( roots, "bk_lib_not" ) as CircuitNotGate;
			var copyLamp = BuildkitRig.CircuitOn( roots, "bk_lib_lamp" ) as CircuitLamp;
			var copyLight = BuildkitRig.Named( roots, "bk_lib_light" )?.Components.Get<PointLightEntity>( FindMode.EverythingInSelf );
			check.True( copyConstant is not null && copyNot is not null && copyLamp is not null && copyLight is not null, "every part is pasted" );
			if ( copyConstant is null || copyNot is null || copyLamp is null || copyLight is null ) return check.Result();

			check.True( copyNot.WireInto( "A" )?.Source == copyConstant, "NOT reads the pasted constant" );
			check.True( copyLamp.WireInto( "On" )?.Source == copyNot, "the lamp reads the pasted NOT" );
			check.True( copyNot.Out.Connections.Count == 1 && copyNot.Out.Connections[0].Target == copyLight, "the stock wire drives the pasted light" );
			check.True( copyLamp.ShowingLit, "the pasted lamp lights from its own wires" );
			check.True( copyLight.On, "the pasted stock light is on" );

			// Change the pasted constant: only the copy goes dark.
			copyConstant.Value = 1;
			CircuitSystem.Step( 0 );
			check.True( !copyLamp.ShowingLit && !copyLight.On, "the copy follows its own constant" );
			check.True( lamp.ShowingLit && light.On, "the original stays lit" );
		}
		finally
		{
			Clear();
			rig.Clean();
		}

		return check.Result();
	}

	static void Clear()
	{
		if ( FileSystem.Data.DirectoryExists( Root ) ) FileSystem.Data.DeleteDirectory( Root, true );
	}
}
