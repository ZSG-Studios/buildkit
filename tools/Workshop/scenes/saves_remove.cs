// Only what saves.cs made. A folder that holds anything else stays.
var library = new BlueprintLibrary();
if ( !library.Folders().Contains( "Town builds" ) ) return "ok";
var names = new[] { "Guard post", "Guard post with light", "Harbour guard post" };
var held = (HeldTool() as BlueprintTool)?.CopyText;
foreach ( var name in names ) if ( library.Exists( "Town builds", name ) && library.Load( "Town builds", name ) == held ) library.Delete( "Town builds", name );
return library.DeleteFolder( "Town builds" ) is { } why ? "FAILED Town builds was not removed: " + why : "ok";
