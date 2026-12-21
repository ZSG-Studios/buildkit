// One solo host invocation. The fitted Door's final motion is intercepted at its game adapter.
var scene = Game.ActiveScene;
var caller = Connection.Local;
var player = Player.FindLocalPlayer();
var state = CircuitSystem.State();
var undo = state.UndoTokens;
if ( !Game.IsEditor || !Game.IsPlaying || !Networking.IsHost || !scene.IsValid() ||
	scene.Name != "testing_scene" || caller is null || Connection.All.Count() != 1 ||
	!player.IsValid() || state.Stepping || undo.Count != 0 || undo.TrackedObjects != 0 || undo.DepartedCount != 0 )
	return "FAIL requires disposable solo Buildkit Play and empty Circuit undo";

var roots = new List<GameObject>();
var markers = new List<GameObject>();
var hooks = CircuitDoorApi.Host();
var allowed = hooks.Allowed;
var act = hooks.Act;
var wiresBefore = CircuitLimits.Wires( caller );
CircuitButton first = null, second = null;

GameObject Root( string name, Vector3 at )
{
	var root = new GameObject( false, "bk_gu_door_inputs_" + name );
	roots.Add( root );
	root.WorldPosition = at;
	Ownable.Set( root, caller );
	return root;
}

CircuitButton Button( string name, Vector3 position )
{
	var root = Root( name, position );
	var button = root.AddComponent<CircuitButton>();
	button.CatalogId = "input.button";
	button.Toggle = false;
	button.OnValue = 1;
	button.OffValue = 0;
	root.Enabled = true;
	button.RunEvaluate();
	return button;
}

CircuitDoorDevice Device( string name, Vector3 position )
{
	var root = Root( name, position );
	var door = root.AddComponent<CircuitDoorDevice>();
	door.Configure( "bare", 0, 0, 1 );
	root.Enabled = true;
	return door;
}

CircuitFadingDoor Fade( string name, Vector3 position )
{
	var root = Root( name, position );
	var prop = root.AddComponent<Prop>();
	prop.IsStatic = true;
	prop.Model = Model.Cube;
	root.AddComponent<BoxCollider>().Scale = prop.Model.Bounds.Size;
	var fade = root.AddComponent<CircuitFadingDoor>();
	fade.CatalogId = "control.fading_door";
	fade.Activation = CircuitDoorActivation.Hold;
	root.Enabled = true;
	return fade;
}

string Attach( CircuitButton button, CircuitComponent door, int combine, int group )
{
	var result = CircuitLimits.Link( new CircuitLinkRequest { Caller = caller, Source = button,
		Output = "Out", Target = door, Input = "Open", Combine = combine, Group = group } );
	if ( result.Ok && result.Object.IsValid() ) markers.Add( result.Object );
	return result.Ok && result.Object.IsValid() ? null : result.Reason ?? "missing undo marker";
}

bool High( CircuitComponent door ) => door.Input( "Open" )?.IsOn == true;
bool Passing( CircuitFadingDoor door, bool expected ) =>
	door.IsOpen == expected && door.Output( "IsOpen" )?.IsOn == expected &&
	door.GameObject.GetComponent<BoxCollider>( true )?.Enabled == !expected;

string Exercise()
{
	var origin = player.WorldPosition;
	first = Button( "button_a", origin + new Vector3( 24, 0, 48 ) );
	second = Button( "button_b", origin + new Vector3( 0, 24, 48 ) );
	var any = Device( "device_any", origin + new Vector3( 160, 0, 250 ) );
	var all = Device( "device_all", origin + new Vector3( 160, 100, 250 ) );
	var anyFade = Fade( "fade_any", origin + new Vector3( 0, 0, 250 ) );
	var allFade = Fade( "fade_all", origin + new Vector3( 0, 160, 250 ) );
	var actionsAny = 0;
	var actionsAll = 0;
	hooks.Allowed = ( root, actor, action ) => root == any.GameObject || root == all.GameObject
		? actor == caller && action == "open" : allowed?.Invoke( root, actor, action ) == true;
	hooks.Act = ( root, actor, action ) =>
	{
		if ( root != any.GameObject && root != all.GameObject ) return act?.Invoke( root, actor, action ) == true;
		if ( actor != caller || action != "open" ) return false;
		if ( root == any.GameObject ) actionsAny++;
		else actionsAll++;
		return true;
	};

	var targets = new CircuitComponent[] { any, all, anyFade, allFade };
	var modes = new[] { CircuitCombine.Any, CircuitCombine.All, CircuitCombine.Any, CircuitCombine.All };
	for ( var i = 0; i < targets.Length; i++ )
	{
		var door = targets[i];
		var group = 58100 + i * 2;
		var reason = Attach( first, door, CircuitCombine.Single, group );
		if ( reason is not null ) return $"FAIL first Button link to {door.GameObject.Name}: {reason}";
		var original = door.WireInto( "Open" );
		reason = Attach( second, door, modes[i], group + 1 );
		if ( reason is not null ) return $"FAIL second Button link to {door.GameObject.Name}: {reason}";
		if ( original is null || door.Wires.Count != 2 ||
			!door.Wires.Any( wire => wire.Source == first && wire.Input == "Open" && wire.Combine == modes[i] ) ||
			!door.Wires.Any( wire => wire.Source == second && wire.Input == "Open" && wire.Combine == modes[i] ) )
			return "FAIL two exact overlapping Button links were not retained";
	}

	var expectedAny = new[] { false, true, true, true, false, true, true, true, false };
	var expectedAll = new[] { false, false, true, false, false, false, true, false, false };
	var anyCalls = new[] { 0, 1, 1, 1, 1, 2, 2, 2, 2 };
	var allCalls = new[] { 0, 0, 1, 1, 1, 1, 2, 2, 2 };
	var buttons = new[] { first, second, first, second, second, first, second, first };
	for ( var i = 0; i < expectedAny.Length; i++ )
	{
		if ( i > 0 )
		{
			var down = i == 1 || i == 2 || i == 5 || i == 6;
			buttons[i - 1].PressFrom( caller, down );
			if ( buttons[i - 1].IsOn != down ) return $"FAIL host Button press or release refused at step {i}";
		}
		CircuitSystem.Step( 0 );
		if ( High( any ) != expectedAny[i] || High( all ) != expectedAll[i] ||
			High( anyFade ) != expectedAny[i] || High( allFade ) != expectedAll[i] )
			return $"FAIL combined Open delivery at step {i}";
		if ( actionsAny != anyCalls[i] || actionsAll != allCalls[i] )
			return $"FAIL fitted Door rising commands at step {i}: Any={actionsAny}, All={actionsAll}";
		if ( !Passing( anyFade, expectedAny[i] ) || !Passing( allFade, expectedAll[i] ) )
			return $"FAIL Fading Door IsOpen or collider at step {i}: Any={anyFade.IsOpen}, All={allFade.IsOpen}";
	}
	return "PASS 8 host links, 9 Button overlap/release states, fitted commands Any=2 All=2, both Fading Door colliders verified";
}

string result;
try { result = Exercise(); }
catch ( System.Exception error ) { result = "FAIL " + error.Message; }
finally
{
	hooks.Allowed = allowed;
	hooks.Act = act;
	if ( first.IsValid() ) first.PressFrom( caller, false );
	if ( second.IsValid() ) second.PressFrom( caller, false );
	foreach ( var root in roots )
		if ( root.IsValid() && !root.IsDestroyed ) root.DestroyImmediate();
	undo.Clear();
	CircuitSystem.Prune();
}
if ( roots.Any( root => root.IsValid() && !root.IsDestroyed ) || markers.Any( go => go.IsValid() && !go.IsDestroyed ) ||
	undo.Count != 0 || undo.TrackedObjects != 0 || CircuitLimits.Wires( caller ) != wiresBefore )
	return "FAIL scoped fixture cleanup: " + result;
return result + " CLEAN";
