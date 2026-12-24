var tool = (HeldTool() as AlignTool);
var loose = scene.Children.First( x => x.Name == "workshop_loose" );
var why = tool.RunAction( me, new AlignActionRequest { Mode = AlignActionMode.MoveToPoint, Target = loose, Eye = player.EyeTransform.Position, Constructs = tool.Constructs } );
return why is null ? "ok" : "FAILED " + why;
