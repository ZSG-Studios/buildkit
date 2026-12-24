using System.Text.Json.Nodes;

/// <summary>Consumes Circuit's extension API through normal host placement, settings and wiring.</summary>
public static class BuildkitExtensionTests
{
	const string Id = "buildkitqa.fixture_offset";
	const string ModelPath = "circuit/field/gate.vmdl";
	const int InputGroup = 951701;
	const int OutputGroup = 951702;
	const int SiblingGroup = 951703;

	public static string Run()
	{
		var check = new BuildkitCheck();
		check.True( Game.TypeLibrary.GetType<ToolMode>( "BuildkitExtensionConfiguration" ) is null &&
			Game.TypeLibrary.GetType<ToolMode>( "buildkit_extension_configuration" ) is null &&
			Game.TypeLibrary.GetType<ToolMode>( "Buildkit Extension Configuration" ) is null,
			"the extension fixture does not register a player-facing test tool" );
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		var hooks = CircuitHost.Hooks();
		if ( caller is null || !caller.IsHost || !player.IsValid() || hooks.Host is null )
			return "Extension test requires a local host and installed Circuit hooks.";
		var undo = CircuitSystem.State().UndoTokens;
		if ( undo.TokenFor( caller.Id, InputGroup ).IsValid() || undo.TokenFor( caller.Id, OutputGroup ).IsValid() ||
			undo.TokenFor( caller.Id, SiblingGroup ).IsValid() || CircuitCatalog.Find( Id ) is not null )
			return "Extension fixture identity is already in use.";

		var roots = new List<GameObject>();
		var tokens = new List<GameObject>();
		CircuitCatalogEntry registered = null;
		try
		{
			var before = CircuitExtensions.Snapshot();
			var revision = CircuitExtensions.Revision();
			check.Equal( 1, CircuitExtensions.Version, "the consumer targets extension v1" );
			check.True( !Register( 2 ) && CircuitExtensions.Revision() == revision,
				"unsupported versions are refused without mutating the registry" );
			var freshProofCalls = 0;
			if ( !Register( 1, ( CircuitComponent part ) => { freshProofCalls++; return false; } ) )
			{
				check.True( false, "v1 registry accepts the external component" );
				return check.Result();
			}
			var entry = CircuitCatalog.Find( Id );
			registered = CircuitExtensions.Find( Id );
			check.True( entry == registered && !Register( 1 ) && CircuitExtensions.Revision() == revision + 1,
				"duplicate submission leaves the exact entry and revision unchanged" );
			var after = CircuitExtensions.Snapshot();
			check.True( after.Count == before.Count + 1 &&
				!before.Any( ( CircuitCatalogEntry row ) => row.Id == Id ) &&
				after.Any( ( CircuitCatalogEntry row ) => row == entry ),
				"the new menu snapshot exposes the entry without updating the prior snapshot" );
			check.True( entry is not null && entry.Id == Id && entry.Matches( "fixture offset" ),
				"registered id and English search appear through the catalog" );
			check.True( CircuitCatalog.Find( "gate.add" ) is not null, "built-in Add remains available" );

			var origin = player.WorldPosition + Vector3.Up * 1200f;
			var mount = new Transform( origin, new Angles( 11, 23, 7 ).ToRotation() );
			var root = Place( check, roots, caller, Id, mount );
			if ( !root.IsValid() ) return check.Result();
			var part = root.GetComponent<BuildkitExtensionOffset>();
			check.True( part.IsValid() && part.CatalogId == Id && part.Owner == caller, "typed owned extension is placed" );
			check.Equal( 0, freshProofCalls, "fresh host spawn does not run a restored matcher" );
			if ( !part.IsValid() ) return check.Result();
			var renderer = root.GetComponent<ModelRenderer>();
			var box = root.GetComponent<BoxCollider>();
			var model = renderer?.Model;
			check.True( model is not null && !model.IsError && model.Name == ModelPath && box.IsValid(),
				"render model is the registered authored asset and the host adds its collider" );
			if ( model is null || model.IsError || !box.IsValid() ) return check.Result();
			check.Near( model.Bounds.Size, box.Scale, 0.01f, "collider uses authored bounds" );
			check.Near( mount.Rotation.Forward, root.WorldRotation.Forward, 0.001f, "placement keeps surface orientation" );
			var back = root.WorldTransform.PointToWorld( box.Center - Vector3.Forward * (box.Scale.x * 0.5f) );
			check.Near( 0f, Vector3.Dot( back - mount.Position, mount.Rotation.Forward ), 0.01f, "model is flush to the mounting plane" );
			check.True( root.GetComponent<Rigidbody>() is { MotionEnabled: false }, "world placement is frozen" );

			var input = BuiltIn( roots, caller, "input.constant", origin + Vector3.Right * 60f ) as CircuitConstant;
			var sibling = BuiltIn( roots, caller, "input.constant", origin + Vector3.Right * 120f ) as CircuitConstant;
			var sink = BuiltIn( roots, caller, "gate.add", origin + Vector3.Right * 180f );
			if ( !input.IsValid() || !sibling.IsValid() || !sink.IsValid() )
			{
				check.True( false, "built-in wire endpoints exist" );
				return check.Result();
			}
			input.Value = 5;
			sibling.Value = 3;
			CircuitSystem.Step( 0 );
			var inToken = Link( check, tokens, caller, input, part, "In", InputGroup );
			var outToken = Link( check, tokens, caller, part, sink, "A", OutputGroup );
			var otherToken = Link( check, tokens, caller, sibling, sink, "B", SiblingGroup );
			if ( !inToken.IsValid() || !outToken.IsValid() || !otherToken.IsValid() ) return check.Result();
			var fromInput = part.WireInto( "In" );
			var fromSibling = sink.WireInto( "B" );
			var fromExtension = sink.WireInto( "A" );
			Settle( sink, 10.0 );
			check.Equal( 7.0, part.Output( "Out" ).Number, "stock Constant drives extension with default offset" );
			check.Equal( 10.0, sink.Output( "Out" ).Number, "extension and sibling reach stock Add" );

			var placer = new CircuitPlacer( false );
			placer.Choose( Id );
			var draft = CircuitPartSettings.For( placer ) as BuildkitExtensionDraft;
			check.True( draft is not null && draft.Values is not null, "normal settings lookup creates the registered draft" );
			if ( draft is null || draft.Values is null ) return check.Result();
			draft.Offset = 9;
			var edit = new CircuitEditRequest
			{
				Caller = caller, Target = part, Entry = Id, Scale = 1f, Settings = placer.Settings,
				Hooks = new CircuitPlaceHooks { Apply = ( Component component, string data ) => CircuitMotionConfiguration.Configure( component, data ) }
			};
			check.Equal( null, hooks.Edit( edit ), "normal owned edit accepts the draft JSON" );
			Settle( sink, 17.0 );
			check.True( root.GetComponent<BuildkitExtensionOffset>() == part && root.GetComponent<ModelRenderer>() == renderer &&
				part.WireInto( "In" ) == fromInput && sink.WireInto( "A" ) == fromExtension && sink.WireInto( "B" ) == fromSibling,
				"same-mode edit preserves the root, component, body and exact existing input wires" );
			check.Equal( 14.0, part.Output( "Out" ).Number, "edited setting reaches the extension output" );
			check.Equal( 17.0, sink.Output( "Out" ).Number, "edited signal arrives at the built-in sink" );

			var calls = new List<string>();
			edit.Hooks.Apply = ( Component component, string data ) => { calls.Add( "apply" ); };
			edit.Settings = null;
			check.Equal( null, hooks.Edit( edit ), "empty extension edit is a no-op" );
			edit.Settings = "{ }";
			check.Equal( null, hooks.Edit( edit ), "empty settings object is a no-op" );
			check.True( calls.Count == 0 && part.Offset == 9f && part.WireInto( "In" ) == fromInput &&
				sink.WireInto( "A" ) == fromExtension, "empty edits never configure or replace the component" );

			var runner = CircuitSystem.State().Runner;
			check.True( runner.IsValid(), "production undo listener is present" );
			if ( !runner.IsValid() ) return check.Result();
			runner.OnUndone( new UndoEvent { Client = caller, Objects = new List<GameObject> { outToken } } );
			Settle( sink, 3.0 );
			check.True( !sink.IsWired( "A" ) && sink.WireInto( "B" ) == fromSibling && part.WireInto( "In" ) == fromInput &&
				part.IsValid() && sink.IsValid() && !undo.Knows( outToken ) && undo.Knows( otherToken ) && undo.Knows( inToken ),
				"undo retires only the extension's outgoing wire and its own token" );
			check.Equal( 3.0, sink.Output( "Out" ).Number, "undone input resets while unrelated signal remains" );

			var removed = CircuitExtensions.Unregister( registered );
			check.True( removed && CircuitExtensions.Revision() == revision + 2 &&
				CircuitCatalog.Find( Id ) is null && after.Any( ( CircuitCatalogEntry row ) => row == entry ),
				"retirement removes only the fixture entry and leaves the historical snapshot intact" );
			if ( removed ) registered = null;
			check.True( part.IsValid() && part.WireInto( "In" ) == fromInput && !sink.IsWired( "A" ) && sink.WireInto( "B" ) == fromSibling,
				"retiring the definition leaves already placed devices and their wires intact" );

			if ( !removed ) return check.Result();
			var replaced = CircuitExtensions.Register( 1, Id, "Fixture Offset", "QA Extension", "tune", ModelPath,
				( GameObject go ) => { calls.Add( "factory" ); return go.AddComponent<CircuitConstant>(); } );
			check.True( replaced, "a new factory reuses the retired ID and identical model" );
			if ( !replaced ) return check.Result();
			registered = CircuitExtensions.Find( Id );
			edit.Settings = placer.Settings;
			check.Equal( "circuit.refuse.unknown_component", hooks.Edit( edit ), "replacement cannot edit the original instance" );
			check.True( calls.Count == 0 && root.GetComponent<BuildkitExtensionOffset>() == part &&
				renderer.Model == model && part.Offset == 9f && part.Output( "Out" ).Number == 14.0 &&
				part.WireInto( "In" ) == fromInput && sink.WireInto( "B" ) == fromSibling &&
				undo.Knows( inToken ) && undo.Knows( otherToken ), "no factory replay, settings write or link loss" );

			RestoredFixtures( check, roots, tokens, caller, input, sink, origin + Vector3.Forward * 300f );
		}
		finally
		{
			var liveTokens = tokens.Where( ( GameObject token ) => token.IsValid() && !token.IsDestroyed && undo.Knows( token ) ).ToList();
			if ( liveTokens.Count > 0 )
				undo.Undone( new UndoEvent { Client = caller, Objects = liveTokens } );
			foreach ( var token in tokens )
				if ( token.IsValid() && !token.IsDestroyed ) token.DestroyImmediate();
			foreach ( var root in roots )
				if ( root.IsValid() && !root.IsDestroyed ) root.DestroyImmediate();
			if ( registered is not null )
				check.True( CircuitExtensions.Unregister( registered ), "retired the fixture registration" );
		}
		return check.Result();
	}

	// All copies are read through GameObject.Deserialize before their first host activation.
	static void RestoredFixtures( BuildkitCheck check, List<GameObject> roots, List<GameObject> tokens,
		Connection caller, CircuitConstant source, CircuitComponent sink, Vector3 origin )
	{
		// The synchronous fixture submits multiple edits in one game second. Keep the
		// production host edit path and isolate only its unrelated request-rate limit.
		var policy = CircuitPolicy.Current();
		var oldRate = policy.SpawnsPerSecond;
		var cases = new[] { "correct", "different_type", "no_matcher", "throws", "not_registered", "replaced_during_match" };
		try
		{
			policy.SpawnsPerSecond = 0;
			for ( var i = 0; i < cases.Length; i++ )
				Restored( check, roots, tokens, caller, source, sink, origin + Vector3.Right * (i * 60f), cases[i], 951710 + i * 2 );
		}
		finally { policy.SpawnsPerSecond = oldRate; }
	}

	static void Restored( BuildkitCheck check, List<GameObject> roots, List<GameObject> tokens,
		Connection caller, CircuitConstant source, CircuitComponent sink, Vector3 where, string scenario, int group )
	{
		var id = "buildkitqa.restore_" + scenario;
		var current = CircuitExtensions.Find( id );
		if ( current is not null )
		{
			check.True( false, scenario + " fixture ID already registered" );
			return;
		}

		var factoryCalls = 0;
		var proofCalls = 0;
		var applyCalls = 0;
		var laterProofCalls = 0;
		System.Func<GameObject, CircuitComponent> factory = ( GameObject go ) =>
		{
			factoryCalls++;
			return go.AddComponent<BuildkitExtensionOffset>();
		};
		System.Func<CircuitComponent, bool> laterProof = ( CircuitComponent part ) =>
		{
			laterProofCalls++;
			return part is BuildkitExtensionOffset;
		};
		System.Func<CircuitComponent, bool> proof = null;
		if ( scenario != "no_matcher" && scenario != "not_registered" )
		{
			proof = ( CircuitComponent part ) =>
			{
				proofCalls++;
				if ( scenario == "throws" ) throw new InvalidOperationException( "fixture restore matcher" );
				if ( scenario == "replaced_during_match" && CircuitExtensions.Unregister( current ) )
					current = RestoreRegistration( id, factory, laterProof );
				return part is BuildkitExtensionOffset;
			};
		}

		try
		{
			if ( scenario != "not_registered" )
			{
				current = RestoreRegistration( id, factory, proof );
				if ( current is null )
				{
					check.True( false, scenario + " registration failed" );
					return;
				}
			}

			var root = ReadRestoredBody( check, roots, id, where, scenario == "different_type" );
			var target = root?.GetComponent<CircuitComponent>( true );
			if ( !target.IsValid() )
			{
				check.True( false, scenario + " restore yielded no Circuit component" );
				return;
			}
			Ownable.Set( root, caller );
			root.Enabled = true;
			var expectedProofs = proof is null ? 0 : 1;
			check.Equal( expectedProofs, proofCalls, scenario + " has one initial proof attempt at most" );
			check.Equal( 0, laterProofCalls, scenario + " does not use a later definition during activation" );
			check.True( target.Active && target.Owner == caller, scenario + " restored body remains active and owned" );

			var inputUndo = Link( check, tokens, caller, source, target, "In", group );
			var outputUndo = Link( check, tokens, caller, target, sink, "A", group + 1 );
			if ( !inputUndo.IsValid() || !outputUndo.IsValid() ) return;
			var incoming = target.WireInto( "In" );
			var outgoing = sink.WireInto( "A" );
			var sibling = sink.WireInto( "B" );
			var model = root.GetComponent<ModelRenderer>();
			var componentId = target.Id;
			Settle( sink, 12.0 );
			check.Equal( 12.0, sink.Output( "Out" ).Number, scenario + " saved offset plus both live inputs" );
			var savedRevision = target.WireRevision;
			var sinkRevision = sink.WireRevision;
			var body = new CircuitEditRequest
			{
				Target = target, Entry = id, Scale = 1f, Settings = "{\"Offset\":11}",
				Hooks = new CircuitPlaceHooks
				{
					Apply = ( Component part, string data ) =>
					{
						applyCalls++;
						CircuitMotionConfiguration.Configure( part, data );
					}
				}
			};
			System.Func<CircuitEditRequest, string> edit = request => CircuitHost.Hooks().Edit( request );
			check.Equal( "circuit.refuse.not_yours", edit( body ), scenario + " edit without caller is refused" );
			check.True( applyCalls == 0 && proofCalls == expectedProofs && laterProofCalls == 0,
				scenario + " unauthorized edit runs neither matcher nor settings callback" );

			body.Caller = caller;
			var allowed = scenario == "correct";
			check.Equal( allowed ? null : "circuit.refuse.unknown_component", edit( body ), scenario + " first owned edit" );
			Settle( sink, allowed ? 19.0 : 12.0 );
			check.True( target.WireInto( "In" ) == incoming && sink.WireInto( "A" ) == outgoing &&
				sink.WireInto( "B" ) == sibling && target.WireRevision == savedRevision && sink.WireRevision == sinkRevision,
				scenario + " first edit preserves all three live wires and revisions" );

			if ( allowed )
			{
				root.Enabled = false;
				root.Enabled = true;
				body.Settings = "{\"Offset\":12}";
				check.Equal( null, edit( body ), "correct restored component still edits after a same-entry re-enable" );
				Settle( sink, 20.0 );
				check.Equal( 20.0, sink.Output( "Out" ).Number, "same-entry re-enable preserves the live signal path" );
			}

			// A missing or invalid first load may later have a valid entry. It still
			// cannot bind this already-live instance. A previously proven entry cannot
			// transfer its authorization to a different registration either.
			if ( scenario != "replaced_during_match" )
			{
				if ( current is not null && !CircuitExtensions.Unregister( current ) )
				{
					check.True( false, scenario + " could not retire exact entry" );
					return;
				}
				current = RestoreRegistration( id, factory, laterProof );
			}
			if ( current is null )
			{
				check.True( false, scenario + " replacement registration missing" );
				return;
			}
			root.Enabled = false;
			root.Enabled = true;
			body.Settings = "{\"Offset\":21}";
			check.Equal( "circuit.refuse.unknown_component", edit( body ), scenario + " replacement cannot rebind on enable or edit" );
			Settle( sink, allowed ? 20.0 : 12.0 );
			check.Equal( allowed ? 20.0 : 12.0, sink.Output( "Out" ).Number, scenario + " signal unchanged by refused edit" );
			check.True( target.IsValid() && target.Id == componentId && root.GetComponent<ModelRenderer>() == model &&
				target.WireInto( "In" ) == incoming && sink.WireInto( "A" ) == outgoing && sink.WireInto( "B" ) == sibling,
				scenario + " refusal preserves exact component, body and wires" );
			check.True( factoryCalls == 0 && proofCalls == expectedProofs && laterProofCalls == 0 &&
				applyCalls == (allowed ? 2 : 0), scenario + " no factory replay, matcher retry, or refused settings writes" );
		}
		finally
		{
			if ( current is not null )
				check.True( CircuitExtensions.Unregister( current ), scenario + " retires its exact test entry" );
		}
	}

	static CircuitCatalogEntry RestoreRegistration( string id, System.Func<GameObject, CircuitComponent> factory,
		System.Func<CircuitComponent, bool> matcher )
	{
		if ( !CircuitExtensions.Register( 1, id, "Fixture Restored Offset", "QA Extension", "tune", ModelPath,
			factory, null, "", matcher ) ) return null;
		return CircuitExtensions.Find( id );
	}

	static GameObject ReadRestoredBody( BuildkitCheck check, List<GameObject> roots, string id, Vector3 where, bool otherType )
	{
		var model = CircuitLooks.Model( ModelPath );
		if ( model is null || model.IsError )
		{
			check.True( false, id + " requires the mounted authored model" );
			return null;
		}
		var saved = new GameObject( false, "buildkit_extension_save_source" );
		roots.Add( saved );
		saved.WorldPosition = where;
		saved.AddComponent<ModelRenderer>().Model = model;
		var box = saved.AddComponent<BoxCollider>();
		box.Center = model.Bounds.Center;
		box.Scale = model.Bounds.Size;
		saved.AddComponent<Rigidbody>().MotionEnabled = false;
		CircuitComponent prior;
		if ( otherType )
		{
			var part = saved.AddComponent<BuildkitExtensionOtherOffset>();
			part.Offset = 4f;
			prior = part;
		}
		else
		{
			var part = saved.AddComponent<BuildkitExtensionOffset>();
			part.Offset = 4f;
			prior = part;
		}
		prior.CatalogId = id;
		var snapshot = saved.Serialize()?.AsObject();
		if ( snapshot is null )
		{
			check.True( false, id + " saved root did not serialize" );
			return null;
		}
		snapshot["__guid"] = JsonValue.Create( Guid.NewGuid() );
		foreach ( var component in snapshot["Components"].AsArray() )
			component["__guid"] = JsonValue.Create( Guid.NewGuid() );
		snapshot["Enabled"] = false;
		var root = new GameObject( false, "buildkit_extension_restore" );
		roots.Add( root );
		using ( Game.ActiveScene.BatchGroup() )
			root.Deserialize( snapshot, new GameObject.DeserializeOptions { DisableScripts = true } );
		var restored = root.GetComponent<CircuitComponent>( true );
		check.True( restored.IsValid() && restored != prior && restored.Id != prior.Id && !root.Enabled &&
			restored.CatalogId == id && root.GetComponent<ModelRenderer>( true )?.Model == model &&
			( otherType ? restored is BuildkitExtensionOtherOffset : restored is BuildkitExtensionOffset ),
			id + " deserialized same ID and model with the historical component type" );
		return root;
	}

	static void Settle( CircuitComponent sink, double expected )
	{
		for ( var i = 0; i < 16 && sink.Output( "Out" ).Number != expected; i++ )
			CircuitSystem.Step( 0 );
	}

	static bool Register( int version, System.Func<CircuitComponent, bool> matcher = null ) =>
		CircuitExtensions.Register( version, Id, "Fixture Offset", "QA Extension", "tune", ModelPath,
			( GameObject root ) => root.AddComponent<BuildkitExtensionOffset>(),
			() => new BuildkitExtensionDraft(), "fixture offset numeric", matcher );

	static GameObject Place( BuildkitCheck check, List<GameObject> roots, Connection caller, string id, Transform surface )
	{
		var result = CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = caller, Entry = id, Surface = surface } );
		var root = result.Object;
		if ( root.IsValid() ) roots.Add( root );
		check.True( result.Ok && root.IsValid(), "extension placement succeeds " + result.Reason );
		if ( !result.Ok || !root.IsValid() ) return null;
		Ownable.Set( root, caller );
		root.Enabled = true;
		return root;
	}

	static CircuitComponent BuiltIn( List<GameObject> roots, Connection caller, string id, Vector3 origin )
	{
		var root = new GameObject( false, "buildkit_extension_control" );
		roots.Add( root );
		root.WorldPosition = origin;
		Ownable.Set( root, caller );
		var part = CircuitCatalog.Find( id ).Create( root );
		part.CatalogId = id;
		root.Enabled = true;
		return part;
	}

	static GameObject Link( BuildkitCheck check, List<GameObject> tokens, Connection caller,
		CircuitComponent source, CircuitComponent target, string input, int group )
	{
		var result = CircuitHost.Hooks().Link( new CircuitLinkRequest
		{
			Caller = caller, Source = source, Output = "Out", Target = target, Input = input, Group = group
		} );
		if ( result.Object.IsValid() && result.New ) tokens.Add( result.Object );
		check.True( result.Ok && result.New && result.Object.IsValid(), "created an independent wire undo token " + group );
		return result.Ok && result.New ? result.Object : null;
	}
}

public sealed class BuildkitExtensionOffset : CircuitComponent
{
	[Property, ClientEditable]
	public float Offset { get; set; } = 2f;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "In", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number );
	}

	protected override void Evaluate() => Set( "Out", Number( "In" ) + Offset );
}

public sealed class BuildkitExtensionOtherOffset : CircuitComponent
{
	[Property, ClientEditable]
	public float Offset { get; set; } = 2f;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "In", CircuitType.Number );
		ports.Output( "Out", CircuitType.Number );
	}

	protected override void Evaluate() => Set( "Out", Number( "In" ) + Offset );
}

public sealed class BuildkitExtensionDraft : CircuitPartSettings
{
	public float Offset
	{
		get => Values.Read( "Offset" ) is { } value ? Json.FromNode<float>( value ) : 2f;
		set => Values.Write( "Offset", Json.ToNode( value ) );
	}
}
