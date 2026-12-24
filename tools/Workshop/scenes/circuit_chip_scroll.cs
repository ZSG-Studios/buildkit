// Scrolls the open menu so the chip's program starts near the top of the panel.
var holder = scene.GetAllObjects( false ).FirstOrDefault( x => x.Name == "workshop_menu" );
var source = holder?.GetComponent<ScreenPanel>().GetPanel().Descendants.FirstOrDefault( x => x.HasClass( "source" ) && x is Sandbox.UI.TextEntry );
if ( source is null ) return "FAILED no program box in the menu";
for ( var box = source.Parent; box is not null; box = box.Parent )
{
	if ( box.ScrollSize.y <= 1 ) continue;
	var down = source.Box.Rect.Top - box.Box.Rect.Top - 60;
	box.ScrollOffset = new Vector2( box.ScrollOffset.x, MathF.Max( 0, MathF.Min( box.ScrollSize.y, box.ScrollOffset.y + down ) ) );
	return "ok";
}
return "FAILED nothing to scroll";
