// Round game example: the server's host types "!hill" to start king of the hill where they stand,
// and "!hillstop" to remove it.
using Buildkit.Extender;

Addons.Release( "hill" );

ChatCommands.Add( "hill.start", "hill", ( player, words ) => HillHost.Start( player ), hostOnly: true );
ChatCommands.Add( "hill.stop", "hillstop", ( player, words ) => HillHost.Remove(), hostOnly: true );
