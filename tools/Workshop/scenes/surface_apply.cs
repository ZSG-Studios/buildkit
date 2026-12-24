var tool = (HeldTool() as SurfaceTool);
if ( tool is null ) return "FAILED Surface is not out";
var look = new SurfaceSettings { Material = "materials/sbox/wall/wall_brick_b_blend_dirt.vmat", Tint = Color.White, Gloss = 1f };
var why = tool.Act( new SurfaceRequest { Caller = me, Target = scene.Children.First( x => x.Name == "workshop_target" ), Slot = -1, Settings = look, Surface = "" }, false );
return why is null ? "ok" : "FAILED " + why.Reason;
