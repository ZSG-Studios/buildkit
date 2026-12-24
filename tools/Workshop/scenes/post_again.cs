// Back to the original, ready to copy its area once more.
if ( (HeldTool() as BlueprintTool) is { } tool ) tool.AreaSelect = true;
Look( Vector3.Zero, new Vector3( 190, 75, 6 ) );
return "ok";
