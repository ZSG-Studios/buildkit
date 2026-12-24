// The primary click of the lines picture: the crooked bench is turned to match.
var tool = HeldTool() as AlignTool;
var crooked = scene.Children.Where( x => x.Name == "cafeteria_bench.vmdl" && x.Tags.Has( Mark ) )
	.OrderBy( x => x.WorldPosition.x ).First();
var why = tool.RunAction( me, new AlignActionRequest { Mode = AlignActionMode.AlignLines, Target = crooked, Eye = player.EyeTransform.Position,
	Constructs = tool.Constructs, MoveOntoLine = false } );
return why is null ? "ok" : "FAILED " + why;
