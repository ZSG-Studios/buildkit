// Two chairs at one table. The second starts in the first one's place and is mirrored across the divider.
var chair = "models/sbox/home/wooden_chair/wooden_chair.vmdl";
var divider = Box( "divider", new Vector3( 190, 0, 22 ), new Vector3( 70, 2, 44 ), new Color( 0.35f, 0.6f, 0.8f ) );
Stand( chair, 185, 50, 60 );
var second = Stand( chair, 185, 50, 60 );
Look( Vector3.Zero, new Vector3( 190, -20, 25 ) );
var tool = (HeldTool() as AlignTool);
if ( tool is null ) return "FAILED Align is not out";
tool.Constructs.Clear();
tool.PickMode = AlignPickMode.PlaneHitNormal;
tool.Action = AlignActionMode.Mirror;
tool.SourceSlot = tool.TargetSlot = 0;
var at = new Transform( new Vector3( 190, 1, 34 ), Rotation.LookAt( Vector3.Left ) );
var why = tool.RunPick( me, tool.PickMode, divider, divider.WorldTransform.ToLocal( at ) );
if ( why is not null ) problems.Add( why );
why = tool.RunAction( me, new AlignActionRequest { Mode = AlignActionMode.Mirror, Target = second, Eye = player.EyeTransform.Position, Constructs = tool.Constructs } );
if ( why is not null ) problems.Add( why );
return Done();
