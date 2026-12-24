/// <summary>
/// What the Use prompt says on Circuit's pressable parts. Sandbox draws the prompt under the
/// crosshair with whatever key or controller button the player has bound to Use.
/// </summary>
public static class CircuitInteract
{
	public static IPressable.Tooltip Button( CircuitButton button )
		=> Prompt( !button.Toggle ? "#circuit.use.press" : button.IsOn ? "#circuit.use.turn_off" : "#circuit.use.turn_on", "touch_app" );

	/// <summary>
	/// The prompt for keypad key <paramref name="key"/> (-1 between keys). Set and clear are greyed
	/// out for anyone but the owner, who alone can use them.
	/// </summary>
	public static IPressable.Tooltip Keypad( int key, bool owner )
	{
		if ( key < 0 || key > 13 ) return Prompt( "#circuit.use.aim_key", "dialpad", false );
		if ( key < 10 ) return Prompt( key.ToString(), "dialpad" );
		if ( key == 10 ) return Prompt( "#circuit.use.delete_digit", "backspace" );
		if ( key == 11 ) return Prompt( "#circuit.use.enter", "check" );
		return Prompt( key == 12 ? "#circuit.keypad.set" : "#circuit.keypad.clear", "key", owner );
	}

	/// <summary>
	/// The prompt for a door fitting from what <see cref="CircuitDoorDevice.Aim"/> found, or null when
	/// the aim misses the fitting.
	/// </summary>
	public static IPressable.Tooltip? Door( int aim, bool owner )
	{
		if ( aim == -2 ) return null;
		if ( aim == -3 ) return Prompt( "#circuit.use.reader", "contactless" );
		if ( aim == -1 ) return Prompt( "#circuit.use.handle", "door_front" );
		return Keypad( aim, owner );
	}

	/// <summary>
	/// Whether <paramref name="pawn"/> can see <paramref name="part"/>: nothing solid between their
	/// eyes and its middle, or their aim lands on it. The host asks, so a modified client can't press
	/// a button through a wall.
	/// </summary>
	public static bool InSight( GameObject pawn, CircuitComponent part )
	{
		var player = pawn.GetComponent<Player>();
		var eye = player.IsValid() ? player.EyeTransform.Position : pawn.WorldPosition + Vector3.Up * 64f;
		var scene = part.Scene;
		var middle = scene.Trace.Ray( eye, part.WorldPosition ).IgnoreGameObjectHierarchy( pawn )
			.IgnoreGameObjectHierarchy( part.GameObject ).Run();
		// A part lying on the floor may have its middle in the surface under it.
		if ( !middle.Hit || middle.HitPosition.Distance( part.WorldPosition ) <= 4f ) return true;
		if ( !player.IsValid() ) return false;

		var aim = scene.Trace.Ray( eye, eye + player.EyeTransform.Rotation.Forward * 200f ).IgnoreGameObjectHierarchy( pawn ).Run();
		return aim.Hit && aim.GameObject.IsValid() && aim.GameObject.GetComponentInParent<CircuitComponent>() == part;
	}

	static IPressable.Tooltip Prompt( string title, string icon, bool enabled = true )
		=> new IPressable.Tooltip( title, icon, "", enabled );
}
