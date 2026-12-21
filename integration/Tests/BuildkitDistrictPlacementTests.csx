/// <summary>Host placement and edits must keep the authored district and the original mounting plane.</summary>
public static class BuildkitDistrictPlacementTests
{
	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( 4 );
		try
		{
			if ( CircuitHost.Hooks().Edit is null ) return "Circuit host edit hook unavailable";
			var suffixes = new[] { "", "_residential", "_commercial", "_underground" };
			for ( int district = 0; district < suffixes.Length; district++ )
			{
				var rotation = new Angles( 19, 32 + district * 48, 11 ).ToRotation();
				var origin = rig.Base + Vector3.Forward * (district * 128f);
				var mount = new Transform( origin, rotation );
				var screen = new Transform( origin + Vector3.Up * 128f, rotation );
				Change( rig, check, district, suffixes[district], mount );
				Resize( rig, check, district, suffixes[district], screen );
			}
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static GameObject Place( BuildkitRig rig, BuildkitCheck check, string id, int district, Transform mount, float scale )
	{
		var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
		{
			Caller = rig.Caller, Entry = id, District = district, Surface = mount, TvScale = scale
		} );
		var root = result.Object;
		if ( root.IsValid() ) rig.Track( new[] { root } );
		check.True( result.Ok && root.IsValid(), id + " district " + district + " spawn " + result.Reason );
		if ( !result.Ok || !root.IsValid() ) return null;
		Ownable.Set( root, rig.Caller );
		root.Enabled = true;
		return root;
	}

	static CircuitEditRequest Edit( BuildkitRig rig, CircuitComponent target, string id, float scale, string settings )
	{
		return new CircuitEditRequest
		{
			Caller = rig.Caller, Target = target, Entry = id, Scale = scale, Settings = settings,
			Hooks = new CircuitPlaceHooks { Apply = ( part, data ) => CircuitMotionConfiguration.Configure( part, data ) }
		};
	}

	static void Change( BuildkitRig rig, BuildkitCheck check, int district, string suffix, Transform mount )
	{
		var root = Place( rig, check, "input.constant", district, mount, 1f );
		if ( !root.IsValid() ) return;
		var part = root.GetComponent<CircuitConstant>();
		check.True( part.IsValid(), "placed Constant " + district );
		if ( !part.IsValid() ) return;
		var id = root.Id;
		var renderer = root.GetComponent<ModelRenderer>();
		Body( check, root, district, "constant" + suffix, mount, 1f );
		var apply = CircuitHost.Hooks().Edit;
		var settings = Edit( rig, part, "input.constant", 1f, "{\"Value\":43}" );
		check.Equal( null, apply( settings ), "same-mode settings " + district );
		check.True( part.IsValid() && root.GetComponent<CircuitConstant>() == part && part.Value == 43 &&
			part.Owner == rig.Caller && root.GetComponent<ModelRenderer>() == renderer, "same owned Constant updated " + district );
		Body( check, root, district, "constant" + suffix, mount, 1f );

		var change = Edit( rig, part, "input.keypad", 1f, "{}" );
		var preview = apply( change );
		check.Equal( "circuit.refuse.confirm_change", preview, "keypad confirmation " + district );
		if ( preview != "circuit.refuse.confirm_change" ) return;
		check.True( part.IsValid() && part.Value == 43 && !root.GetComponent<CircuitKeypad>().IsValid(),
			"review keeps the original component " + district );
		Body( check, root, district, "constant" + suffix, mount, 1f );
		change.Confirmed = true;
		var issue = apply( change );
		check.Equal( null, issue, "confirmed keypad conversion " + district );
		if ( issue is not null ) return;
		var pad = root.GetComponent<CircuitKeypad>();
		check.True( root.Id == id && pad.IsValid() && pad.Owner == rig.Caller && pad.CatalogId == "input.keypad",
			"conversion preserves root and owner " + district );
		Body( check, root, district, "keypad" + suffix, mount, 1f );
	}

	static void Resize( BuildkitRig rig, BuildkitCheck check, int district, string suffix, Transform mount )
	{
		var root = Place( rig, check, "display.monitor", district, mount, 0.5f );
		if ( !root.IsValid() ) return;
		var screen = root.GetComponent<CircuitMonitor>();
		check.True( screen.IsValid(), "placed monitor " + district );
		if ( !screen.IsValid() ) return;
		Body( check, root, district, "monitor" + suffix, mount, 0.5f );
		var resize = Edit( rig, screen, "display.monitor", 2f, "{}" );
		check.Equal( null, CircuitHost.Hooks().Edit( resize ), "resize in place " + district );
		check.True( screen.IsValid() && root.GetComponent<CircuitMonitor>() == screen && screen.Owner == rig.Caller,
			"resize keeps the owned screen " + district );
		Body( check, root, district, "monitor" + suffix, mount, 2f );
	}

	static void Body( BuildkitCheck check, GameObject root, int district, string slug, Transform mount, float scale )
	{
		var model = root.GetComponent<ModelRenderer>()?.Model;
		var box = root.GetComponent<BoxCollider>();
		check.True( model is not null && !model.IsError && box.IsValid(), slug + " loaded body and collider" );
		if ( model is null || model.IsError || !box.IsValid() ) return;
		check.Equal( "circuit/field/" + slug + ".vmdl", model.Name, slug + " actual asset" );
		check.Equal( district, CircuitDistrict.Read( root ), slug + " district readback" );
		check.Near( Vector3.One * scale, root.WorldScale, 0.001f, slug + " uniform scale" );
		check.Near( mount.Rotation.Forward, root.WorldRotation.Forward, 0.001f, slug + " outward" );
		check.Near( mount.Rotation.Up, root.WorldRotation.Up, 0.001f, slug + " roll" );
		var keypad = slug.StartsWith( "keypad" );
		var center = keypad ? new Vector3( 0.085f, 0, 0 ) : model.Bounds.Center;
		var size = keypad ? new Vector3( 1.81f, 7, 10 ) : model.Bounds.Size;
		check.Near( center, box.Center, 0.01f, slug + " local center" );
		check.Near( size, box.Scale, 0.01f, slug + " local dimensions" );
		var back = root.WorldTransform.PointToWorld( box.Center - Vector3.Forward * (box.Scale.x * 0.5f) );
		check.Near( 0f, Vector3.Dot( back - mount.Position, mount.Rotation.Forward ), 0.02f, slug + " rear contact" );
		check.Near( mount.Position + mount.Rotation.Forward * ((size.x * 0.5f - center.x) * scale),
			root.WorldPosition, 0.02f, slug + " mount pivot" );
	}
}
