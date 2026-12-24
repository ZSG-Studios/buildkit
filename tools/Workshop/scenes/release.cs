foreach ( var old in scene.Children.Where( x => x.Name == "workshop_press" || x.Name == "workshop_pressed" ).ToArray() ) old.DestroyImmediate();
return "ok";
