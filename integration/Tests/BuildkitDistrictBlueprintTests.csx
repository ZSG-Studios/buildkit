/// <summary>Keep each emitter's district and sound through a direct paste and a fresh upload.</summary>
public static class BuildkitDistrictBlueprintTests
{
	const string Entry = "display.sound_emitter";
	static readonly string[] Sounds = new string[]
	{
		"sounds/ui/ui.undo.sound", "sounds/ui/ui.spawn.sound",
		"sounds/flashlight/flashlight-on.sound", "sounds/vehicles/buggy/horn.sound"
	};
	static readonly string[] Suffixes = new[] { "", "_residential", "_commercial", "_underground" };

	public static string Run()
	{
		var check = new BuildkitCheck();
		var rig = new BuildkitRig( -3 );
		var originals = new List<CircuitSoundEmitter>();
		var poses = new List<Transform>();
		try
		{
			for ( var district = 0; district < 4; district++ )
			{
				var surface = new Transform( rig.Base + new Vector3( 0, district * 48 - 72, 0 ), Rotation.FromYaw( 30 ) );
				var result = CircuitSpawner.Spawn( new CircuitSpawnRequest
				{
					Caller = rig.Caller, Entry = Entry, District = district, Surface = surface
				} );
				var root = result.Object;
				if ( root.IsValid() ) rig.Track( new[] { root } );
				if ( !result.Ok || !root.IsValid() ) return "district " + district + " placement failed " + result.Reason;
				root.Name = "bk_district_" + district;
				Ownable.Set( root, rig.Caller );
				var emitter = root.GetComponent<CircuitSoundEmitter>( true );
				if ( !emitter.IsValid() ) return "missing source emitter " + district;
				var selection = CircuitSounds.Index( Sounds[district] );
				if ( selection < 0 ) return "district sound missing from picker " + Sounds[district];
				emitter.Sound = CircuitSounds.Path( selection );
				root.Enabled = true;
				originals.Add( emitter );
				poses.Add( root.WorldTransform );
				CheckPart( check, emitter, district, rig.Caller, "placed" );
			}

			var text = rig.CopyArea( Vector3.Zero, 256f, false );
			if ( text is null || rig.LastCount != 4 ) return "expected four district roots " + rig.LastReason;
			CheckPaste( check, rig, originals, poses, 400f, "direct" );
			if ( BlueprintHost.Hooks().Clear( rig.Caller ).Refused ) return "district clipboard clear refused";
			var refusal = rig.Upload( text, BlueprintPolicy.Current().ChunkChars );
			if ( refusal is not null ) return "district upload refused " + refusal;
			CheckPaste( check, rig, originals, poses, 800f, "reloaded" );
		}
		finally { rig.Clean(); }
		return check.Result();
	}

	static void CheckPaste( BuildkitCheck check, BuildkitRig rig, List<CircuitSoundEmitter> originals,
		List<Transform> poses, float height, string stage )
	{
		var roots = rig.Paste( Vector3.Up * height );
		rig.Track( roots );
		check.True( roots.Count == 4, stage + " restores four emitters " + rig.LastReason );
		for ( var district = 0; district < 4; district++ )
		{
			var label = stage + " district " + district;
			var copy = BuildkitRig.CircuitOn( roots, "bk_district_" + district ) as CircuitSoundEmitter;
			var independent = copy.IsValid() && !originals.Contains( copy ) && !originals.Any( item => item.GameObject == copy.GameObject );
			check.True( independent, label + " has a new emitter" );
			if ( !independent ) continue;
			CheckPart( check, copy, district, rig.Caller, stage );
			check.Near( poses[district].Scale, copy.GameObject.WorldScale, 0.001f, label + " scale" );
			check.Near( poses[district].Rotation.Forward, copy.GameObject.WorldRotation.Forward, 0.001f, label + " direction" );
			copy.Sound = "sounds/ui/ui.select.sound";
			check.Equal( "sounds/ui/ui.select.sound", copy.Sound, label + " local sound edit" );
		}

		for ( var district = 0; district < 4; district++ )
		{
			var source = originals[district];
			var label = stage + " original " + district;
			check.True( source.IsValid() && !source.GameObject.IsDestroyed, label + " survives" );
			if ( !source.IsValid() || source.GameObject.IsDestroyed ) continue;
			CheckPart( check, source, district, rig.Caller, stage + " original" );
			check.Near( poses[district].Position, source.GameObject.WorldPosition, 0.001f, label + " position" );
			check.Near( poses[district].Scale, source.GameObject.WorldScale, 0.001f, label + " scale" );
			check.Near( poses[district].Rotation.Forward, source.GameObject.WorldRotation.Forward, 0.001f, label + " direction" );
		}
	}

	static void CheckPart( BuildkitCheck check, CircuitSoundEmitter part, int district, Connection owner, string stage )
	{
		var label = stage + " district " + district;
		var root = part.GameObject;
		var renderer = root.GetComponent<ModelRenderer>();
		var model = renderer.IsValid() ? renderer.Model : null;
		check.True( part.Active && part.Owner == owner && part.CatalogId == Entry, label + " owned active emitter" );
		check.True( model is not null && !model.IsError && renderer.Enabled &&
			model.Name == "circuit/field/sound_emitter" + Suffixes[district] + ".vmdl", label + " exact housing" );
		check.Equal( district, CircuitDistrict.Read( root ), label + " district readback" );
		check.Equal( Sounds[district], part.Sound, label + " retained sound path" );
		check.Equal( 0, part.Played, label + " silent without Play" );
	}
}
