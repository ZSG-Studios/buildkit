// Background job example: the server's host types "!ring 40" in chat to build a ring of boxes.
using Buildkit.Extender;

Addons.Release( "ring" );

ChatCommands.Add( "ring.build", "ring", ( player, words ) => RingBuilder.Command( player, words ), hostOnly: true );
