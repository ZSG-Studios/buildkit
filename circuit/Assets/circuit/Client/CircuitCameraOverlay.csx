using Sandbox.UI;

/// <summary>Opaque camera preview with a non-interactive binding strip.</summary>
public sealed class CircuitCameraOverlay : Panel
{
	CircuitCameraView view;
	Label bearing;
	int lastYaw;
	int lastPitch;

	public void Open( CircuitCameraView session, Texture image )
	{
		view = session;
		AddClass( "circuit-camera-setup" );
		StyleSheet.Parse( @"
			.circuit-camera-setup {
				width: 100%;
				height: 100%;
				pointer-events: none;
				background-color: black;
				background-size: 100% 100%;
				background-repeat: no-repeat;
				align-items: center;
				justify-content: center;
				.aim-cross { font-size: 24px; color: white; }
				.aim-strip {
					position: absolute;
					bottom: 6%;
					align-items: center;
					background-color: rgba(6, 10, 14, 0.92);
					padding-right: 14px;
					height: 48px;
				}
				.aim-caption { margin-left: 10px; color: white; font-size: 16px; }
				.aim-bearing { width: 120px; }
				.aim-glyph { height: 26px; margin-left: 14px; }
			}", true );
		// The live render target is the only dynamic style, as on CircuitMonitorView.
		Style.BackgroundImage = image;
		AddChild<Label>( "aim-cross" ).Text = "+";
		var strip = AddChild<Panel>( "aim-strip" );
		bearing = Caption( strip );
		bearing.AddClass( "aim-bearing" );
		lastYaw = 361;
		Compass( 0, 0 );
		CircuitSheetPhrase.Set( Caption( strip ), "#circuit.camera.look" );
		Glyph( strip, "attack1" );
		CircuitSheetPhrase.Set( Caption( strip ), "#circuit.camera.set" );
		Glyph( strip, "attack2" );
		Glyph( strip, "reload" );
		CircuitSheetPhrase.Set( Caption( strip ), "#circuit.camera.leave" );
	}

	Label Caption( Panel row )
	{
		return row.AddChild<Label>( "aim-caption" );
	}

	void Glyph( Panel row, string action )
	{
		row.AddChild<InputHint>( "aim-glyph" ).Action = action;
	}

	public void Compass( int yaw, int pitch )
	{
		if ( yaw == lastYaw && pitch == lastPitch ) return;
		lastYaw = yaw;
		lastPitch = pitch;
		bearing.Text = $"↔ {-yaw}°  ↕ {-pitch}°";
	}

	public override void Tick()
	{
		base.Tick();
		if ( view is null ) return;
		var player = Player.FindLocalPlayer();
		var inventory = player.IsValid() ? player.GetComponent<PlayerInventory>() : null;
		var gun = inventory.IsValid() ? inventory.ActiveWeapon as Toolgun : null;
		if ( !view.Active || !gun.IsValid() || gun.GetCurrentMode() is not CircuitSpawnTool )
			view.End();
	}

	public void Detach()
	{
		view = null;
		Style.BackgroundImage = null;
	}

	public override void OnDeleted()
	{
		var session = view;
		view = null;
		session?.End();
		base.OnDeleted();
	}
}
