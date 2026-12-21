/// <summary>Extension refusal must leave no placement candidate or stale registry ownership.</summary>
public static class BuildkitExtensionRefusalTests
{
	const string ModelPath = "circuit/field/gate.vmdl";
	const string Missing = "buildkitqa.absent_asset";
	const string Wrong = "buildkitqa.foreign_factory";
	const string Throwing = "buildkitqa.throwing_factory";
	const string Replaced = "buildkitqa.replaced_factory";

	public static string Run()
	{
		var check = new BuildkitCheck();
		var caller = Connection.Local;
		var player = Player.FindLocalPlayer();
		if ( caller is null || !caller.IsHost || !player.IsValid() || CircuitHost.Hooks().Spawn is null )
			return "Extension refusal test requires a local Circuit host.";
		var ids = new[] { Missing, Wrong, Throwing, Replaced };
		if ( ids.Any( ( string id ) => CircuitCatalog.Find( id ) is not null ) )
			return "Extension refusal fixture IDs are in use.";

		var registrations = new List<CircuitCatalogEntry>();
		var roots = new List<GameObject>();
		var baseline = CircuitExtensions.Snapshot().Count;
		var surface = new Transform( player.WorldPosition + Vector3.Up * 1250f );
		try
		{
			var called = 0;
			var missing = Register( registrations, Missing, "buildkitqa/missing_fixture_c6e33a.vmdl",
				( GameObject root ) =>
				{
					called++;
					roots.Add( root );
					return root.AddComponent<BuildkitExtensionRefusalPart>();
				} );
			check.True( missing is not null, "a syntactically valid path registers before asset lookup" );
			ExpectRefusal( check, roots, caller, surface, Missing, "circuit.refuse.model_missing" );
			check.Equal( 0, called, "missing model never invokes the extension factory" );

			var foreign = new GameObject( false, "buildkit_extension_foreign_result" );
			roots.Add( foreign );
			var foreignPart = foreign.AddComponent<BuildkitExtensionRefusalPart>();
			var foreignId = foreignPart.CatalogId;
			GameObject wrongCandidate = null;
			check.True( Register( registrations, Wrong, ModelPath, ( GameObject root ) =>
			{
				wrongCandidate = root;
				roots.Add( root );
				return foreignPart;
			} ) is not null, "foreign factory registered" );
			ExpectRefusal( check, roots, caller, surface, Wrong, "circuit.refuse.unknown_component" );
			check.True( wrongCandidate is not null && Gone( wrongCandidate ), "wrong-root result retires only the placement candidate" );
			check.True( !Gone( foreign ) && foreignPart.IsValid() && foreignPart.GameObject == foreign &&
				foreignPart.CatalogId == foreignId && !foreign.Enabled, "the foreign result stays unchanged" );

			GameObject thrownCandidate = null;
			check.True( Register( registrations, Throwing, ModelPath, ( GameObject root ) =>
			{
				thrownCandidate = root;
				roots.Add( root );
				root.AddComponent<BuildkitExtensionRefusalPart>();
				throw new InvalidOperationException( "extension fixture refused after creating a part" );
			} ) is not null, "throwing factory registered" );
			ExpectRefusal( check, roots, caller, surface, Throwing, "circuit.refuse.unknown_component" );
			check.True( thrownCandidate is not null && Gone( thrownCandidate ), "a partial candidate is retired after a factory exception" );

			CircuitCatalogEntry stale = null;
			CircuitCatalogEntry replacement = null;
			GameObject staleCandidate = null;
			stale = Register( registrations, Replaced, ModelPath, ( GameObject root ) =>
			{
				staleCandidate = root;
				roots.Add( root );
				var part = root.AddComponent<BuildkitExtensionRefusalPart>();
				if ( CircuitExtensions.Unregister( stale ) )
					replacement = Register( registrations, Replaced, ModelPath,
						( GameObject fresh ) => fresh.AddComponent<BuildkitExtensionRefusalPart>() );
				return part;
			} );
			check.True( stale is not null, "initial registration for replacement case" );
			ExpectRefusal( check, roots, caller, surface, Replaced, "circuit.refuse.unknown_component" );
			check.True( staleCandidate is not null && Gone( staleCandidate ) &&
				replacement is not null && CircuitExtensions.Find( Replaced ) == replacement,
				"replacement during construction retires the stale candidate and preserves the new definition" );
			var revision = CircuitExtensions.Revision();
			check.True( !CircuitExtensions.Unregister( stale ) && CircuitExtensions.Revision() == revision &&
				CircuitExtensions.Find( Replaced ) == replacement, "an old registration handle cannot retire its replacement" );

			var success = Spawn( caller, surface, Replaced );
			var placed = success.Object;
			if ( placed.IsValid() ) roots.Add( placed );
			check.True( success.Ok && placed.IsValid() && !placed.IsDestroyed,
				"replacement spawn result: " + (success.Reason ?? "no refusal") );
			if ( success.Ok && placed.IsValid() && !placed.IsDestroyed )
			{
				// The host returns an inactive root. The tool enables it after setting its owner.
				var placedPart = placed.GetComponent<BuildkitExtensionRefusalPart>( true );
				check.True( !placed.Enabled && placedPart.IsValid() && placedPart.GameObject == placed &&
					placedPart.CatalogId == Replaced, "replacement is the expected part on the inactive placed root" );
			}
		}
		finally
		{
			foreach ( var root in roots )
				if ( !Gone( root ) ) root.DestroyImmediate();
			foreach ( var entry in registrations )
				if ( CircuitExtensions.Find( entry.Id ) == entry ) CircuitExtensions.Unregister( entry );
		}

		check.Equal( baseline, CircuitExtensions.Snapshot().Count, "fixture registrations are gone" );
		check.True( ids.All( ( string id ) => CircuitExtensions.Find( id ) is null ), "every exact fixture id is retired" );
		check.True( roots.All( ( GameObject root ) => Gone( root ) ), "fixture roots are gone" );
		return check.Result();
	}

	static CircuitCatalogEntry Register( List<CircuitCatalogEntry> registrations, string id, string path,
		System.Func<GameObject, CircuitComponent> factory )
	{
		if ( !CircuitExtensions.Register( 1, id, "Fixture Refusal", "QA Extension", "tune", path, factory ) ) return null;
		var entry = CircuitExtensions.Find( id );
		if ( entry is not null ) registrations.Add( entry );
		return entry;
	}

	static void ExpectRefusal( BuildkitCheck check, List<GameObject> roots, Connection caller,
		Transform surface, string id, string reason )
	{
		var result = Spawn( caller, surface, id );
		if ( result.Object.IsValid() ) roots.Add( result.Object );
		check.True( !result.Ok && result.Object is null && result.Reason == reason, id + " refusal " + result.Reason );
	}

	static CircuitHostResult Spawn( Connection caller, Transform surface, string id ) =>
		CircuitHost.Hooks().Spawn( new CircuitSpawnRequest { Caller = caller, Surface = surface, Entry = id } );

	static bool Gone( GameObject root ) => !root.IsValid() || root.IsDestroyed;
}

public sealed class BuildkitExtensionRefusalPart : CircuitComponent
{
	protected override void DefinePorts( CircuitPorts ports ) => ports.Output( "Out", CircuitType.Number );
}
