var podSave = new CircuitPodSave();
CircuitPodController.NativeRestore().Host = podSave;

/// <summary>Native seat restore is restricted to direct, unambiguous lights on a recognized graph.</summary>
public sealed class CircuitPodSave : CircuitPodSaveApi
{
	public override void Handle( CircuitPodController pod, bool saving )
	{
		if ( !Networking.IsHost || !pod.IsValid() || pod.Scene != Game.ActiveScene ) return;
		CircuitPodGraph graph = null;
		foreach ( var port in pod.Ports.Outputs )
		{
			if ( !port.Native ) continue;
			var key = "circuit.pod.v1." + pod.Id + "." + port.Id;
			var previous = Global.GetSaveData( key, "" );
			if ( !string.IsNullOrEmpty( previous ) ) Global.SetSaveData( key, "" );
			if ( !saving && string.IsNullOrEmpty( previous ) ) continue;
			var occupied = pod.Output( "Driver" ).Entity.IsValid();
			if ( occupied != saving || pod.Output( "Driving" ).IsOn != saving || pod.Output( port.Id ).IsOn != saving ) continue;
			var rows = pod.NativeSeatOutput( port.Id )?.Connections;
			if ( rows is null || rows.Count != 1 ) continue;
			var row = rows[0];
			var stamp = Identify( pod, port.Id, row );
			if ( stamp is null ) continue;
			if ( graph is null )
			{
				graph = new CircuitPodGraph();
				graph.Read( pod.Scene );
			}
			if ( !graph.Sole( row ) ) continue;
			if ( saving )
			{
				Global.SetSaveData( key, stamp );
				continue;
			}
			if ( stamp != previous ) continue;

			// SignalOutput suppresses idle false. Reconstruct the actual saved high
			// with no listeners, then send only its release on the verified original row.
			var release = new SignalOutput();
			release.Emit( pod, true );
			release.Connections.Add( row );
			release.Emit( pod, false );
		}
	}

	static string Identify( CircuitPodController pod, string name, SignalConnection row )
	{
		if ( !pod.Active || pod.IsProxy || pod.Owner is null || row is null || row.Input != "On" ||
			row.MidPips is null || row.MidPips.Count != 0 || row.Target is not PointLightEntity light ||
			!light.IsValid() || !light.Active || light.IsProxy || !light.On || light.Scene != pod.Scene ||
			!OwnableExtensions.HasAccess( light.GameObject, pod.Owner ) ) return null;

		ManualLink receiver = null;
		foreach ( var link in light.GameObject.GetComponentsInChildren<ManualLink>( true, true ) )
		{
			if ( link.SignalTarget != light ) continue;
			if ( receiver is not null ) return null;
			receiver = link;
		}
		if ( !receiver.IsValid() || !receiver.Active || receiver.GameObject.Parent != light.GameObject ||
			!receiver.Body.IsValid() || receiver.Body.Parent != pod.GameObject ) return null;
		var sender = receiver.Body.GetComponent<ManualLink>();
		if ( !sender.IsValid() || !sender.Active || sender.Body != receiver.GameObject ) return null;
		foreach ( var end in new[] { sender, receiver } )
			if ( end.SignalSource != pod || end.SignalOutputId != name || end.SignalTarget != light ||
				end.SignalInputId != "On" ) return null;

		var steam = pod.Owner.SteamId.ToString();
		if ( steam.Length != 17 ) return null;
		return steam + "/" + sender.Id + "/" + receiver.Id + "/" + light.Id;
	}
}
