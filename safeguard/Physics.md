# Safeguard physics API

For compiled Sandbox hosts, link the Shared sources in Assets/Code/Physics on both sides and the Server sources only on the host. Use the host's Sandbox imports. Use one physics implementation per game. The compiled host and addon script are separate deployment options.

```cs
using Buildkit.Safeguard;

// Host, after creating the rigidbody
SafeguardPhysics.Track( prop );
SafeguardPhysics.Protect( counter );

// Client or host, for presentation
bool ghost = SafeguardPhysics.IsGhosted( prop );
bool fixture = SafeguardPhysics.IsFixture( counter );

// Server source only. A complete replacement uses defaults for omitted fields.
if ( !SafeguardPhysicsPolicy.TryConfigure( """{"GhostHeldRadius":180}""", out var reason ) )
    Log.Warning( reason );
```

Read the immutable active snapshot from `SafeguardPhysics.Rules`. Set `SafeguardPhysics.Get(scene).IsMapFixture` to a trusted host predicate for server-owned scenery when using a custom ownership system. Replace the predicate on scene changes. A registered fixture opts into protection and is excluded from prop budgets. For optional pickup merging and expiry implement `ISafeguardPickup` on the root and call `SafeguardPhysics.RegisterPickup` once on the host. Existing game-managed drops tagged `safeguard_pickup` are excluded from tracked props without any registration.

The host loads `safeguard/physics-safety.json`. Use the files under Configuration for supported keys, bounds and defaults. Invalid input leaves the last valid rules active. Admin console commands are `safeguard_physics_status` and `safeguard_physics_reload`. Default tags are `safeguard_ghost`, `safeguard_fixture`, `safeguard_fixture_pass` and `safeguard_pickup`. Only players and opted-in fixtures pass through ghosted props. World collisions stay enabled.

To override tag names, call `SafeguardPhysics.ConfigureTags( new SafeguardPhysicsTags { Ghost = "custom_ghost" } )` on each peer before the first scene. It returns false for invalid or late configuration. Set `CollisionEnabled = false` when the game installs its own collision pairs. The default map fixture predicate checks `safeguard_city`. Override it with `IsMapFixture` per scene.
