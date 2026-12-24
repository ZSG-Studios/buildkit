// One of Sign's gallery sets: __SET__ is fonts, effects, live, shop or menu. Every screen is placed by the tool itself.
// The script engine has no params and no default values, so every call here passes every argument.
var tool = HeldTool() as SignTool;
if ( tool is null ) return "FAILED Sign is not out";
var set = "__SET__";
// build first, hang a moment later: the tool traces to the wall from the player's eye, so both must be in place.
var build = "__STEP__" == "build";
var white = "materials/default/white.vmat";
// style: any of bold italic shadow left right rainbow pulse scroll, or ""
SignLine Line( string text, float size, string color, string font, string style, string outline )
{
	var line = new SignLine();
	line.Text = text;
	line.Size = size;
	line.Color = Color.Parse( color ) ?? Color.White;
	line.Font = font;
	line.Bold = style.Contains( "bold" );
	line.Italic = style.Contains( "italic" );
	line.Shadow = style.Contains( "shadow" );
	line.Align = style.Contains( "left" ) ? SignAlign.Left : style.Contains( "right" ) ? SignAlign.Right : SignAlign.Center;
	line.Effect = style.Contains( "rainbow" ) ? SignEffect.Rainbow : style.Contains( "pulse" ) ? SignEffect.Pulse : style.Contains( "scroll" ) ? SignEffect.Scroll : SignEffect.None;
	line.Outline = true;
	line.OutlineColor = Color.Parse( outline ) ?? Color.Black;
	return line;
}
GameObject wall = null;
SignDesign Design( string back, string border, SignLine[] lines )
{
	var design = new SignDesign { Background = true, BackgroundColor = Color.Parse( back ) ?? Color.Black, Opacity = 1f, Padding = 4f, Border = 1f, BorderColor = Color.Parse( border ) ?? Color.White };
	design.Lines.AddRange( lines );
	return design;
}
void Hang( float y, float z, SignDesign design )
{
	var made = tool.ActPlace( new SignRequest { Caller = me, Target = wall, Position = new Vector3( 196, y, z ), Normal = Vector3.Backward, ViewForward = Vector3.Forward, Design = design.Write() } );
	if ( !made.Ok() || !made.Screen.IsValid() ) { problems.Add( "sign: " + made.Reason ); return; }
	made.Screen.Tags.Add( Mark );
}
var dark = "#101418";

if ( build )
{
	if ( set == "menu" ) Box( "sign_wall", new Vector3( 200, 108, 65 ), new Vector3( 8, 170, 130 ), new Color( 0.28f, 0.34f, 0.4f ), white );
	else Box( "sign_wall", new Vector3( 200, 0, 66 ), new Vector3( 8, 290, 160 ), new Color( 0.28f, 0.34f, 0.4f ), white );
	if ( set == "shop" )
	{
		Box( "shop_step", new Vector3( 180, 0, 3 ), new Vector3( 32, 290, 6 ), new Color( 0.45f, 0.42f, 0.38f ), white );
		Stand( "models/citizen_props/crate01.vmdl", 176, -112, 8, 6 );
		Stand( "models/citizen_props/crate01.vmdl", 176, 112, -8, 6 );
	}
	// No text on the tool, so it draws no preview of its own screen.
	tool.Store( new SignDesign() );
	Look( Vector3.Zero, new Vector3( 196, 0, 64 ) );
	return Done();
}
wall = scene.GetAllObjects( true ).FirstOrDefault( x => x.Name == "sign_wall" );

if ( set == "menu" )
{
	// The wall stands left of the aim, so the signs stay clear of the menu.
	var cafe = Design( "#3b1f14", "#ffc857", new SignLine[] {
		Line( "HARBOUR CAFE", 11, "#ffd166", "Poppins", "bold", dark ),
		Line( "Fresh coffee", 7, "#fff4dc", "Poppins", "", dark ) } );
	Hang( 84, 92, cafe );
	Hang( 84, 44, Design( "#0d2b33", "#5ce1e6", new SignLine[] {
		Line( "OPEN", 13, "#7dffb2", "Poppins", "bold", dark ),
		Line( "8:00 to 20:00", 6, "#ffffff", "Poppins", "", dark ) } ) );
	tool.Store( cafe );
	return Done();
}

if ( set == "fonts" )
{
	Hang( 62, 96, Design( "#14213d", "#fca311", new SignLine[] {
		Line( "Poppins", 12, "#fca311", "Poppins", "bold", dark ),
		Line( "Bold, centred", 6, "#ffffff", "Poppins", "bold", dark ) } ) );
	Hang( -62, 96, Design( "#1b4332", "#95d5b2", new SignLine[] {
		Line( "Inter", 12, "#d8f3dc", "Inter", "italic", dark ),
		Line( "Italic", 6, "#ffffff", "Inter", "italic", dark ) } ) );
	Hang( 62, 38, Design( "#3d0e1e", "#ff8fa3", new SignLine[] {
		Line( "Roboto", 12, "#ffccd5", "Roboto", "shadow left", dark ),
		Line( "Shadow, aligned left", 6, "#ffffff", "Roboto", "shadow left", dark ) } ) );
	Hang( -62, 38, Design( "#10002b", "#c77dff", new SignLine[] {
		Line( "Roboto Mono", 10, "#e0aaff", "Roboto Mono", "right", "#7b2cbf" ),
		Line( "Outline, aligned right", 5, "#ffffff", "Roboto Mono", "right", dark ) } ) );
}
if ( set == "effects" )
{
	Hang( 0, 100, Design( "#111111", "#ffffff", new SignLine[] {
		Line( "RAINBOW", 18, "#ffffff", "Poppins", "bold rainbow", dark ) } ) );
	Hang( 64, 40, Design( "#2b1238", "#ff7ad9", new SignLine[] {
		Line( "PULSE", 14, "#ff9de2", "Poppins", "bold pulse", dark ),
		Line( "A line that beats", 6, "#ffffff", "Poppins", "", dark ) } ) );
	Hang( -64, 40, Design( "#0d2b33", "#5ce1e6", new SignLine[] {
		Line( "SCROLL", 14, "#7dffb2", "Poppins", "bold", dark ),
		Line( "News scrolls by", 6, "#ffffff", "Poppins", "scroll", dark ) } ) );
}
if ( set == "live" )
{
	Hang( 0, 68, Design( "#101a2c", "#4cc9f0", new SignLine[] {
		Line( "LIVE VALUES", 13, "#4cc9f0", "Poppins", "bold", dark ),
		Line( "Players online: {players} / {maxplayers}", 8, "#ffffff", "Poppins", "", dark ),
		Line( "Time: {time}", 8, "#ffffff", "Poppins", "", dark ),
		Line( "This screen belongs to {owner}", 8, "#ffd166", "Poppins", "", dark ) } ) );
}
if ( set == "shop" )
{
	Hang( 0, 100, Design( "#3b1f14", "#ffc857", new SignLine[] {
		Line( "HARBOUR CAFE", 14, "#ffd166", "Poppins", "bold", "#7a2e0e" ),
		Line( "Coffee and fresh bread", 6, "#fff4dc", "Poppins", "", dark ) } ) );
	Hang( 52, 48, Design( "#0d2b33", "#5ce1e6", new SignLine[] {
		Line( "OPEN", 15, "#7dffb2", "Poppins", "bold", dark ),
		Line( "8:00 to 20:00", 7, "#ffffff", "Poppins", "", dark ) } ) );
	Hang( -50, 52, Design( "#2b1238", "#ff7ad9", new SignLine[] {
		Line( "TODAY", 9, "#ff9de2", "Poppins", "bold", dark ),
		Line( "Apple pie", 8, "#ffffff", "Poppins", "", dark ),
		Line( "Hot soup", 8, "#ffffff", "Poppins", "", dark ) } ) );
}
// The player steps back behind the camera, out of the picture.
Look( new Vector3( -160, 0, 0 ), new Vector3( -400, 0, 100 ) );
Camera( new Vector3( -5, 0, 68 ), new Vector3( 196, 0, 66 ), 66 );
return Done();
