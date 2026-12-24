var tool = (HeldTool() as BlueprintTool);
if ( tool?.CopyText is not { } text ) return "FAILED nothing is held";
var library = new BlueprintLibrary();
if ( library.Folders().Contains( "Town builds" ) ) return "FAILED the library already has a folder called Town builds";
foreach ( var name in new[] { "Guard post", "Guard post with light", "Harbour guard post" } )
	if ( library.Save( "Town builds", name, text ) is { } why ) problems.Add( why );
return Done();
