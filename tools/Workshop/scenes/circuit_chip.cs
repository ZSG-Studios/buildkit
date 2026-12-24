// The Hologram Spinner running on a board, with the Chip tool out showing the same program.
var wall = Box( "wall", new Vector3( 114, 0, 70 ), new Vector3( 6, 420, 140 ), new Color( 0.62f, 0.66f, 0.68f ) );
Chip( "Spinner", CircuitChipSamples.Spinner, new Vector3( 111, 0, 34 ), Vector3.Backward, wall );
var tool = HeldTool() as CircuitChipTool;
if ( tool is null ) return "FAILED the Chip tool is not out";
tool.Source = CircuitChipSamples.Spinner;
tool.SavedSource = CircuitChipSamples.Spinner;
Look( new Vector3( 20, -42, 0 ), new Vector3( 111, -46, 52 ) );
return Done();
