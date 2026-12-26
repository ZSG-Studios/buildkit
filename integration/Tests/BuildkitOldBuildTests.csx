using System.Text.Json.Nodes;

/// <summary>
/// Builds made with the version on Steam (commit 6160ac8) still work. For each kind of part and gate a
/// blueprint in that version's saved form is pasted, and the same saved object is loaded as a scene save
/// does: the part has at least that version's ports, in their order, and gates give the results that
/// version's code gave. Saved wires carry their value, and a paste replays no edge a part already saw.
/// The port lists and results below were read from that commit: change them only if that release changes.
/// The parts added since paste, keep their kind through a second copy, and a Secret constant's value is
/// never in the text.
/// </summary>
public static class BuildkitOldBuildTests
{
	// id, class, then the ports of the release: <Input:Type and >Output:Type.
	static readonly string[] parts =
	{
		"gate.add CircuitAddGate <A:Number <B:Number >Out:Number",
		"gate.subtract CircuitSubtractGate <A:Number <B:Number >Out:Number",
		"gate.multiply CircuitMultiplyGate <A:Number <B:Number >Out:Number",
		"gate.divide CircuitDivideGate <A:Number <B:Number >Out:Number",
		"gate.modulo CircuitModuloGate <A:Number <B:Number >Out:Number",
		"gate.power CircuitPowerGate <A:Number <B:Number >Out:Number",
		"gate.min CircuitMinGate <A:Number <B:Number >Out:Number",
		"gate.max CircuitMaxGate <A:Number <B:Number >Out:Number",
		"gate.negate CircuitNegateGate <A:Number >Out:Number",
		"gate.abs CircuitAbsGate <A:Number >Out:Number",
		"gate.floor CircuitFloorGate <A:Number >Out:Number",
		"gate.ceil CircuitCeilGate <A:Number >Out:Number",
		"gate.round CircuitRoundGate <A:Number >Out:Number",
		"gate.sqrt CircuitSqrtGate <A:Number >Out:Number",
		"gate.clamp CircuitClampGate <Value:Number <Min:Number <Max:Number >Out:Number",
		"gate.equal CircuitEqualGate <A:Number <B:Number >Out:Bool",
		"gate.not_equal CircuitNotEqualGate <A:Number <B:Number >Out:Bool",
		"gate.less CircuitLessGate <A:Number <B:Number >Out:Bool",
		"gate.less_equal CircuitLessEqualGate <A:Number <B:Number >Out:Bool",
		"gate.greater CircuitGreaterGate <A:Number <B:Number >Out:Bool",
		"gate.greater_equal CircuitGreaterEqualGate <A:Number <B:Number >Out:Bool",
		"gate.and CircuitAndGate <A:Bool <B:Bool >Out:Bool",
		"gate.or CircuitOrGate <A:Bool <B:Bool >Out:Bool",
		"gate.xor CircuitXorGate <A:Bool <B:Bool >Out:Bool",
		"gate.not CircuitNotGate <A:Bool >Out:Bool",
		"gate.nand CircuitNandGate <A:Bool <B:Bool >Out:Bool",
		"gate.nor CircuitNorGate <A:Bool <B:Bool >Out:Bool",
		"gate.xnor CircuitXnorGate <A:Bool <B:Bool >Out:Bool",
		"gate.latch CircuitLatchGate <Data:Number <Store:Bool <Reset:Bool >Out:Number",
		"gate.toggle CircuitToggleGate <In:Bool <Reset:Bool >Out:Bool",
		"gate.counter CircuitCounterGate <Increment:Bool <Decrement:Bool <Reset:Bool >Count:Number",
		"gate.timer CircuitTimerGate <Run:Bool <Reset:Bool >Elapsed:Number",
		"gate.pulse CircuitPulseGate <Run:Bool >Out:Bool",
		"gate.delay CircuitDelayGate <In:Number >Out:Number",
		"gate.if CircuitIfGate <Condition:Bool <Then:Number <Else:Number >Out:Number",
		"gate.select CircuitSelectGate <Index:Number <A:Number <B:Number <C:Number <D:Number >Out:Number",
		"gate.sin CircuitSinGate <A:Number >Out:Number",
		"gate.cos CircuitCosGate <A:Number >Out:Number",
		"gate.tan CircuitTanGate <A:Number >Out:Number",
		"gate.asin CircuitAsinGate <A:Number >Out:Number",
		"gate.acos CircuitAcosGate <A:Number >Out:Number",
		"gate.atan CircuitAtanGate <A:Number >Out:Number",
		"gate.atan2 CircuitAtan2Gate <A:Number <B:Number >Out:Number",
		"gate.vector_compose CircuitVectorComposeGate <X:Number <Y:Number <Z:Number >Out:Vector",
		"gate.vector_split CircuitVectorSplitGate <In:Vector >X:Number >Y:Number >Z:Number",
		"gate.vector_add CircuitVectorAddGate <A:Vector <B:Vector >Out:Vector",
		"gate.vector_subtract CircuitVectorSubtractGate <A:Vector <B:Vector >Out:Vector",
		"gate.vector_scale CircuitVectorScaleGate <Vector:Vector <Scale:Number >Out:Vector",
		"gate.vector_length CircuitVectorLengthGate <A:Vector >Out:Number",
		"gate.vector_normalize CircuitVectorNormalizeGate <A:Vector >Out:Vector",
		"gate.vector_dot CircuitVectorDotGate <A:Vector <B:Vector >Out:Number",
		"gate.vector_cross CircuitVectorCrossGate <A:Vector <B:Vector >Out:Vector",
		"gate.vector_distance CircuitVectorDistanceGate <A:Vector <B:Vector >Out:Number",
		"gate.angle_compose CircuitAngleComposeGate <Pitch:Number <Yaw:Number <Roll:Number >Out:Angle",
		"gate.angle_split CircuitAngleSplitGate <In:Angle >Pitch:Number >Yaw:Number >Roll:Number",
		"gate.string_concat CircuitStringConcatGate <A:String <B:String >Out:String",
		"gate.string_length CircuitStringLengthGate <A:String >Out:Number",
		"gate.string_upper CircuitStringUpperGate <A:String >Out:String",
		"gate.string_lower CircuitStringLowerGate <A:String >Out:String",
		"gate.string_substring CircuitStringSubstringGate <Text:String <Start:Number <Length:Number >Out:String",
		"gate.string_find CircuitStringFindGate <Text:String <Search:String >Out:Number",
		"gate.string_replace CircuitStringReplaceGate <Text:String <Find:String <With:String >Out:String",
		"gate.string_equal CircuitStringEqualGate <A:String <B:String >Out:Bool",
		"gate.number_to_string CircuitNumberToStringGate <A:Number >Out:String",
		"gate.string_to_number CircuitStringToNumberGate <A:String >Out:Number >Valid:Bool",
		"gate.player_filter CircuitPlayerFilterGate <Player:Entity <AllowList:String <BlockList:String >Allowed:Bool >Blocked:Bool",
		"gate.voice_command CircuitVoiceCommandGate <Enable:Bool <Phrase:String <Mic:Entity >Matched:Bool",
		"input.button CircuitButton >Out:Number",
		"input.constant CircuitConstant >Out:Number >Text:String",
		"input.numpad CircuitNumpadInput >Out:Number",
		"input.numpad_output CircuitNumpadOutput <On:Bool",
		"input.pod CircuitPodController >Driving:Bool >Forward:Bool >Backward:Bool >Left:Bool >Right:Bool >Jump:Bool >Duck:Bool >Run:Bool >Walk:Bool >Attack1:Bool >Attack2:Bool >Reload:Bool >Use:Bool >Aim:Angle >Driver:Entity",
		"control.fading_door CircuitFadingDoor <Open:Bool <Close:Bool >IsOpen:Bool",
		"input.keypad CircuitKeypad >Grant:Bool >Deny:Bool",
		"input.microphone CircuitMicrophone <Record:Bool <Listen:Bool <Stop:Bool <Clear:Bool >Source:Entity >Recording:Bool >Listening:Bool >Ready:Bool >Command:Number >Matched:Bool",
		"display.camera CircuitFeedCamera <Position:Vector <Angle:Angle <Off:Bool >Camera:Entity",
		"display.monitor CircuitMonitor <Camera:Entity <Off:Bool",
		"display.lamp CircuitLamp <On:Bool <Level:Number <Color:Vector",
		"display.indicator CircuitIndicator <A:Number",
		"display.text_screen CircuitTextScreen <Text:String <Value:Number",
		"display.gauge CircuitMeterScreen <Value:Number",
		"display.progress CircuitMeterScreen <Value:Number",
		"display.graph CircuitMeterScreen <Value:Number",
		"display.digital_screen CircuitDigitalScreen <X:Number <Y:Number <Color:Vector <Draw:Bool <Clear:Bool",
		"display.console_screen CircuitConsoleScreen <Text:String <Write:Bool <Clear:Bool",
		"display.sound_emitter CircuitSoundEmitter <Play:Bool <Volume:Number <Pitch:Number",
		"output.voice_speaker CircuitVoiceSpeaker <Source:Entity <Play:Bool <Stop:Bool <Clear:Bool >Playing:Bool >Ready:Bool",
		"sensor.gps CircuitGps >Angle:Angle >Pitch:Number >Yaw:Number >Roll:Number >Speed:Number >Velocity:Vector >Position:Vector >X:Number >Y:Number >Z:Number",
		"sensor.gyroscope CircuitGyroscope >Angle:Angle >Pitch:Number >Yaw:Number >Roll:Number",
		"sensor.speedometer CircuitSpeedometer >Speed:Number >Velocity:Vector",
		"sensor.ranger CircuitRanger <Range:Number >Hit:Bool >Distance:Number >Position:Vector >Normal:Vector >Entity:Entity",
		"sensor.target_finder CircuitTargetFinder >Found:Bool >Target:Entity >Position:Vector >Distance:Number >Count:Number",
		"physics.forcer CircuitForcer <Force:Number <Length:Number >Hit:Bool",
		"physics.vector_thruster CircuitVectorThruster <Force:Vector <Multiplier:Number",
		"physics.hoverball CircuitHoverball <On:Bool <ZVelocity:Number >TargetZ:Number >Z:Number",
		"physics.hydraulic CircuitHydraulicController <Length:Number >Count:Number",
		"physics.servo CircuitServo <Angle:Number >AngleNow:Number >Reached:Bool >Count:Number",
		"physics.magnet CircuitMagnet <On:Bool <Strength:Number <Range:Number >Holding:Bool >Count:Number",
		"physics.weight CircuitWeight <Mass:Number >Mass:Number",
		"physics.latch CircuitWeldLatch <Weld:Bool <NoCollide:Bool >Welded:Bool >NoCollided:Bool >Target:Entity",
		"physics.wheel CircuitWheel <Throttle:Number <Brake:Number <Steer:Number >Speed:Number >Rpm:Number >Grounded:Bool",
		"comms.radio CircuitWirelessRadio <A:Number <B:Number <C:Number <D:Number >OutA:Number >OutB:Number >OutC:Number >OutD:Number",
		"comms.plug CircuitDataPlug <A:Number <B:Number <C:Number <D:Number >OutA:Number >OutB:Number >OutC:Number >OutD:Number >Connected:Bool",
		"comms.socket CircuitDataSocket <A:Number <B:Number <C:Number <D:Number <Eject:Bool >OutA:Number >OutB:Number >OutC:Number >OutD:Number >Connected:Bool",
		"comms.notifier CircuitNotifier <Send:Bool <Message:String",
		"chip CircuitChipComponent"
	};

	// id: steps separated by ';', each "inputs ? outputs"; "+seconds" runs that long first. Vectors and
	// angles are x,y,z; "me" is the local player, "myid" their SteamID64.
	static readonly string[] results =
	{
		"gate.add: A=2 B=3 ? Out=5; A=-1.5 B=0.25 ? Out=-1.25",
		"gate.subtract: A=2 B=3 ? Out=-1",
		"gate.multiply: A=-4 B=2.5 ? Out=-10",
		"gate.divide: A=7 B=2 ? Out=3.5; A=7 B=0 ? Out=0",
		"gate.modulo: A=7 B=3 ? Out=1; A=-1 B=3 ? Out=2; A=5 B=0 ? Out=0",
		"gate.power: A=2 B=10 ? Out=1024",
		"gate.min: A=4 B=-2 ? Out=-2",
		"gate.max: A=4 B=-2 ? Out=4",
		"gate.negate: A=3 ? Out=-3",
		"gate.abs: A=-3.5 ? Out=3.5",
		"gate.floor: A=-1.5 ? Out=-2",
		"gate.ceil: A=1.2 ? Out=2",
		"gate.round: A=2.5 ? Out=3; A=-2.5 ? Out=-3",
		"gate.sqrt: A=16 ? Out=4; A=-4 ? Out=0",
		"gate.clamp: Min=0 Max=10 Value=15 ? Out=10; Value=-5 ? Out=0; Min=20 ? Out=20",
		"gate.equal: A=1 B=1 ? Out=1; B=2 ? Out=0",
		"gate.not_equal: A=1 B=2 ? Out=1",
		"gate.less: A=1 B=2 ? Out=1; A=2 ? Out=0",
		"gate.less_equal: A=2 B=2 ? Out=1",
		"gate.greater: A=3 B=2 ? Out=1; A=2 ? Out=0",
		"gate.greater_equal: A=2 B=2 ? Out=1",
		"gate.and: A=1 B=1 ? Out=1; B=0 ? Out=0",
		"gate.or: A=0 B=1 ? Out=1; B=0 ? Out=0",
		"gate.xor: A=1 B=0 ? Out=1; B=1 ? Out=0",
		"gate.not: A=0 ? Out=1; A=1 ? Out=0",
		"gate.nand: A=1 B=1 ? Out=0; B=0 ? Out=1",
		"gate.nor: A=0 B=0 ? Out=1; A=1 ? Out=0",
		"gate.xnor: A=1 B=1 ? Out=1; B=0 ? Out=0",
		"gate.latch: Data=4 Store=1 ? Out=4; Store=0 Data=9 ? Out=4; Reset=1 ? Out=0",
		"gate.toggle: In=1 ? Out=1; In=0 ? Out=1; In=1 ? Out=0",
		"gate.counter: Increment=1 ? Count=1; Increment=0 ? Count=1; Increment=1 ? Count=2; Decrement=1 ? Count=1; Reset=1 ? Count=0",
		"gate.timer: Run=1 +0.5 ? Elapsed=0.5; Run=0 +0.5 ? Elapsed=0.5; Reset=1 ? Elapsed=0",
		// The shortest pulse period is two steps, so the first one a second on comes with the second step.
		"gate.pulse: Run=1 +1 ? Out=0; +1 ? Out=1",
		"gate.delay: In=5 +0.5 ? Out=0; +0.6 ? Out=5",
		"gate.if: Then=5 Else=7 Condition=1 ? Out=5; Condition=0 ? Out=7",
		"gate.select: A=10 B=20 C=30 D=40 Index=2 ? Out=20; Index=4 ? Out=40; Index=0 ? Out=0",
		"gate.sin: A=30 ? Out=0.5",
		"gate.cos: A=60 ? Out=0.5",
		"gate.tan: A=45 ? Out=1",
		"gate.asin: A=0.5 ? Out=30; A=2 ? Out=90",
		"gate.acos: A=0.5 ? Out=60",
		"gate.atan: A=1 ? Out=45",
		"gate.atan2: A=1 B=1 ? Out=45",
		"gate.vector_compose: X=1 Y=2 Z=3 ? Out=1,2,3",
		"gate.vector_split: In=1,2,3 ? X=1 Y=2 Z=3",
		"gate.vector_add: A=1,2,3 B=4,5,6 ? Out=5,7,9",
		"gate.vector_subtract: A=4,5,6 B=1,2,3 ? Out=3,3,3",
		"gate.vector_scale: Vector=1,2,3 Scale=2 ? Out=2,4,6",
		"gate.vector_length: A=3,4,0 ? Out=5",
		"gate.vector_normalize: A=0,5,0 ? Out=0,1,0",
		"gate.vector_dot: A=1,2,3 B=4,5,6 ? Out=32",
		"gate.vector_cross: A=1,0,0 B=0,1,0 ? Out=0,0,1",
		"gate.vector_distance: A=0,0,0 B=3,4,0 ? Out=5",
		"gate.angle_compose: Pitch=10 Yaw=20 Roll=30 ? Out=10,20,30",
		"gate.angle_split: In=10,20,30 ? Pitch=10 Yaw=20 Roll=30",
		"gate.string_concat: A=ab B=cd ? Out=abcd",
		"gate.string_length: A=hello ? Out=5",
		"gate.string_upper: A=aBc ? Out=ABC",
		"gate.string_lower: A=aBc ? Out=abc",
		"gate.string_substring: Text=abcdef Start=2 Length=3 ? Out=bcd; Length=0 ? Out=bcdef",
		"gate.string_find: Text=abcabc Search=c ? Out=3; Search=z ? Out=0",
		"gate.string_replace: Text=aXaX Find=X With=b ? Out=abab",
		"gate.string_equal: A=a B=a ? Out=1; B=A ? Out=0",
		"gate.number_to_string: A=2.5 ? Out=2.5",
		"gate.string_to_number: A=12.5 ? Out=12.5 Valid=1; A=x ? Out=0 Valid=0",
		"gate.player_filter: Player=me ? Allowed=0; AllowList=myid ? Allowed=1 Blocked=0; BlockList=myid ? Allowed=0 Blocked=1"
	};

	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 5 );
		try
		{
			var policy = BlueprintPolicy.Current();
			policy.UploadCooldown = 0f;
			// Every part is copied again within one frame.
			policy.CopiesPerSecondTotal = 0;
			policy.CopyObjectsPerSecondTotal = 0;
			policy.TransferCharsPerSecond = 0;

			// The shell of a saved blueprint: a plain prop as Blueprint writes it, without parts.
			var shell = rig.Copy( rig.Prop( Vector3.Zero, "bk_old_shell" ) );
			check.True( shell is not null, "a prop copies: " + rig.LastReason );
			if ( shell is null ) return check.Result();

			foreach ( var row in parts )
			{
				var words = row.Split( ' ' );
				var id = words[0];
				var type = words[1];
				var cases = results.FirstOrDefault( x => x.StartsWith( id + ":" ) );

				var blueprint = Blueprint( shell, out var saved, new[] { Part( type, id ) } );
				var pasted = Paste( rig, blueprint );
				Verify( check, rig, id + " (blueprint)", type, words, cases, pasted );
				foreach ( var root in pasted ) root.DestroyImmediate();

				var loaded = new GameObject( false, "bk_old_save" );
				rig.Track( new[] { loaded } );
				// A save is read back from text: the engine takes no id made as a string in memory.
				loaded.Deserialize( JsonNode.Parse( saved[0].ToJsonString() ).AsObject() );
				loaded.WorldPosition = rig.Base + Vector3.Up * 200f;
				loaded.Enabled = true;
				CircuitSystem.Step( 0 );
				Verify( check, rig, id + " (save)", type, words, cases, new List<GameObject> { loaded } );
				loaded.DestroyImmediate();
			}

			SavedWires( check, rig, shell );
			NewParts( check, rig, shell );
			SecretStaysHome( check, rig, shell );
		}
		finally { rig.Clean(); }

		return check.Result();
	}

	// id and class of each part the release did not have.
	static readonly string[] added =
	{
		"gate.remap CircuitRemapGate", "gate.random CircuitRandomGate", "gate.on_change CircuitOnChangeGate",
		"gate.smooth CircuitSmoothGate", "gate.sequencer CircuitSequencerGate", "gate.list CircuitListGate",
		"gate.look_at CircuitLookAtGate", "sensor.zone CircuitZone", "sensor.player_info CircuitPlayerInfo",
		"sensor.object_info CircuitObjectInfo", "physics.prop_control CircuitPropControl"
	};

	static void NewParts( BuildkitCheck check, BuildkitRig rig, string shell )
	{
		foreach ( var row in added )
		{
			var words = row.Split( ' ' );
			var pasted = Paste( rig, Blueprint( shell, out _, new[] { Part( words[1], words[0] ) } ) );
			var part = pasted.SelectMany( x => x.GetComponents<CircuitComponent>( true ) ).FirstOrDefault();
			check.True( part.IsValid() && part.Serialize()?["__type"]?.ToString() == words[1], words[0] + " pastes: " + rig.LastReason );
			if ( part.IsValid() )
			{
				CircuitSystem.Step( 0.1f );
				var again = rig.Copy( pasted[0] );
				check.True( again is not null && again.Contains( words[1] ) && again.Contains( words[0] ), words[0] + " copies again: " + rig.LastReason );
			}

			foreach ( var root in pasted ) root.DestroyImmediate();
		}
	}

	static void SecretStaysHome( BuildkitCheck check, BuildkitRig rig, string shell )
	{
		var pasted = Paste( rig, Blueprint( shell, out _, new[] { Part( "CircuitConstant", "input.constant" ) } ) );
		var part = pasted.SelectMany( x => x.GetComponents<CircuitConstant>( true ) ).FirstOrDefault();
		check.True( part.IsValid(), "a constant pastes: " + rig.LastReason );
		if ( !part.IsValid() ) return;

		part.Message = "bk_secret_phrase";
		part.Secret = true;
		CircuitSystem.Step( 0.1f );
		var text = rig.Copy( pasted[0] );
		check.True( text is not null && !text.Contains( "bk_secret_phrase" ), "a Secret text is not in the blueprint: " + rig.LastReason );
		foreach ( var root in pasted ) root.DestroyImmediate();
	}

	// A constant drives an adder, two wires are combined by sum into one input, and a counter's input that
	// is on when it arrives counts once, as in the release: CircuitSystem.BeginSample holds a press back only
	// for two held directions or a Reset still on its way, and this counter has neither.
	static void SavedWires( BuildkitCheck check, BuildkitRig rig, string shell )
	{
		var one = Part( "CircuitConstant", "input.constant" );
		one["Value"] = 2;
		var two = Part( "CircuitConstant", "input.constant" );
		two["Value"] = 3;
		var add = Part( "CircuitAddGate", "gate.add" );
		var counter = Part( "CircuitCounterGate", "gate.counter" );
		counter["ActiveInputs"] = 1;
		var emitter = Part( "CircuitSoundEmitter", "display.sound_emitter" );
		var blueprint = Blueprint( shell, out var saved, new[] { one, two, add, counter, emitter } );

		var root = JsonNode.Parse( blueprint ).AsObject();
		var objects = root["Objects"].AsArray();
		var first = Component( objects[0], "CircuitConstant" );
		var second = Component( objects[1], "CircuitConstant" );
		Component( objects[2], "CircuitAddGate" )["Wires"] = new JsonArray(
			Wire( "A", "Out", objects[0], first, 3 ), Wire( "A", "Out", objects[1], second, 3 ) );
		Component( objects[3], "CircuitCounterGate" )["Wires"] = new JsonArray( Wire( "Increment", "Out", objects[0], first, 0 ) );

		// Say was removed: an old wire into it must not stop the paste.
		Component( objects[4], "CircuitSoundEmitter" )["Wires"] = new JsonArray( Wire( "Say", "Out", objects[0], first, 0 ) );

		var pasted = Paste( rig, root.ToJsonString() );
		check.Equal( 5, pasted.Count, "the wired blueprint pastes: " + rig.LastReason );
		if ( pasted.Count != 5 ) return;

		CircuitSystem.Step( 0.1f );
		CircuitSystem.Step( 0.1f );
		var all = pasted.SelectMany( x => x.GetComponents<CircuitComponent>( true ) ).ToList();
		var sum = all.OfType<CircuitAddGate>().FirstOrDefault();
		var count = all.OfType<CircuitCounterGate>().FirstOrDefault();
		check.Equal( 5.0, BuildkitRig.Number( sum ), "two saved wires add up" );
		check.Equal( 2, sum?.Wires?.Count( x => x.IsLive ) ?? 0, "both saved wires hold" );
		check.Equal( 1.0, BuildkitRig.Number( count, "Count" ), "an input that is on when it arrives counts once, as in the release" );
		CircuitSystem.Step( 0.1f );
		CircuitSystem.Step( 0.1f );
		check.Equal( 1.0, BuildkitRig.Number( count, "Count" ), "and is not counted again" );
		check.True( all.All( x => x.Owner == rig.Caller ), "every pasted part is the paster's" );
		var sound = all.OfType<CircuitSoundEmitter>().FirstOrDefault();
		check.True( sound.IsValid() && !sound.Wires.Any( x => x.Input == "Say" && x.IsLive ), "the old Say wire is left behind" );
		foreach ( var go in pasted ) go.DestroyImmediate();
	}

	static void Verify( BuildkitCheck check, BuildkitRig rig, string what, string type, string[] words, string cases, List<GameObject> roots )
	{
		var part = roots.SelectMany( x => x.GetComponents<CircuitComponent>( true ) ).FirstOrDefault();
		check.True( part.IsValid() && part.Serialize()?["__type"]?.ToString() == type, what + ": the part comes in: " + rig.LastReason );
		if ( !part.IsValid() ) return;

		var inputs = new List<string>();
		var kinds = new Dictionary<string, string>();
		var outputs = new List<string>();
		for ( var i = 2; i < words.Length; i++ )
		{
			var split = words[i].Substring( 1 ).Split( ':' );
			var list = words[i][0] == '<' ? part.Ports.Inputs : part.Ports.Outputs;
			var port = list.FirstOrDefault( x => x.Id == split[0] );
			(words[i][0] == '<' ? inputs : outputs).Add( split[0] );
			if ( words[i][0] == '<' ) kinds[split[0]] = split[1];
			// An input may take any kind now, as long as an old wire of its kind carries the same value.
			check.True( port is not null && (port.Type.ToString() == split[1] || words[i][0] == '<' && port.Any), what + ": keeps " + words[i] );
		}
		// New ports only ever go after the old ones.
		check.True( part.Ports.Inputs.Select( x => x.Id ).Take( inputs.Count ).SequenceEqual( inputs ), what + ": old inputs first" );
		check.True( part.Ports.Outputs.Select( x => x.Id ).Take( outputs.Count ).SequenceEqual( outputs ), what + ": old outputs first" );

		if ( cases is not null ) Cases( check, what, part, kinds, cases );

		foreach ( var port in part.Ports.Inputs.Where( x => x.Any && kinds.ContainsKey( x.Id ) ).ToList() )
			Carries( check, rig, what, part, port.Id, kinds[port.Id] );
	}

	// A wire of the release's kind still connects and brings its value unchanged.
	static void Carries( BuildkitCheck check, BuildkitRig rig, string what, CircuitComponent part, string input, string kind )
	{
		var source = rig.Circuit( kind == "Bool" ? "gate.not" : "input.constant", new Vector3( 0f, 300f, 0f ), "bk_old_source" );
		if ( source is CircuitConstant constant )
		{
			constant.Value = 7;
			constant.Message = "bk_old_text";
		}
		CircuitSystem.Step( 0 );

		var output = kind == "String" ? "Text" : "Out";
		check.Equal( null, rig.Wire( source, output, part, input ), what + ": an old wire into " + input + " connects" );
		CircuitSystem.Step( 0 );
		CircuitSystem.Step( 0 );
		var value = part.Input( input );
		check.True( kind == "Bool" ? value.IsOn : kind == "String" ? value.Text == "bk_old_text" : value.Number == 7,
			what + ": " + input + " carries the wire's value" );
		source.GameObject.DestroyImmediate();
	}

	static void Cases( BuildkitCheck check, string what, CircuitComponent part, Dictionary<string, string> kinds, string cases )
	{
		foreach ( var step in cases.Substring( cases.IndexOf( ':' ) + 1 ).Split( ';' ) )
		{
			var sides = step.Split( '?' );
			var seconds = 0f;
			CircuitSystem.Step( 0 );
			foreach ( var pair in sides[0].Split( ' ', StringSplitOptions.RemoveEmptyEntries ) )
			{
				if ( pair[0] == '+' ) seconds = pair.Substring( 1 ).ToFloat();
				else Feed( part, kinds, pair.Substring( 0, pair.IndexOf( '=' ) ), pair.Substring( pair.IndexOf( '=' ) + 1 ) );
			}
			CircuitSystem.Step( 0 );
			if ( seconds > 0f ) CircuitSystem.Step( seconds );

			foreach ( var pair in sides[1].Split( ' ', StringSplitOptions.RemoveEmptyEntries ) )
			{
				var name = pair.Substring( 0, pair.IndexOf( '=' ) );
				check.True( Matches( part, name, pair.Substring( pair.IndexOf( '=' ) + 1 ) ), what + ": after " + step.Trim() + ", " + name );
			}
		}
	}

	static void Feed( CircuitComponent part, Dictionary<string, string> kinds, string name, string text )
	{
		// The selectors take their type from the first number they get, as their settings do.
		var number = text.ToFloat();
		if ( part is CircuitIfGate pick && name == "Then" ) { pick.Then = number; return; }
		if ( part is CircuitIfGate other && name == "Else" ) { other.Else = number; return; }
		if ( part is CircuitSelectGate select && name != "Index" )
		{
			if ( name == "A" ) select.A = number;
			else if ( name == "B" ) select.B = number;
			else if ( name == "C" ) select.C = number;
			else select.D = number;
			return;
		}

		var port = part.Ports.Inputs.FirstOrDefault( x => x.Id == name );
		if ( port is null ) return;

		if ( text == "myid" ) text = Connection.Local.SteamId.ToString();
		CircuitValue value;
		// The release's kind, not the port's: a port that takes any kind reads as Number while empty.
		var kind = kinds.TryGetValue( name, out var old ) ? old : port.Type.ToString();
		if ( kind == "Bool" ) value = CircuitValue.Of( text != "0" );
		else if ( kind == "Number" ) value = CircuitValue.Of( (double)number );
		else if ( kind == "Vector" ) value = CircuitValue.Of( Triple( text ) );
		else if ( kind == "Angle" )
		{
			var angle = Triple( text );
			value = CircuitValue.Of( new Angles( angle.x, angle.y, angle.z ) );
		}
		else if ( kind == "Entity" ) value = CircuitValue.Of( Player.FindLocalPlayer().GameObject );
		else value = CircuitValue.Of( text );

		if ( part.Accept( name, value ) ) CircuitSystem.InputChanged( part );
	}

	static bool Matches( CircuitComponent part, string name, string text )
	{
		var port = part.Ports.Outputs.FirstOrDefault( x => x.Id == name );
		if ( port is null ) return false;
		var value = port.Value;
		if ( port.Type == CircuitType.Bool ) return value.IsOn == (text != "0");
		if ( port.Type == CircuitType.Number ) return Math.Abs( value.Number - text.ToFloat() ) < 0.001;
		if ( port.Type == CircuitType.Vector ) return value.Vector.Distance( Triple( text ) ) < 0.001f;
		if ( port.Type == CircuitType.Angle )
		{
			var angle = value.Angle;
			return new Vector3( angle.pitch, angle.yaw, angle.roll ).Distance( Triple( text ) ) < 0.01f;
		}
		return value.Text == text;
	}

	static Vector3 Triple( string text )
	{
		var parts = text.Split( ',' );
		return new Vector3( parts[0].ToFloat(), parts[1].ToFloat(), parts[2].ToFloat() );
	}

	// A part as the release saved it: what it added to a prop.
	static JsonObject Part( string type, string id ) => new()
	{
		["__type"] = type, ["__guid"] = Guid.NewGuid().ToString(), ["CatalogId"] = id, ["CircuitFormat"] = 2
	};

	static JsonObject Component( JsonNode obj, string type ) =>
		obj["Components"].AsArray().Select( x => x.AsObject() ).First( x => x["__type"].ToString() == type );

	static JsonObject Wire( string input, string output, JsonNode source, JsonObject component, int combine )
	{
		var wire = new JsonObject
		{
			["Format"] = 1,
			["Input"] = input,
			["Output"] = output,
			["Source"] = new JsonObject
			{
				["_type"] = "component", ["component_id"] = component["__guid"].ToString(),
				["go"] = source["__guid"].ToString(), ["component_type"] = component["__type"].ToString()
			}
		};
		if ( combine != 0 ) wire["Combine"] = combine;
		return wire;
	}

	// The shell blueprint with one object per part, each with fresh ids. The saved objects come back too.
	static string Blueprint( string shell, out List<JsonObject> saved, JsonObject[] components )
	{
		var root = JsonNode.Parse( shell ).AsObject();
		var template = root["Objects"].AsArray()[0].AsObject();
		var objects = new JsonArray();
		saved = new List<JsonObject>();
		for ( var i = 0; i < components.Length; i++ )
		{
			var obj = template.DeepClone().AsObject();
			obj["__guid"] = Guid.NewGuid().ToString();
			obj["Name"] = "bk_old_" + i;
			foreach ( var item in obj["Components"].AsArray() ) item["__guid"] = Guid.NewGuid().ToString();
			obj["Components"].AsArray().Add( (JsonNode)components[i].DeepClone() );
			saved.Add( obj.DeepClone().AsObject() );
			objects.Add( (JsonNode)obj );
		}

		root["Objects"] = objects;
		return root.ToJsonString();
	}

	static List<GameObject> Paste( BuildkitRig rig, string blueprint )
	{
		if ( rig.Upload( blueprint, BlueprintPolicy.Current().ChunkChars ) is not null ) return new List<GameObject>();
		return rig.Paste( Vector3.Up * 100f );
	}
}
