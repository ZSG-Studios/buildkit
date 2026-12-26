using Sandbox.UI;

/// <summary>
/// If and Select (item 106): every order of wiring gives the same result, a value passes on as the
/// kind it is, typed values stand in for unwired choices, and Condition reads as a player means it.
/// </summary>
public static class CircuitIfSelectTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		var rig = new CircuitTestRig();
		try
		{
			Orders( check, rig );
			Typed( check, rig );
			Conditions( check, rig );
			Chain( check, rig );
			Select( check, rig );
			Sandbox( check, rig );
			Released( check, rig );
			Sheets( check, rig );
		}
		finally
		{
			rig.Dispose();
		}

		return check.Result();
	}

	static void Orders( CircuitCheck check, CircuitTestRig rig )
	{
		var orders = new[]
		{
			new[] { "Condition", "Then", "Else", "Out" }, new[] { "Out", "Then", "Else", "Condition" },
			new[] { "Then", "Out", "Condition", "Else" }, new[] { "Else", "Condition", "Out", "Then" },
			new[] { "Out", "Condition", "Else", "Then" }, new[] { "Else", "Then", "Condition", "Out" }
		};
		foreach ( var order in orders )
		{
			var name = string.Join( " then ", order );
			var choose = rig.Spawn( "gate.if" );
			var condition = (CircuitConstant)rig.Spawn( "input.constant" );
			var number = (CircuitConstant)rig.Spawn( "input.constant" );
			var text = (CircuitConstant)rig.Spawn( "input.constant" );
			var screen = rig.Spawn( "display.text_screen" );
			number.Value = 5;
			text.Message = "shut";
			rig.Run( 1, 0 );
			foreach ( var port in order )
			{
				var refused = port switch
				{
					"Condition" => rig.Wire( condition, "Out", choose, "Condition" ),
					"Then" => rig.Wire( number, "Out", choose, "Then" ),
					"Else" => rig.Wire( text, "Text", choose, "Else" ),
					_ => rig.Wire( choose, "Out", screen, "Text" )
				};
				check.Equal( null, refused, name + ": " + port + " connects" );
				rig.Run( 1, 0 );
			}

			check.Equal( "shut", screen.Input( "Text" ).Text, name + ": Else while off" );
			condition.Value = 1;
			rig.Run( 2, 0 );
			check.Equal( "5", screen.Input( "Text" ).Text, name + ": Then while on" );
			check.True( choose.Output( "Out" ).Type == CircuitType.Number, name + ": a number stays a number" );
			number.Value = 7;
			rig.Run( 2, 0 );
			check.Equal( "7", screen.Input( "Text" ).Text, name + ": follows Then while on" );
			for ( var i = 0; i < 6; i++ )
			{
				condition.Value = i % 2;
				rig.Run( 1, 0 );
			}
			rig.Run( 1, 0 );
			check.Equal( "7", screen.Input( "Text" ).Text, name + ": right after quick flips" );
			check.Equal( null, CircuitWiring.Unlink( Connection.Local, choose, "Then" ), name + ": unwire Then" );
			rig.Run( 2, 0 );
			check.Equal( "", screen.Input( "Text" ).Text, name + ": an empty choice is empty text beside a text" );
		}
	}

	static void Typed( CircuitCheck check, CircuitTestRig rig )
	{
		var choose = (CircuitIfGate)rig.Spawn( "gate.if" );
		choose.ThenValue = "5";
		choose.ElseValue = "10";
		rig.Run( 1, 0 );
		check.Equal( 10.0, CircuitTestRig.Number( choose ), "typed Else" );
		rig.Feed( choose, "Condition", true );
		check.Equal( 5.0, CircuitTestRig.Number( choose ), "typed Then" );
		choose.ThenValue = "open";
		rig.Run( 1, 0 );
		check.Equal( "open", choose.Output( "Out" ).Text, "a changed setting shows at once" );
		choose.ThenValue = "Off";
		rig.Run( 1, 0 );
		check.True( choose.Output( "Out" ).Type == CircuitType.Bool && !choose.Output( "Out" ).IsOn, "off is off" );

		var wired = (CircuitConstant)rig.Spawn( "input.constant" );
		wired.Value = 3;
		rig.Run( 1, 0 );
		check.Equal( null, rig.Wire( wired, "Out", choose, "Then" ), "wire over a typed value" );
		rig.Run( 1, 0 );
		check.Equal( 3.0, CircuitTestRig.Number( choose ), "the wire wins" );
		CircuitWiring.Unlink( Connection.Local, choose, "Then" );
		rig.Run( 1, 0 );
		check.True( !choose.Output( "Out" ).IsOn, "and the typed value is back" );
	}

	static void Conditions( CircuitCheck check, CircuitTestRig rig )
	{
		var choose = (CircuitIfGate)rig.Spawn( "gate.if" );
		choose.ThenValue = "1";
		choose.ElseValue = "2";
		Condition( check, rig, choose, CircuitValue.Of( -1.0 ), true );
		Condition( check, rig, choose, CircuitValue.Of( 0.0 ), false );
		Condition( check, rig, choose, CircuitValue.Of( "0" ), false );
		Condition( check, rig, choose, CircuitValue.Of( "False" ), false );
		Condition( check, rig, choose, CircuitValue.Of( "off" ), false );
		Condition( check, rig, choose, CircuitValue.Of( "no" ), false );
		Condition( check, rig, choose, CircuitValue.Of( "" ), false );
		Condition( check, rig, choose, CircuitValue.Of( "Bob" ), true );
		Condition( check, rig, choose, CircuitValue.Of( "1" ), true );
	}

	static void Condition( CircuitCheck check, CircuitTestRig rig, CircuitIfGate choose, CircuitValue value, bool on )
	{
		rig.Feed( choose, "Condition", value );
		rig.Run( 1, 0 );
		check.Equal( on ? 1.0 : 2.0, CircuitTestRig.Number( choose ), "Condition " + value );
	}

	static void Chain( CircuitCheck check, CircuitTestRig rig )
	{
		var first = (CircuitIfGate)rig.Spawn( "gate.if" );
		var second = (CircuitIfGate)rig.Spawn( "gate.if" );
		check.Equal( null, rig.Wire( first, "Out", second, "Else" ), "an If into an If before either has a value" );
		check.Equal( null, rig.Wire( second, "Out", first, "Else" ), "and back, a loop" );
		rig.Run( 4, 0 );
		first.ElseValue = "x";
		CircuitWiring.Unlink( Connection.Local, first, "Else" );
		rig.Run( 4, 0 );
		check.Equal( "x", second.Output( "Out" ).Text, "the value goes through both" );
	}

	static void Select( CircuitCheck check, CircuitTestRig rig )
	{
		var select = (CircuitSelectGate)rig.Spawn( "gate.select" );
		select.AValue = "one";
		select.BValue = "2";
		select.CValue = "on";
		rig.Run( 1, 0 );
		check.Equal( "", select.Output( "Out" ).Text, "Index 0 picks nothing" );
		rig.Feed( select, "Index", 1.0 );
		check.Equal( "one", select.Output( "Out" ).Text, "typed A" );
		rig.Feed( select, "Index", 2.0 );
		check.Equal( 2.0, CircuitTestRig.Number( select ), "typed B is a number" );
		rig.Feed( select, "Index", 3.0 );
		check.True( CircuitTestRig.Bool( select, "Out" ), "typed C is on" );
		rig.Feed( select, "D", new Vector3( 1, 2, 3 ) );
		rig.Feed( select, "Index", 4.0 );
		check.True( select.Output( "Out" ).Vector == new Vector3( 1, 2, 3 ), "a value of any kind passes" );
	}

	static void Sandbox( CircuitCheck check, CircuitTestRig rig )
	{
		var choose = (CircuitIfGate)rig.Spawn( "gate.if" );
		choose.ThenValue = "9";
		rig.Feed( choose, "Condition", true );
		check.Equal( 9.0, CircuitTestRig.Number( choose ), "typed before a Sandbox link" );
		choose.Then = 0;
		rig.Run( 1, 0 );
		check.Equal( 0.0, CircuitTestRig.Number( choose ), "a Sandbox delivery, even 0, wins over the typed value" );
		choose.Then = 4;
		rig.Run( 1, 0 );
		check.Equal( 4.0, CircuitTestRig.Number( choose ), "and is followed" );
	}

	static bool Named( string id, CircuitComponent part ) => id == "gate.if" ? part is CircuitIfGate : part is CircuitSelectGate;

	// What released builds rely on: saves name the part's own class, wires name its ports, and the
	// spawn sheet has a page for it.
	// The complaint was about using it: the real Wire settings sheet shows each value, what is typed
	// there reaches the gate through the host's own check, and a wired input shows the wire's value.
	static void Sheets( CircuitCheck check, CircuitTestRig rig )
	{
		Sheet( check, rig, "gate.if", "Condition", "then,else", new[] { 1.0, 0.0 } );
		Sheet( check, rig, "gate.select", "Index", "a,b,c,d", new[] { 1.0, 2.0, 3.0, 4.0 } );
	}

	// pick[i] on the port that chooses brings out the value of setting i.
	static void Sheet( CircuitCheck check, CircuitTestRig rig, string id, string chooser, string settings, double[] pick )
	{
		var names = settings.Split( ',' );
		var gate = rig.Spawn( id );
		Ownable.Set( gate.GameObject, Connection.Local );
		var captions = new List<string>();
		foreach ( var name in names )
		{
			var caption = new Label();
			CircuitSheetPhrase.Set( caption, "#circuit.setting." + name );
			captions.Add( caption.Text );
			caption.Delete( true );
		}

		var first = new System.Text.Json.Nodes.JsonObject();
		for ( var i = 0; i < names.Length; i++ ) first[char.ToUpperInvariant( names[i][0] ) + names[i].Substring( 1 ) + "Value"] = "saved " + names[i];
		CircuitMotionConfiguration.Configure( gate, first.ToJsonString() );

		var root = new Panel();
		try
		{
			var draft = CircuitCatalogSheet.LiveDraft( gate );
			var sheet = root.AddChild( new CircuitCatalogSheet( draft, true, true, gate ) );
			var baseline = draft.Settings;
			Settle( sheet );
			var boxes = captions.Select( x => Box( sheet, x ) ).ToList();
			for ( var i = 0; i < names.Length; i++ )
			{
				check.True( boxes[i] is not null, $"{id}: the sheet has a box for {names[i]}" );
				if ( boxes[i] is null ) return;
				check.Equal( "saved " + names[i], boxes[i].Text, $"{id}: the {names[i]} box shows the gate's value" );
			}

			for ( var i = 0; i < names.Length; i++ )
			{
				boxes[i].Text = "typed " + names[i];
				boxes[i].OnValueChanged();
			}

			var patch = CircuitWireToolSheet.Changes( baseline, draft.Settings );
			check.True( patch is not null, id + ": typing changes the sheet's draft" );
			var request = new CircuitEditRequest { Caller = Connection.Local, Target = gate, Entry = id, Settings = patch,
				Hooks = new CircuitPlaceHooks { Apply = ( part, data ) => CircuitMotionConfiguration.Configure( part, data ) } };
			check.Equal( null, CircuitWireTool.SettingsHost().Apply( request ), id + ": the host takes what was typed" );

			var picker = (CircuitConstant)rig.Spawn( "input.constant" );
			check.Equal( null, rig.Wire( picker, "Out", gate, chooser ), $"{id}: {chooser} is wired" );
			for ( var i = 0; i < names.Length; i++ )
			{
				picker.Value = (float)pick[i];
				rig.Run( 2, 0 );
				check.Equal( "typed " + names[i], gate.Output( "Out" ).Text, $"{id}: {chooser} {pick[i]} gives the typed {names[i]}" );
			}

			var source = (CircuitConstant)rig.Spawn( "input.constant" );
			source.Value = 7;
			var input = char.ToUpperInvariant( names[0][0] ) + names[0].Substring( 1 );
			picker.Value = (float)pick[0];
			check.Equal( null, rig.Wire( source, "Out", gate, input ), $"{id}: {input} is wired" );
			rig.Run( 2, 0 );
			check.Equal( 7.0, CircuitTestRig.Number( gate ), id + ": the wire wins over the typed value" );
			gate.Readout = gate.Describe();
			Settle( sheet );
			check.Equal( 1, sheet.Descendants.Count( x => x.HasClass( "part-wired" ) ), id + ": only the wired setting gives up its box" );
			check.Equal( "7", sheet.Descendants.OfType<Label>().FirstOrDefault( x => x.HasClass( "wired-value" ) )?.Text,
				id + ": the sheet shows the wire's value" );
			check.True( Box( sheet, captions[0] ) is null, $"{id}: the {names[0]} box is hidden while wired" );
			check.Equal( "typed " + names[1], Box( sheet, captions[1] )?.Text, $"{id}: the {names[1]} box keeps its value" );
		}
		finally
		{
			root.Delete( true );
		}
	}

	// A panel on no screen ticks no children, so each part of the sheet is ticked by hand.
	static void Settle( Panel sheet )
	{
		for ( var tick = 0; tick < 5; tick++ )
		{
			sheet.Tick();
			foreach ( var fields in sheet.Descendants.OfType<UISheet>().ToList() ) fields.Tick();
			foreach ( var box in sheet.Descendants.OfType<TextEntry>().ToList() ) box.Tick();
		}
	}

	// The text box of the shown row with this caption.
	static TextEntry Box( Panel sheet, string caption ) => sheet.Descendants
		.Where( x => x.HasClass( "sheet-row" ) && x.Style.Display != DisplayMode.None &&
			x.Children.OfType<Label>().Any( y => y.HasClass( "label" ) && y.Text == caption ) )
		.SelectMany( x => x.Descendants.OfType<TextEntry>() ).FirstOrDefault();

	static void Released( CircuitCheck check, CircuitTestRig rig )
	{
		ReleasedPart( check, rig, "gate.if", "Condition,Then,Else" );
		ReleasedPart( check, rig, "gate.select", "Index,A,B,C,D" );
	}

	static void ReleasedPart( CircuitCheck check, CircuitTestRig rig, string id, string inputs )
	{
		{
			var gate = rig.Spawn( id );
			check.True( Named( id, gate ), id + " keeps the class a saved build names" );
			check.Equal( inputs, string.Join( ",", gate.Ports.Inputs.Select( x => x.Id ) ), id + " keeps its input ids" );
			check.Equal( "Out", string.Join( ",", gate.Ports.Outputs.Select( x => x.Id ) ), id + " keeps its output id" );

			// A released save carries the fixed kind in Binding, which no part has now.
			var saved = gate.GameObject.Serialize().AsObject();
			foreach ( var component in saved["Components"].AsArray() )
				component["Binding"] = System.Text.Json.Nodes.JsonValue.Create( 1 + (int)CircuitType.Number );
			var text = saved.ToJsonString();
			gate.GameObject.DestroyImmediate();
			var root = rig.Keep( new GameObject( false ) );
			root.Deserialize( System.Text.Json.Nodes.JsonNode.Parse( text ).AsObject() );
			root.Enabled = true;
			check.True( Named( id, root.Components.Get<CircuitComponent>( FindMode.EverythingInSelf ) ), id + " is found in a released save" );

			// A gate is chosen with the Gate tool's placer.
			var place = new CircuitPlacer( true );
			place.Choose( id );
			var draft = CircuitPartSettings.For( place );
			check.True( id == "gate.if" ? draft is CircuitIfDraft : draft is CircuitSelectDraft, id + " shows its values in the sheet" );
		}
	}
}
