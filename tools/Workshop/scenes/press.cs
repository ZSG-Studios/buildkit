// Works the attack key as the player would. The token is renamed once the key has gone down.
foreach ( var old in scene.Children.Where( x => x.Name == "workshop_press" || x.Name == "workshop_pressed" ).ToArray() ) old.DestroyImmediate();
var token = new GameObject( true, "workshop_press" );
var began = Time.NowDouble;
var over = false;
Action step = () =>
{
	if ( over ) return;
	if ( !token.IsValid() ) { over = true; Input.SetAction( "__KEY__", false ); return; }
	var time = Time.NowDouble - began;
	var down = time > 0.5 && (__HOLD__ || time < 0.65);
	if ( down ) token.Name = "workshop_pressed";
	Input.SetAction( "__KEY__", down );
};
scene.AddHook( GameObjectSystem.Stage.StartFixedUpdate, 5, step, "Workshop", "Works the tool" );
scene.AddHook( GameObjectSystem.Stage.StartUpdate, 5, step, "Workshop", "Works the tool" );
return "ok";
