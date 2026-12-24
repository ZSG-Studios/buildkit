// Puts the copy and the area box away and stands the player where the picture is taken from.
if ( (HeldTool() as BlueprintTool) is { } tool ) { tool.Clipboard.Clear(); tool.AreaSelect = false; }
Look( new Vector3( __FROM__ ), new Vector3( __AT__ ) );
return "ok";
