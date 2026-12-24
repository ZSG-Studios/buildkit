foreach ( var go in scene.GetAllObjects( false ).Where( x => x.IsValid() && (x.Tags.Has( Mark ) || x.Name == "workshop_camera") && x.Root == x ).ToArray() )
	if ( go.IsValid() ) go.DestroyImmediate();
if ( (HeldTool() as AlignTool) is { } align ) align.Constructs.Clear();
if ( (HeldTool() as BlueprintTool) is { } blueprint ) blueprint.Clipboard.Clear();
return "ok";
