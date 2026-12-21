/// <summary>Ordered typed ports, saved code and both wire directions through a chunked upload.</summary>
public static class ModernChipPasteTests
{
	const string ProgramText = "@name ModernPorts\n@inputs A Title:string On:bool\n@outputs Out Name:string Flag:bool\n#include \"lib/math\"\nOut = twice(A)\nName = Title\nFlag = On";
	const string Library = "function number twice(X) { return X * 2 }";

	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -4 );
		var policy = BlueprintPolicy.Current();
		var oldChunk = policy.ChunkChars;
		try
		{
			var bundle = new CircuitChipBundle { Source = ProgramText };
			bundle.Includes["lib/math"] = Library;
			var chip = rig.Chip( bundle, Vector3.Zero, "modern_ports" );
			var source = (CircuitConstant)rig.Circuit( "input.constant", Vector3.Left * 96f, "modern_input" );
			var sink = rig.Circuit( "gate.negate", Vector3.Right * 96f, "modern_output" );
			check.True( chip.Running, "original compiles " + chip.Error );
			if ( !chip.Running ) return check.Result();
			check.Equal( null, rig.Wire( source, "Out", chip, "A" ), "numeric input" );
			check.Equal( null, rig.Wire( source, "Text", chip, "Title" ), "string input" );
			check.Equal( null, rig.Wire( chip, "Out", sink, "A" ), "numeric output" );
			source.Value = 3;
			source.Message = "first";
			Step();
			check.True( BuildkitRig.Number( sink ) == -6 && chip.Output( "Name" ).Text == "first", "original execution" );
			var text = rig.Copy( chip.GameObject );
			check.True( text is not null && rig.LastCount == 3, "copy connected chip " + rig.LastReason );
			if ( text is null || rig.LastCount != 3 ) return check.Result();
			policy.ChunkChars = 512;
			var upload = rig.Upload( text, policy.ChunkChars );
			check.True( text.Length > policy.ChunkChars && upload is null, "reload with multiple chunks " + upload );
			if ( upload is not null ) return check.Result();
			var roots = rig.Paste( Vector3.Up * 500f );
			rig.Track( roots );
			Step();
			var copy = BuildkitRig.CircuitOn( roots, "modern_ports" ) as CircuitChipComponent;
			var sender = BuildkitRig.CircuitOn( roots, "modern_input" ) as CircuitConstant;
			var reader = BuildkitRig.CircuitOn( roots, "modern_output" );
			var valid = roots.Count == 3 && copy.IsValid() && sender.IsValid() && reader.IsValid() &&
				copy != chip && sender != source && reader != sink;
			check.True( valid, "independent pasted assembly " + rig.LastReason );
			if ( !valid ) return check.Result();
			check.True( copy.CircuitFormat == 2 && copy.Running && copy.Source == ProgramText &&
				copy.Includes.Count == 1 && copy.Includes[0].Path == "lib/math" &&
				copy.Includes[0].Source == Library, "restored program and included file " + copy.Error );
			check.Equal( chip.PortSpec, copy.PortSpec, "serialized declarations" );
			check.Equal( "A:Number Title:String On:Bool", string.Join( " ", copy.Ports.Inputs.Select( x => x.Id + ":" + x.Type ) ),
				"ordered inputs" );
			check.Equal( "Out:Number Name:String Flag:Bool", string.Join( " ", copy.Ports.Outputs.Select( x => x.Id + ":" + x.Type ) ),
				"ordered outputs" );
			check.True( copy.WireInto( "A" )?.Source == sender && copy.WireInto( "Title" )?.Source == sender &&
				copy.WireInto( "Title" )?.Output == "Text" && reader.WireInto( "A" )?.Source == copy,
				"both directions remapped" );

			// The intervening string ports must not consume native number/boolean slots.
			var probe = rig.Circuit( "gate.negate", Vector3.Up * 800f, "modern_native_probe" );
			copy.Out2.Connections.Add( new SignalConnection { Target = probe, Input = "A" } );
			sender.Value = 9;
			sender.Message = "second";
			copy.In2 = 1;
			Step();
			check.True( copy.Output( "Flag" ).IsOn && probe.Input( "A" ).Number == 1, "native slot two drives Flag" );
			check.True( BuildkitRig.Number( reader ) == -18 && copy.Output( "Name" ).Text == "second",
				"pasted program runs the included function and string path" );
			copy.In2 = 0;
			Step();
			check.True( !copy.Output( "Flag" ).IsOn && probe.Input( "A" ).Number == 0, "native slot releases" );
			check.True( BuildkitRig.Number( sink ) == -6 && chip.Output( "Name" ).Text == "first" &&
				chip.WireInto( "A" )?.Source == source && sink.WireInto( "A" )?.Source == chip, "source unaffected" );
		}
		finally
		{
			policy.ChunkChars = oldChunk;
			rig.Clean();
		}
		return check.Result();
	}

	static void Step()
	{
		CircuitSystem.Step( 0.02f );
		CircuitSystem.Step( 0.02f );
	}
}
