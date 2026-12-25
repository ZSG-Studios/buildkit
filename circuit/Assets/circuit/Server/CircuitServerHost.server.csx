//
// Host only: this file runs on the host and is never sent to clients.
// Startup code below plugs the host side of Circuit into CircuitHost's hooks.
//

CircuitHost.Hooks().Host = new CircuitServerHostAdapter();

/// <summary>A game's proof that a component carries no signal. False refuses.</summary>
public class CircuitPassiveRule
{
	public virtual bool Passive( Component item ) => false;
}

/// <summary>Keep host callbacks bound to named instance methods across script reloads.</summary>
public sealed class CircuitServerAdapter
{
	public static readonly CircuitServerAdapter Instance = new();
	System.Func<Component, bool> passive;
	CircuitPassiveRule passiveRule;

	/// <summary>The same proof as an object, which a script reload keeps. <see cref="InstallPassive"/> overrides it.</summary>
	public static void UsePassive( CircuitPassiveRule rule ) => Instance.passiveRule = rule;

	/// <summary>Optional consumer proof for a known non-signal component on a build.</summary>
	public static void InstallPassive( System.Func<Component, bool> check ) => Instance.passive = check;

	public static bool Passive( Component item )
	{
		var check = Instance.passive;
		var rule = Instance.passiveRule;
		if ( check is null && rule is null ) return false;
		try { return check is not null ? check( item ) : rule.Passive( item ); }
		catch ( Exception ) { return false; }
	}

	public bool CanAimCamera( Connection caller, CircuitFeedCamera camera )
		=> Networking.IsHost && caller is not null && Connection.Find( caller.Id ) == caller &&
			camera.IsValid() && camera.Active && camera.Scene == Game.ActiveScene && camera.Owner == caller &&
			camera.CatalogId == "display.camera" && CircuitSystem.State().Live.Contains( camera ) &&
			!CircuitLimits.IsPendingTarget( camera ) && CanBuild( caller, camera.GameObject );

	public static bool CanBuild( Connection caller, GameObject target )
		=> caller is not null && target.IsValid() && !target.IsDestroyed &&
			OwnableExtensions.HasAccess( target, caller ) && CircuitToolSelect.Allows( caller, target ) &&
			CircuitBuildGuard.Allows( caller, target, false ) &&
			(!CircuitNativeDoor.Has( target ) || CanBuildLeaf( caller, target ));

	static bool CanBuildLeaf( Connection caller, GameObject target )
	{
		var fitting = CircuitNativeDoor.Fitting( target );
		if ( !fitting.IsValid() ) return !target.GetComponent<CircuitDoorDevice>( true ).IsValid() &&
			target.GetComponent<Sandbox.Mapping.Door>( true ).LinkedDoor is null;
		if ( fitting.MapInstaller != Guid.Empty && fitting.MapInstaller != caller.Id ) return false;
		var peer = CircuitNativeDoor.Partner( target );
		return peer is null || (OwnableExtensions.HasAccess( peer, caller ) && CircuitToolSelect.Allows( caller, peer ) &&
			CircuitBuildGuard.Allows( caller, peer, false ) && CircuitNativeDoor.Partner( target ) == peer &&
			CircuitNativeDoor.Fitting( target ) == fitting);
	}

	public void Attach( CircuitComponent component )
	{
		// A script reload can leave the published door keys dead or old: publish them again with each fitting.
		if ( component is CircuitDoorDevice ) new CircuitDoorKeys().Publish();
		CircuitSystem.Attach( component );
	}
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

/// <summary>The host side of CircuitHost. A script reload keeps this object, so the calls still arrive.</summary>
public sealed class CircuitServerHostAdapter : CircuitHostApi
{
	public override bool CanBuild( Connection caller, GameObject target ) => CircuitServerAdapter.CanBuild( caller, target );
	public override bool CanAimCamera( Connection caller, CircuitFeedCamera camera ) => CircuitServerAdapter.Instance.CanAimCamera( caller, camera );
	public override void Attached( CircuitComponent component ) => CircuitServerAdapter.Instance.Attach( component );
	public override void Detach( CircuitComponent component ) => CircuitServerAdapter.Instance.Detach( component );
	public override void OutputChanged( CircuitComponent source, CircuitPort port ) => CircuitServerAdapter.Instance.OutputChanged( source, port );
	public override void InputChanged( CircuitComponent component ) => CircuitServerAdapter.Instance.InputChanged( component );
	public override void Tick() => CircuitServerAdapter.Instance.Tick();
	public override string Edit( CircuitEditRequest request ) => CircuitServerAdapter.Instance.Edit( request );
	public override CircuitHostResult Batch( CircuitLinkRequest request ) => CircuitServerAdapter.Instance.Batch( request );
	public override CircuitHostResult Link( CircuitLinkRequest request ) => CircuitServerAdapter.Instance.Link( request );
	public override CircuitHostResult Rewire( CircuitRewireRequest request ) => CircuitServerAdapter.Instance.Rewire( request );
	public override string UnlinkExact( CircuitRewireRequest request ) => CircuitServerAdapter.Instance.UnlinkExact( request );
	public override string Unlink( Connection caller, CircuitComponent target, string input ) => CircuitServerAdapter.Instance.Unlink( caller, target, input );
	public override string Unwire( Connection caller, CircuitComponent source, string output ) => CircuitServerAdapter.Instance.Unwire( caller, source, output );
	public override CircuitHostResult Spawn( CircuitSpawnRequest request ) => CircuitServerAdapter.Instance.Spawn( request );
	public override CircuitComponentLimits Limits() => CircuitServerAdapter.Instance.Limits();
	public override void Join( CircuitComponent component, string channel ) => CircuitServerAdapter.Instance.Join( component, channel );
	public override void Leave( CircuitComponent component ) => CircuitServerAdapter.Instance.Leave( component );
	public override void Send( CircuitComponent sender, CircuitMessage message ) => CircuitServerAdapter.Instance.Send( sender, message );
	public override bool Sound( CircuitComponent component, double now ) => CircuitServerAdapter.Instance.Sound( component, now );
	public override void Watch( Connection viewer, CircuitComponent target ) => CircuitServerAdapter.Instance.Watch( viewer, target );
	public override bool Query( CircuitComponent component ) => CircuitServerAdapter.Instance.Query( component );
	public override bool Display( CircuitComponent component, int chars ) => CircuitServerAdapter.Instance.Display( component, chars );
	public override bool Press( CircuitComponent button, Connection caller ) => CircuitServerAdapter.Instance.Press( button, caller );
	public override void Thinking( CircuitComponent component, bool thinking ) => CircuitServerAdapter.Instance.Thinking( component, thinking );
}
