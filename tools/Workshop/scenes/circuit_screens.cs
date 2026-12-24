// A control wall: a chip feeds a gauge, a progress bar, a graph and a console with a moving reading.
var wall = Box( "wall", new Vector3( 200, 0, 70 ), new Vector3( 8, 420, 140 ), new Color( 0.12f, 0.15f, 0.22f ) );
Vector3 At( float y, float z ) => new Vector3( 196, y, z );
var chip = Chip( "Pump", "@name Pump\n@outputs Level Line:string Write\n@persist Count\n\ninterval(100)\nCount = Count + 1\nLevel = 55 + 35 * sin(curtime() * 140)\nWrite = Count % 8 < 2\nif (Count % 32 < 16) { Line = \"Pump running\" } else { Line = \"Pressure steady\" }\n", At( 0, 27 ), Vector3.Backward, wall );
var gauge = Part( "display.gauge", "Pressure", At( 27, 80 ), Vector3.Backward, wall );
var graph = Part( "display.graph", "Trend", At( -27, 80 ), Vector3.Backward, wall );
var progress = Part( "display.progress", "Tank", At( 27, 48 ), Vector3.Backward, wall );
var console = Part( "display.console_screen", "Log", At( -27, 48 ), Vector3.Backward, wall );
foreach ( var screen in new[] { gauge, graph, progress } ) Wire( chip, "Level", screen, "Value" );
Wire( chip, "Line", console, "Text" );
Wire( chip, "Write", console, "Write" );
Look( new Vector3( -200, 0, 0 ), At( 0, 60 ) );
Camera( new Vector3( 70, 8, 68 ), At( 0, 62 ), 62 );
return Done();
