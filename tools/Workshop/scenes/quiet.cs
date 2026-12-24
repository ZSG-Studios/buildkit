// The start-up key hints would sit over the pictures. This empties their queue, not the player's setting.
foreach ( var hint in new[] { "openspawnmenu", "openinspectmenu", "openpausemenu", "togglephotomode" } ) scene.GetSystem<Hints>().Cancel( hint );
return "ok";
