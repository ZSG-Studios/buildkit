/// <summary>Local placement preview. Never changes the main camera, HUD or weapon renderers.</summary>
public sealed class CircuitCameraView
{
	CircuitFeedCamera source;
	GameObject holder;
	CameraComponent lens;
	Texture image;
	CircuitCameraOverlay overlay;
	Rotation initial;
	float yaw;
	float pitch;

	public Rotation Direction { get; private set; } = Rotation.Identity;
	public bool Active => source.IsValid() && source.Active && source.Scene == Game.ActiveScene &&
		Connection.Local is not null && source.Owner == Connection.Local && holder.IsValid() &&
		!holder.IsDestroyed && lens.IsValid() && lens.Active && overlay.IsValid();

	public bool Begin( CircuitFeedCamera camera )
	{
		End();
		if ( !camera.IsValid() || !camera.Active || camera.Scene != Game.ActiveScene ||
			Connection.Local is null || camera.Owner != Connection.Local || Screen.Width <= 0 || Screen.Height <= 0 ) return false;
		try
		{
			source = camera;
			yaw = 0;
			pitch = 0;
			initial = camera.PhysicalLens().Rotation;
			Direction = initial;
			var scale = Math.Min( 1f, Math.Min( 1600f / Screen.Width, 1000f / Screen.Height ) );
			var size = new Vector2( (int)(Screen.Width * scale), (int)(Screen.Height * scale) );
			holder = new GameObject( false, "circuit_camera_setup" );
			holder.NetworkMode = NetworkMode.Never;
			holder.Flags |= GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked | GameObjectFlags.Hidden;
			holder.WorldTransform = source.PhysicalLens( Direction );
			image = Texture.CreateRenderTarget( "circuit_setup_" + holder.Id.ToString(), ImageFormat.RGBA8888, size );
			if ( image is null ) { End(); return false; }
			lens = holder.AddComponent<CameraComponent>( false );
			lens.IsMainCamera = false;
			lens.RenderTarget = image;
			lens.FieldOfView = source.Fov > 0 ? source.Fov : 75f;
			lens.ZNear = 1f;
			lens.ZFar = 4096f;
			lens.EnablePostProcessing = false;
			var excluded = new TagSet();
			excluded.Add( "firstperson" );
			excluded.Add( "viewmodel" );
			excluded.Add( "circuit_monitor_surface" );
			lens.RenderExcludeTags = excluded;
			var screen = holder.AddComponent<ScreenPanel>();
			screen.ZIndex = 10000;
			lens.Enabled = true;
			holder.Enabled = true;
			overlay = screen.GetPanel().AddChild<CircuitCameraOverlay>();
			overlay.Open( this, image );
			if ( Active ) return true;
		}
		catch
		{
			End();
			throw;
		}
		End();
		return false;
	}

	public bool Update()
	{
		if ( !Active ) { End(); return false; }
		var delta = Input.AnalogLook;
		if ( !float.IsFinite( delta.pitch ) || !float.IsFinite( delta.yaw ) ) { End(); return false; }
		pitch = Math.Clamp( pitch + delta.pitch, -89f, 89f );
		yaw = (yaw + delta.yaw) % 360f;
		if ( yaw > 180 ) yaw -= 360;
		if ( yaw < -180 ) yaw += 360;
		Direction = initial * new Angles( pitch, yaw, 0 ).ToRotation();
		holder.WorldTransform = source.PhysicalLens( Direction );
		overlay.Compass( (int)Math.Round( yaw ), (int)Math.Round( pitch ) );
		return true;
	}

	public void End()
	{
		var previous = holder;
		holder = null;
		source = null;
		if ( overlay.IsValid() ) overlay.Detach();
		overlay = null;
		if ( lens.IsValid() )
		{
			lens.Enabled = false;
			lens.RenderTarget = null;
		}
		lens = null;
		if ( previous.IsValid() && !previous.IsDestroyed )
		{
			previous.Enabled = false;
			previous.Destroy();
		}
		image?.Dispose();
		image = null;
	}
}
