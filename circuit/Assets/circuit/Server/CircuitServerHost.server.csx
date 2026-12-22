//
// Host only: this file runs on the host and is never sent to clients.
// Startup code below plugs the host side of Circuit into CircuitHost's hooks.
//

var adapter = CircuitServerAdapter.Instance;
CircuitHost.Hooks().CanBuild = adapter.CheckBuild;
CircuitHost.Hooks().CanAimCamera = adapter.CanAimCamera;
CircuitHost.Hooks().Attach = adapter.Attach;
CircuitHost.Hooks().Detach = adapter.Detach;
CircuitHost.Hooks().OutputChanged = adapter.OutputChanged;
CircuitHost.Hooks().InputChanged = adapter.InputChanged;
CircuitHost.Hooks().Tick = adapter.Tick;
CircuitHost.Hooks().Edit = adapter.Edit;
CircuitHost.Hooks().Batch = adapter.Batch;
CircuitHost.Hooks().Link = adapter.Link;
CircuitHost.Hooks().Rewire = adapter.Rewire;
CircuitHost.Hooks().UnlinkExact = adapter.UnlinkExact;
CircuitHost.Hooks().Unlink = adapter.Unlink;
CircuitHost.Hooks().Unwire = adapter.Unwire;
CircuitHost.Hooks().Sound = adapter.Sound;
CircuitHost.Hooks().Spawn = adapter.Spawn;
CircuitHost.Hooks().Limits = adapter.Limits;
CircuitHost.Hooks().Join = adapter.Join;
CircuitHost.Hooks().Leave = adapter.Leave;
CircuitHost.Hooks().Send = adapter.Send;
CircuitHost.Hooks().Watch = adapter.Watch;
CircuitHost.Hooks().Query = adapter.Query;
CircuitHost.Hooks().Display = adapter.Display;
CircuitHost.Hooks().Press = adapter.Press;
CircuitHost.Hooks().Thinking = adapter.Thinking;

/// <summary>Keep host callbacks bound to named instance methods across script reloads.</summary>
public sealed class CircuitServerAdapter
{
	public static readonly CircuitServerAdapter Instance = new();
	System.Func<Component, bool> passive;

	/// <summary>Optional consumer proof for a known non-signal component on a build.</summary>
	public static void InstallPassive( System.Func<Component, bool> check ) => Instance.passive = check;

	public static bool Passive( Component item )
	{
		var check = Instance.passive;
		if ( check is null ) return false;
		try { return check( item ); }
		catch ( Exception ) { return false; }
	}

	public bool CanAimCamera( Connection caller, CircuitFeedCamera camera )
		=> Networking.IsHost && caller is not null && Connection.Find( caller.Id ) == caller &&
			camera.IsValid() && camera.Active && camera.Scene == Game.ActiveScene && camera.Owner == caller &&
			camera.CatalogId == "display.camera" && CircuitSystem.State().Live.Contains( camera ) &&
			!CircuitLimits.IsPendingTarget( camera ) && CanBuild( caller, camera.GameObject );

	public bool CheckBuild( Connection caller, GameObject target ) => CanBuild( caller, target );

	public static bool CanBuild( Connection caller, GameObject target )
		=> caller is not null && target.IsValid() && !target.IsDestroyed &&
			OwnableExtensions.HasAccess( target, caller ) && CircuitBuildGuard.Allows( caller, target, false ) &&
			(!CircuitNativeDoor.Has( target ) || CanBuildLeaf( caller, target ));

	static bool CanBuildLeaf( Connection caller, GameObject target )
	{
		var fitting = CircuitNativeDoor.Fitting( target );
		if ( !fitting.IsValid() ) return !target.GetComponent<CircuitDoorDevice>( true ).IsValid() &&
			target.GetComponent<Sandbox.Mapping.Door>( true ).LinkedDoor is null;
		if ( fitting.MapInstaller != Guid.Empty && fitting.MapInstaller != caller.Id ) return false;
		var peer = CircuitNativeDoor.Partner( target );
		return peer is null || (OwnableExtensions.HasAccess( peer, caller ) &&
			CircuitBuildGuard.Allows( caller, peer, false ) && CircuitNativeDoor.Partner( target ) == peer &&
			CircuitNativeDoor.Fitting( target ) == fitting);
	}

	public void Attach( CircuitComponent component ) => CircuitSystem.Attach( component );
	public void Detach( CircuitComponent component ) => CircuitSystem.Detach( component );
	public void OutputChanged( CircuitComponent source, CircuitPort port ) => CircuitSystem.OutputChanged( source, port );
	public void InputChanged( CircuitComponent component ) => CircuitSystem.InputChanged( component );
	public void Tick() => CircuitSystem.TickIfDue();
	public string Edit( CircuitEditRequest request ) => CircuitEdit.Apply( request );
	public CircuitHostResult Batch( CircuitLinkRequest request ) => CircuitWiring.Batch( request );
	public CircuitHostResult Link( CircuitLinkRequest request ) => CircuitLimits.Link( request );
	public CircuitHostResult Rewire( CircuitRewireRequest request ) => CircuitWiring.Rewire( request );
	public string UnlinkExact( CircuitRewireRequest request ) => CircuitWiring.UnlinkExact( request );
	public string Unlink( Connection caller, CircuitComponent target, string input ) => CircuitLimits.Unlink( caller, target, input );
	public string Unwire( Connection caller, CircuitComponent source, string output ) => CircuitLimits.Unwire( caller, source, output );
	public bool Sound( CircuitComponent component, double now ) => CircuitLimits.CheckSound( component, now );
	public CircuitHostResult Spawn( CircuitSpawnRequest request ) => CircuitLimits.Spawn( request );
	public CircuitComponentLimits Limits() => CircuitPolicy.Current().Components;
	public void Join( CircuitComponent component, string channel ) => CircuitBus.Join( component, channel );
	public void Leave( CircuitComponent component ) => CircuitBus.Leave( component );
	public void Send( CircuitComponent sender, CircuitMessage message ) => CircuitBus.Send( sender, message?.Channel, message?.Slot, message?.Value );
	public void Watch( Connection viewer, CircuitComponent target ) => CircuitLimits.Watch( viewer, target );
	public bool Query( CircuitComponent component ) => CircuitSystem.Query( component );
	public bool Display( CircuitComponent component, int chars ) => CircuitLimits.CheckDisplay( component, chars, Time.NowDouble );
	public bool Press( CircuitComponent button, Connection caller ) => CircuitLimits.CheckPress( button, caller, Time.NowDouble );
	public void Thinking( CircuitComponent component, bool thinking ) => CircuitSystem.SetThinking( component, thinking );
}
