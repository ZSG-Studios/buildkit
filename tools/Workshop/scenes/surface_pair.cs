// Two of one prop side by side: the left one as it comes, the right one after the Surface tool.
var tool = HeldTool() as SurfaceTool;
if ( tool is null ) return "FAILED Surface is not out";
var path = "__MODEL__";
var model = Model.Load( path );
if ( model is null || model.IsError ) return "FAILED missing model " + path;
var size = model.Bounds.Size;
var wide = MathF.Max( size.x, size.y );
var gap = wide * 1.3f;
var left = Stand( path, 240, gap / 2, __YAW__ );
var right = Stand( path, 240, -gap / 2, __YAW__ );

string Put( GameObject target, SurfaceSettings look )
{
	var why = tool.Act( new SurfaceRequest { Caller = me, Target = target, Slot = -1, Settings = look, Surface = "" }, false );
	return why is null ? null : why.Reason.ToString();
}
var before = __BEFORE__;
if ( before is not null && Put( left, before ) is { } first ) return "FAILED left: " + first;
if ( Put( right, __AFTER__ ) is { } second ) return "FAILED right: " + second;

// Aimed away: the tool previews its current look on whatever it points at, and that would cover the applied one.
Look( Vector3.Zero, new Vector3( -100, 0, 200 ) );
var half = (gap + wide) / 2;
var distance = MathF.Max( half * 1.12f / 0.466f, size.z * 2.4f );
var middle = new Vector3( 240, 0, size.z * 0.45f );
Camera( middle + new Vector3( -distance, 0, distance * 0.32f ), middle, 50 );
return Done();
