//
// Host only: this file runs on the host and is never sent to clients.
// Startup code below plugs the host side of Circuit into CircuitHost's hooks.
//

CircuitHost.Hooks().Attach = ( CircuitComponent component ) => CircuitSystem.Attach( component );
CircuitHost.Hooks().Detach = ( CircuitComponent component ) => CircuitSystem.Detach( component );
CircuitHost.Hooks().OutputChanged = ( CircuitComponent source, CircuitPort port ) => CircuitSystem.OutputChanged( source, port );
CircuitHost.Hooks().InputChanged = ( CircuitComponent component ) => CircuitSystem.InputChanged( component );
CircuitHost.Hooks().Tick = () => CircuitSystem.TickIfDue();
CircuitHost.Hooks().Link = ( CircuitLinkRequest request ) => CircuitLimits.Link( request );
CircuitHost.Hooks().Unlink = ( Connection caller, CircuitComponent target, string input ) => CircuitLimits.Unlink( caller, target, input );
CircuitHost.Hooks().Sound = ( CircuitComponent component, double now ) => CircuitLimits.CheckSound( component, now );
CircuitHost.Hooks().Spawn = ( CircuitSpawnRequest request ) => CircuitLimits.Spawn( request );
CircuitHost.Hooks().Limits = () => CircuitPolicy.Current().Components;
CircuitHost.Hooks().Join = ( CircuitComponent component, string channel ) => CircuitBus.Join( component, channel );
CircuitHost.Hooks().Leave = ( CircuitComponent component ) => CircuitBus.Leave( component );
CircuitHost.Hooks().Send = ( CircuitComponent sender, CircuitMessage message ) => CircuitBus.Send( sender, message?.Channel, message?.Slot, message?.Value );
