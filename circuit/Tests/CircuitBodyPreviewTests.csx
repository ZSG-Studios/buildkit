/// <summary>The placement preview draws every shown model of an extension body and leaves nothing behind.</summary>
public static class CircuitBodyPreviewTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		GameObject made = null;
		var pieces = CircuitPlacer.Pieces( () =>
		{
			made = new GameObject( false, "preview_body" );
			made.AddComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
			var arm = new GameObject( made, true, "arm" );
			arm.LocalPosition = new Vector3( 0, 0, 12 );
			arm.AddComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
			var hidden = new GameObject( made, false, "hidden" );
			hidden.AddComponent<ModelRenderer>().Model = Model.Load( "models/dev/box.vmdl" );
			return made;
		} );
		check.True( pieces.Count == 2, "every shown model, no hidden one" );
		check.True( pieces.Count == 2 && pieces.Any( x => x.Local.Position.AlmostEqual( new Vector3( 0, 0, 12 ) ) ), "placed relative to the root" );
		check.True( !made.IsValid() || made.IsDestroyed, "the copy is removed" );
		check.True( CircuitPlacer.Pieces( () => null ).Count == 0, "no body, no pieces" );
		return check.Result();
	}
}

/// <summary>A part that refuses a placement leaves nothing behind and, when it marks the root, no second message.</summary>
public static class CircuitPartRefusalTests
{
	public static string Run()
	{
		var check = new CircuitCheck();
		if ( CircuitHost.Hooks().Host is null ) return check.Result();
		foreach ( var told in new[] { true, false } )
		{
			const string id = "test.refusing_part";
			var part = new CircuitRefusingPart { Told = told };
			check.True( CircuitExtensions.RegisterPart( 1, id, "Refusing", "Test", "memory", "models/dev/box.vmdl", part ), "part registered" );
			var entry = CircuitExtensions.Find( id );
			try
			{
				var result = CircuitSpawner.Spawn( new CircuitSpawnRequest { Caller = Connection.Local, Entry = id,
					Surface = new Transform( new Vector3( 0, 0, 2000 ) ) } );
				check.True( !result.Ok && result.Object is null, "nothing placed" );
				check.True( result.Reason == (told ? "" : "circuit.refuse.unknown_component"), "one message" );
				check.True( !part.Made.IsValid() || part.Made.IsDestroyed, "the body is removed" );
			}
			finally { CircuitExtensions.Unregister( entry ); }
		}
		return check.Result();
	}
}

public class CircuitRefusingPart : CircuitExtensionPart
{
	public bool Told;
	public GameObject Made;
	public override bool HasBody() => true;
	public override GameObject Body() => Made = new GameObject( false, "refusing_body" );
	public override CircuitComponent Create( GameObject root )
	{
		if ( Told ) root.Tags.Add( CircuitExtensions.RefusedTag );
		return null;
	}
}
