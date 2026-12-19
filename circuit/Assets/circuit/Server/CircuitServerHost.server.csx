//
// Host only: this file runs on the host and is never sent to clients.
// Startup code below plugs the host side of Circuit into CircuitHost's hooks.
//

CircuitHost.Hooks().Attach = ( CircuitComponent component ) => CircuitSystem.Attach( component );
CircuitHost.Hooks().Detach = ( CircuitComponent component ) => CircuitSystem.Detach( component );
CircuitHost.Hooks().OutputChanged = ( CircuitComponent source, CircuitPort port ) => CircuitSystem.OutputChanged( source, port );
CircuitHost.Hooks().InputChanged = ( CircuitComponent component ) => CircuitSystem.InputChanged( component );
CircuitHost.Hooks().Tick = () => CircuitSystem.TickIfDue();
CircuitHost.Hooks().Link = ( CircuitLinkRequest request ) => CircuitWiring.Link( request );
CircuitHost.Hooks().Unlink = ( Connection caller, CircuitComponent target, string input ) => CircuitWiring.Unlink( caller, target, input );
CircuitHost.Hooks().Spawn = ( CircuitSpawnRequest request ) => CircuitSpawner.Spawn( request );
