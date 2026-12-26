/// <summary>
/// Local help: the guide key. Nothing is shown until it is pressed; then the guide opens on whatever
/// Circuit part is aimed at. An ordinary local component, like the look panels: a GameObjectSystem in
/// a script cannot be constructed and stops every scene from loading. It only reads the world and the tool.
/// </summary>
public sealed class CircuitHelpDriver : Component
{
	public const string ObjectName = "circuit_help_driver";

	/// <summary>The scene's driver, made if there isn't one. Local, unsaved and unnetworked.</summary>
	public static CircuitHelpDriver Ensure( Scene scene )
	{
		if ( scene is null ) return null;

		var existing = scene.GetAll<CircuitHelpDriver>().FirstOrDefault();
		if ( existing.IsValid() ) return existing;

		var go = new GameObject( true, ObjectName );
		go.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
		go.NetworkMode = NetworkMode.Never;
		return go.AddComponent<CircuitHelpDriver>();
	}

	/// <summary>How far away a part can be and still be the one asked about.</summary>
	public const float Reach = 320f;

	protected override void OnUpdate()
	{
		if ( Scene != Game.ActiveScene || !Scene.Camera.IsValid() || Game.IsMainMenuVisible ) return;
		// No typing check: while chat, a sheet's entry or a search box has the keyboard, the engine never
		// hands the press to the game, so Pressed stays false.
		var player = Player.FindLocalPlayer();
		if ( !player.IsValid() || CircuitHelpKey.Current().Length == 0 || !Input.Keyboard.Pressed( CircuitHelpKey.Current() ) ) return;

		var guide = CircuitHelpPanel.Current();
		if ( guide is { TypingSearch: true } or { Capturing: true } ) return;
		if ( guide is not null )
		{
			guide.Close();
			return;
		}

		var part = Aimed( player, out var port );
		CircuitHelpPanel.OpenAt( part, port );
	}

	// The Wire tool's own pick first, as it knows the port; else what the eyes or the open cursor are on, whatever is held.
	static CircuitComponent Aimed( Player player, out CircuitPort port )
	{
		port = null;
		var gun = player.GetComponent<PlayerInventory>()?.ActiveWeapon as Toolgun;
		if ( gun.IsValid() && gun.Active && gun.GetCurrentMode() is CircuitWireTool wire && wire.Focused.IsValid() )
		{
			port = wire.AimedPort;
			return wire.Focused;
		}

		var ray = InspectCursor.IsOpen ? InspectCursor.Ray : player.EyeTransform.ForwardRay;
		var trace = CircuitAim.Run( player.Scene.Trace.Ray( ray, Reach ).IgnoreGameObjectHierarchy( player.GameObject ) );
		return trace.Hit && trace.GameObject.IsValid() ? trace.GameObject.GetComponentInParent<CircuitComponent>() : null;
	}
}
