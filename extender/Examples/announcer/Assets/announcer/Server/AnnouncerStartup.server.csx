// Speech example: "!announce the gates are open" is shown to and read aloud for everyone.
using Buildkit.Extender;

Addons.Release( "announcer" );

ChatCommands.Add( "announcer.say", "announce", ( player, words ) => Announcer.Say( player, words ) );

// A deny rule, as another addon would write it: only the host may announce links.
Rules.Deny( "announcer.links", "announcer.say", request => Announcer.LinkRule( request ) );
