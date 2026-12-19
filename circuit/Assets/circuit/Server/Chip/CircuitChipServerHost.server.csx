//
// Host only: this file runs on the host and is never sent to clients.
// Startup code below plugs the host side of Chip into CircuitChipHost's hooks.
//

CircuitChipHost.Hooks().Evaluate = ( CircuitChipComponent chip ) => CircuitChipSystem.Evaluate( chip );
CircuitChipHost.Hooks().Think = ( CircuitChipComponent chip, float delta ) => CircuitChipSystem.Think( chip, delta );
CircuitChipHost.Hooks().Removed = ( CircuitChipComponent chip ) => CircuitChipSystem.Removed( chip );
CircuitChipHost.Hooks().Chat = ( CircuitChipComponent chip, Connection sender, string message ) => CircuitChipSystem.Chat( chip, sender, message );
CircuitChipHost.Hooks().Upload = ( CircuitChipRequest request ) => CircuitChipUploads.Upload( request );
CircuitChipHost.Hooks().Check = ( CircuitChipRequest request ) => CircuitChipUploads.Check( request );
CircuitChipHost.Hooks().Reset = ( CircuitChipRequest request ) => CircuitChipUploads.Reset( request );
CircuitSystem.State().AfterThink = ( float delta ) => CircuitChipSystem.Step( delta );
CircuitSystem.State().Chat = ( Connection sender, string message ) => CircuitChipSystem.ChatAll( sender, message );
