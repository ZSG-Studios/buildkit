// Events example: the host watches for hard crashes and tells everyone about each new record.
// Server files run only on the host and are never sent to clients.
using Buildkit.Extender;

// Drop anything this addon registered before, so reloading never doubles it up.
Addons.Release( "thud" );

Events.On<CollisionHitEvent>( "thud.hit", e => ThudRecords.Hit( e.Collision ) );
Events.On<SceneLoadedEvent>( "thud.reset", e => ThudRecords.Reset() );

// An addon's own event. Any addon on the host can listen for it.
Events.On<ThudRecord>( "thud.announce", record => ThudRecords.Announce( record ) );
