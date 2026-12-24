var car = scene.Children.First( x => x.Name == "workshop_car" ).WorldPosition;
Camera( car + new Vector3( 105, -95, 80 ), car + new Vector3( 2, 0, 8 ), 50 );
return "ok";
