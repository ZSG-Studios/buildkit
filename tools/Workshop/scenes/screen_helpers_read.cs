// For Test-CameraScreens.ps1, on the host and in the joined game: helpers = the Wire tool draws its helpers in this
// player's world. hidden = every feed camera leaves them out. pixels = the Pixels screen is drawn, and not as a helper.
var scene = Game.ActiveScene;
var tool = Player.FindLocalPlayer()?.GetComponent<PlayerInventory>()?.GetWeapon<Toolgun>()?.GetCurrentMode();
var frame = CircuitDebugView.Last();
var helpers = tool is CircuitWireTool && frame.Lines.Count + frame.Spheres.Count > 0;
var lenses = scene.GetAllObjects( false ).Where( x => x.IsValid() && x.Name == "circuit_feed_lens" ).Select( x => x.GetComponent<CameraComponent>( true ) ).ToArray();
var hidden = lenses.Length > 0 && lenses.All( x => x.IsValid() && x.RenderExcludeTags.Has( "debugoverlay" ) && x.RenderExcludeTags.Has( "viewmodel" ) );
var pixels = scene.GetAllComponents<CircuitDigitalScreen>().FirstOrDefault( x => x.GameObject.Tags.Has( "workshop_picture" ) );
// A script may not read a scene object's tags. Drawn as a helper, the pixels would be missing in the saved picture: look there.
var drawn = pixels.IsValid() && pixels.Planes.Count == 2 && pixels.Planes.All( x => x.IsValid() );
var picture = scene.GetAllComponents<Sandbox.WorldPanel>().Any( x => x.GameObject.Name == "circuit_monitor_surface" && x.GetPanel()?.Style.Opacity == 1f );
return $"helpers={helpers} hidden={hidden} pixels={drawn} picture={picture}";
