/// <summary>
/// Input: while Activate is on, the player sitting in a seat built into its contraption (or, with
/// nobody seated, its owner) sees through a camera at Position looking along Angle, relative to
/// the controller by default. The view stays within the policy's MaxCameraDistance of it.
/// Viewing is also a Sandbox signal output.
/// </summary>
[Title( "#circuit.component.camera" ), Icon( "videocam" )]
public sealed class CircuitCameraController : CircuitComponent, IPlayerControllable, Local.IPlayerEvents
{
	bool local = true;
	float fov;
	Guid viewer;
	Guid sentTo;
	int viewSends;

	/// <summary>
	/// Whether Position and Angle are relative to the controller (else world space).
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => local;
		set
		{
			local = value;
			Refresh();
		}
	}

	/// <summary>
	/// The view's field of view in degrees (10–150), or 0 to keep the player's.
	/// </summary>
	[Property, ClientEditable, Title( "#circuit.setting.fov" ), Range( 0, 150 )]
	public float Fov
	{
		get => fov;
		set => fov = float.IsFinite( value ) && value > 0 ? Math.Clamp( value, 10, 150 ) : 0;
	}

	/// <summary>
	/// The connection id of the player seeing through it, or empty. Set by the host.
	/// </summary>
	[Sync( SyncFlags.FromHost )]
	public Guid Viewer { get; set; }

	/// <summary>
	/// Where the view is, in world space. Sent by the host to the viewer only (not synced to everyone).
	/// </summary>
	public Vector3 ViewPosition { get; set; }

	/// <summary>
	/// Which way the view looks, in world space. Sent by the host to the viewer only.
	/// </summary>
	public Rotation ViewRotation { get; set; }

	/// <summary>
	/// Activates the view while on, as a stock Sandbox signal input.
	/// </summary>
	[SignalInput]
	public bool Activate { get => Bool( "Activate" ); set => Receive( "Activate", value ); }

	/// <summary>
	/// Whether someone is seeing through it, as a stock Sandbox signal output.
	/// </summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool]
	public SignalOutput Viewing { get; set; } = new();

	/// <summary>
	/// The seated player's controls run it; with nobody seated, its owner's do.
	/// </summary>
	public bool HasCreatorInput => true;

	public override bool Thinks => true;

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Activate", CircuitType.Bool );
		ports.Input( "Position", CircuitType.Vector );
		ports.Input( "Angle", CircuitType.Angle );
		ports.Output( "Viewing", CircuitType.Bool, native: true );
	}

	protected override SignalOutput NativeOutput( string id ) => id == "Viewing" ? Viewing : null;

	/// <summary>
	/// The host's control tick: the seated player, else the owner, may look through it.
	/// </summary>
	public void OnControl()
	{
		var player = ControlContext.Player;
		See( player.IsValid() ? player.Network.Owner : null );
	}

	/// <summary>
	/// Hands the view to <paramref name="player"/> while Activate is on (nobody otherwise). Host only.
	/// </summary>
	public void See( Connection player )
	{
		if ( !Networking.IsHost ) return;

		viewer = player is not null && Bool( "Activate" ) ? player.Id : Guid.Empty;
		if ( Viewer != viewer ) Viewer = viewer;
		Set( "Viewing", viewer != Guid.Empty );
		Aim();
	}

	/// <summary>
	/// The view for the current inputs, in world space, kept within MaxCameraDistance of the controller.
	/// </summary>
	public Transform View()
	{
		var position = Vector( "Position" );
		var rotation = Angle( "Angle" ).ToRotation();
		var view = Relative ? WorldTransform.ToWorld( new Transform( position, rotation ) ) : new Transform( position, rotation );

		var offset = view.Position - WorldPosition;
		var max = CircuitHost.Limits().MaxCameraDistance;
		if ( !CircuitPlacement.IsFinite( offset ) ) offset = Vector3.Zero;
		if ( offset.Length > max ) offset = offset.Normal * max;
		var turned = CircuitPlacement.IsFinite( view.Rotation ) ? view.Rotation : WorldRotation;

		return new Transform( WorldPosition + offset, turned );
	}

	protected override void Evaluate() => See( Bool( "Activate" ) ? Connection.Find( viewer ) : null );

	protected override void Think( float delta ) => Aim();

	void Aim()
	{
		if ( viewer == Guid.Empty ) return;

		// Only the viewer needs the view, and only when it moved noticeably.
		var view = View();
		var moved = view.Position.Distance( ViewPosition ) > 0.01f || view.Rotation.Distance( ViewRotation ) > 0.1f || viewer != sentTo;
		if ( !moved ) return;

		ViewPosition = view.Position;
		ViewRotation = view.Rotation;
		sentTo = viewer;
		var connection = Connection.Find( viewer );
		if ( connection is null ) return;

		viewSends++;

		using ( Rpc.FilterInclude( connection ) )
		{
			ShowView( view.Position, view.Rotation );
		}
	}

	/// <summary>
	/// How many view updates the host sent. Host only, for tests and diagnostics.
	/// </summary>
	public int ViewSends => viewSends;

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowView( Vector3 position, Rotation rotation )
	{
		ViewPosition = position;
		ViewRotation = rotation;
	}

	/// <summary>
	/// On the viewer's machine, after Sandbox has set up their camera, puts it at the view.
	/// </summary>
	public void OnCameraPostSetup( CameraComponent camera )
	{
		if ( Viewer == Guid.Empty || Connection.Local is null || Connection.Local.Id != Viewer || !camera.IsValid() ) return;

		camera.WorldPosition = ViewPosition;
		camera.WorldRotation = ViewRotation;
		if ( Fov > 0 ) camera.FieldOfView = Fov;
	}
}
