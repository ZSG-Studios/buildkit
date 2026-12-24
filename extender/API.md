# Sandbox Extender API

Sandbox Extender is Facepunch's Sandbox with compiled code that addon scripts can call, in `Buildkit.Extender`. This
page lists what exists today. The source is in [Code/Api](Code/Api), with a summary on each member; small example addons
are in [Examples](Examples).

Workshop: [Sandbox Extender](https://steamcommunity.com/sharedfiles/filedetails/?id=3862534806) ·
[DEV](https://steamcommunity.com/sharedfiles/filedetails/?id=3862505330)

## What has been tried

The code compiles, and the four examples pass an offline check. **Unless marked *seen in the editor*, a call has not
been tried in a running game.** *Seen* means one player in the editor on 23 December 2026, and the code has changed since.
Two players and dedicated servers have not been checked for this API.

## Make an addon

An addon loads only in the game it names:

```json
{
  "Title": "My Addon",
  "Type": "addon",
  "Ident": "myaddon",
  "Resources": "myaddon/*\nmyaddon/*/*\n*.csx",
  "Metadata": { "ParentPackage": "zsg.sandbox_extender" }
}
```

For the DEV edition use `zsg.sandbox_extender_dev`.

| Folder | Runs on | Put here |
|---|---|---|
| `Assets/myaddon/Server/*.server.csx` | host only | rules, commands, anything that changes the world |
| `Assets/myaddon/Shared/*.csx` | every machine | components with `[Sync]` or `[Rpc]`, tools |

```csharp
using Buildkit.Extender;

Addons.Release( "myaddon" );   // drops what an earlier load of this addon left behind; call it once, first

ChatCommands.Add( "myaddon.hi", "hi", ( player, words ) => HostNotices.Send( "myaddon", player, "Hello" ) );
```

- All addons share one set of type names, so prefix yours. Addon names and ids are lower case: `"myaddon"`, `"myaddon.name"`.
- A published addon with any script naming `Buildkit.Extender` is disabled as a whole on plain Sandbox. To publish one
  source for both, ship the Extender part as a `.txt` file and load it with `Game.Scripting.LoadFile` only when
  `Game.TypeLibrary.GetType( "Buildkit.Extender.Addons" )` is not null.
- **Scripts reload while a game runs** (for example when another addon's part is loaded). A function you registered
  before that (a rule, a handler) can then stop working with "The script closure is no longer current". Register it
  again, for example once a second: dispose the old rule's handle first. Events replace by id.
- Scripts cannot declare `[ConCmd]` or `[ConVar]`: use chat commands, `ConsoleCommands` and `Settings`.

## Events

| Call | What |
|---|---|
| `Events.On<T>( id, handler, order, owner )` | listen; the same id and type replaces the old handler. *Seen in the editor* |
| `Events.Publish( data )` | your own event, on this machine |
| `Events.Off( addon )` | remove your handlers |

Raised by the Extender: `HostStartedEvent`, `ClientStartedEvent`, `SceneLoadingEvent`, `SceneLoadedEvent`,
`CollisionStartedEvent`, `CollisionHitEvent`, `CollisionStoppedEvent`, `RuleDeniedEvent`, `SettingChangedEvent`,
`StreamEvent` (your own stream chat, after `extender_stream_events` is on). After Sandbox did something: `SpawnedEvent`,
`ToolUsedEvent`, `PlayerJoinedEvent`, `UndoneEvent`, `InspectorChangedEvent` (host), `CleanedUpEvent` (every machine).

```csharp
Events.On<SpawnedEvent>( "myaddon.count", e => Log.Info( $"{e.Player.DisplayName}: {e.Objects.Count}" ) );
```

## Rules

A rule returns a reason to refuse, or `null`. It can only take permission away. *An early version was seen in the editor.*

| Call | What |
|---|---|
| `Rules.Deny( id, action, rule, order, owner )` | refuse an action |
| `Rules.Check( action, player, target )` / `Rules.Ask(...)` | ask before doing your own thing |

Sandbox's actions: `sandbox.spawn`, `.tool`, `.toolswitch`, `.join`, `.delete`, `.break`, `.ignite`, `.physgun`, `.axis`,
`.collisions`, `.restyle`, `.wire`, `.unwire`, `.copy`, `.drive.start`, `.grant`; chat commands are `chat.command`.

```csharp
Rules.Deny( "myaddon.nodelete", "sandbox.delete", r => r.Player.IsHost ? null : "Ask the host" );
Rules.Deny( "myaddon.copy", "sandbox.copy", r => ((CopyRequest)r.Target).Objects.Count > 50 ? "Too big to copy." : null );
```

The physgun asks every physics step: keep that rule cheap.

## Players, objects and the server

| Call | What |
|---|---|
| `ObjectAccess.Grant( id, request => bool, owner )` | let a player use an object they do not own, per right: `edit`, `delete`, `break`, `ignite`, `axis`, `collisions` |
| `SpawnFilter.Deny( id, request => reason, owner )`, `.Refresh()` | hide and refuse spawn menu entries per player |
| `HostLobby.Configure( id, change, owner )` | change the lobby's name, size and privacy; never opens it further than the host chose |
| `ChatCommands.Add( id, name, ( player, words ) => ..., hostOnly, owner )` | `!name` in chat, run on the host |
| `ConsoleCommands.Add( id, name, ( who, words ) => reply, hostOnly, owner )` | the host types `bk name` |
| `Settings.Declare( "myaddon.name", "60" )` | a setting the owner changes with `extender_set` |
| `ObjectEvents.OnOwnerChanged( id, gameObject, ( now, before ) => ... )` | a networked object changed owner |

```csharp
ObjectAccess.Grant( "myaddon.host", r => r.Right == "edit" && r.Player.IsHost );

SpawnFilter.Deny( "myaddon.jobs", r => r.Kind == "tool" && r.Id == "RemoverTool" && !r.Player.IsHost ? "Host only" : null );
```

`SpawnFilter` kinds: `prop`, `entity`, `builder`, `mount`, `mountprefab`, `dupe`, `tool`, `tab`, `utility`. Register it
on the client (which hides) and the host (which refuses). For `dupe` the id is the route the host saw: a stored dupe's
id, `unknown` for a Duplicator tool paste, or null for a paste by other host code. It is not proof of where a file came from.

## Screen, speech and menus

| Call | What |
|---|---|
| `HostNotices.Send( addon, player, text )`, `.SendAll` | a notice, host only, 60 a minute. *Seen in the editor* |
| `HudCards.Set( id, text )`, `.Remove( id )` | a small card on this player's HUD |
| `MenuPages.Set( id, MenuPlace.Spawn, title, icon, () => panel )`, `.Remove` | a menu page that leaves with your addon |
| `TextToSpeech.Say( addon, text, position )` | spoken with each player's system voices, host only, 160 characters. *The call succeeded; not heard* |
| `VoiceToText.Listen( addon, phrases, done )` | microphone to words; off until the player types `extender_voice_listen 1`, then on everywhere until `0` |

```csharp
HostNotices.SendAll( "myaddon", "The gates are open" );
TextToSpeech.Say( "myaddon", "The gates are open", Vector3.Zero );
```

## Saving and online

| Call | What |
|---|---|
| `Store.Save( addon, text, version )`, `.Load`, `.Delete` | host only, 256 KB per addon |
| `ServerData.Create/Get/List/Update/Delete` | records in s&box's online database; host only, published games only |
| `Scores.Increment`, `.Set`, `.Unlock`, `.Top`; `ScoreBoards.Friends`, `.Country` | the local player's stats and leaderboards; not proof of anything. *Scores seen in the editor* |
| `Web.Get`, `.Post`, `.Connect` | host only; off until the owner types `extender_web_allow "myaddon example.com"`. Allow only sites you trust |
| `Media.Refusal( addon, url )`, `.Audio( addon, url )`, `.Controls( webPanel )` | web pages, video and audio on each player's PC under the same list; players can turn it off with `extender_media 0` |
| `Creations.GetAll`, `.CreateEntry`, `.Query` | saved and Workshop creations; an addon changes only what it made |
| `Servers.QueryLobbies`, `.QueryServers`, `.Show`; `Party.Current`, `.Find` | server browser and party, read only |

```csharp
var error = Store.Save( "myaddon", "round=4" );   // null when saved
var saved = Store.Load( "myaddon" );
var answer = await Web.Get( "myaddon", "https://example.com/news.json" );
if ( answer.Ok ) Log.Info( answer.Body );
```

Addons can read the player's saved creations and the names of the people in their party without asking.

## World, models and sound

| Call | What |
|---|---|
| `ScriptDamageable` + `IScriptDamageable` | damage to your script component |
| `ProceduralModels.Create( vertices, indices, material, collision )` | a model from triangles. *Seen in the editor* |
| `GeneratedAudio.FromPcm/FromWav/FromMp3/FromOgg`, `.CreateFeed` | sound from your own data, on this machine. *Seen in the editor* |
| `Curves.Perlin`, `.Simplex`, `.Fractal`, `.Ease` | noise and easing. *Seen in the editor* |
| `SplinePath`, `SplinePoint` | the engine's spline as data |
| `Outfits.Dress( renderer, clothing )` | clothing on a model |
| `SceneHelpers.RenderModelBitmap( addon, model, bitmap )` | a picture of a model |
| `Mixers.Create( addon, name )`, `.Level`, `.Voices`, `.Off` | an audio mixer your addon owns |
| `GameAssets.Get<T>( path )`, `.All<T>()` | loaded game resources |
| `VRControllers.Read( hand )`, `.TriggerHaptics` | VR buttons, sticks and vibration; not tried with a headset |

```csharp
var mixer = Mixers.Create( "myaddon", "radio" );
var height = Curves.Fractal( 4, position.x * 0.01f, position.y * 0.01f );
```

## Work and diagnostics

| Call | What |
|---|---|
| `Jobs.Run`, `.Map`, `.Steps`, `.Cancel` | work spread over frames (not another thread), about 2 ms a frame. An early version failed and was rewritten |
| `Languages.List`, `.Current` | the game's languages |
| `Performance.Scope( addon, title, work )`, `PerformanceStats` | timing and frame numbers |

```csharp
Jobs.Map( "myaddon", new[] { 1, 2, 3 }, n => n * n, results => Log.Info( results.Length ) );
```

## For games that compile the Extender in

`HostGame.Api` registers a game's own rules, grants and events, which addons cannot remove; `HostOptions` switches parts
of the Extender off. Addon scripts can reach neither.

## Limits of the trust model

The host decides: check who sent a command or RPC and clamp its values. An addon name is not proof of who is calling;
limits and saved data keep addons apart, they are not security.
