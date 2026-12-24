var car = scene.Children.First( x => x.Name == "workshop_car" ).WorldPosition;
Camera( car + new Vector3( 70, -112, 78 ), car + new Vector3( 0, 0, 8 ), 56 );
return "ok";
