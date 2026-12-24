// A small shop front with three signs. The crate stands between the two lower ones and covers neither.
var wall = Box( "shop_front", new Vector3( 200, 0, 60 ), new Vector3( 8, 240, 120 ), new Color( 0.28f, 0.34f, 0.4f ) );
Box( "shop_step", new Vector3( 180, 0, 3 ), new Vector3( 32, 240, 6 ), new Color( 0.45f, 0.42f, 0.38f ) );
Stand( "models/citizen_props/crate01.vmdl", 176, 1, 8, 6 );
var tool = (HeldTool() as SignTool);
if ( tool is null ) return "FAILED Sign is not out";
Look( Vector3.Zero, new Vector3( 196, 0, 64 ) );
SignLine Line( string text, float size, string color, string outline, bool bold = false, SignEffect effect = SignEffect.None ) => new()
{
	Text = text, Size = size, Color = Color.Parse( color ) ?? Color.White, Outline = true, OutlineColor = Color.Parse( outline ) ?? Color.Black, Bold = bold, Effect = effect
};
void Hang( float y, float z, string back, string border, SignLine[] lines )
{
	var design = new SignDesign { Background = true, BackgroundColor = Color.Parse( back ) ?? Color.Black, Opacity = 1f, Padding = 4f, Border = 1f, BorderColor = Color.Parse( border ) ?? Color.White };
	design.Lines.AddRange( lines );
	var made = tool.ActPlace( new SignRequest { Caller = me, Target = wall, Position = new Vector3( 196, y, z ), Normal = Vector3.Backward, ViewForward = Vector3.Forward, Design = design.Write() } );
	if ( !made.Ok() || !made.Screen.IsValid() ) { problems.Add( "sign: " + made.Reason ); return; }
	made.Screen.Tags.Add( Mark );
}
Hang( 0, 94, "#3b1f14", "#ffc857", new[] { Line( "HARBOUR CAFE", 14, "#ffd166", "#7a2e0e", true ), Line( "Coffee and fresh bread", 6, "#fff4dc", "#3b1f14" ) } );
Hang( 66, 46, "#0d2b33", "#5ce1e6", new[] { Line( "OPEN", 15, "#7dffb2", "#06402b", true ), Line( "8:00 to 20:00", 7, "#ffffff", "#0d2b33" ) } );
Hang( -58, 52, "#2b1238", "#ff7ad9", new[] { Line( "TODAY", 9, "#ff9de2", "#4a0f3a", true ), Line( "Apple pie", 8, "#ffffff", "#2b1238" ), Line( "Hot soup", 8, "#ffffff", "#2b1238" ) } );
// Aimed away from the wall: the tool draws a preview of its own sign wherever it points.
Look( Vector3.Zero, new Vector3( -100, 0, 200 ) );
Camera( new Vector3( -5, 24, 66 ), new Vector3( 196, 0, 60 ), 66 );
return Done();
