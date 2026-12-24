// Circuit's own "door button" example with a light switch, a gate, a lamp and a screen added to its board.
// The Wire tool is out, so every wire shows.
Look( Vector3.Zero, new Vector3( 100, 0, 64 ) );
CircuitLimits.Reset();
if ( !CircuitExampleBuilder.Instance.TryBuild( me, "door_button" ) ) return "FAILED example: " + CircuitExampleBuilder.Instance.LastRefusal;
var made = CircuitExampleBuilder.Instance.Last.ToList();
foreach ( var go in made ) go.Tags.Add( Mark );
var board = made[0];
var turn = board.WorldRotation;
var front = turn.Forward;
Vector3 Spot( float right, float up ) => board.WorldPosition + front * 2f + turn.Left * right + turn.Up * up;
var door = made.Select( x => x.GetComponent<CircuitButton>() ).FirstOrDefault( x => x.IsValid() );
var light = Part( "input.button", "Light switch", Spot( -40, 4 ), front, board );
var gate = Part( "gate.or", "Either switch", Spot( -20, -14 ), front, board );
var lamp = Part( "display.lamp", "Hall light", Spot( 24, 14 ), front, board );
var screen = Part( "display.text_screen", "Lights on", Spot( 38, -10 ), front, board );
Wire( light, "Out", gate, "A" );
Wire( door, "Out", gate, "B" );
Wire( gate, "Out", lamp, "On" );
// A constant gives the screen words to show.
var words = Part( "input.constant", "Sign text", Spot( -40, -16 ), front, board );
if ( words is CircuitConstant constant ) constant.Message = "HALL LIGHT ON";
Wire( words, "Text", screen, "Text" );
if ( light is CircuitButton toggle ) { toggle.Toggle = true; toggle.Push( true ); }
Box( "room_wall", new Vector3( board.WorldPosition.x + 14, 0, 70 ), new Vector3( 6, 420, 140 ), new Color( 0.62f, 0.66f, 0.68f ) );
// Further back and aimed right of the board, so the tool in hand covers wall and not the screen.
Look( new Vector3( -65, -70, 0 ), new Vector3( 100, -84, 50 ) );
return Done();
