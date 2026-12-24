# Sign API

Public names other code may use. Keep this current when adding or changing one.

## State

A placed screen is a `SignScreen` component. Its `[Property]` state is `Design` (JSON, see below), `Shown` and `Number`, all synced from the host. `SignDesign.Read( json )` parses and clamps a design (null when it isn't one); `design.Write()` returns the string.

| Shared API | Purpose |
|---|---|
| `SignDesign.Read( string )` / `Write()` | The saved and networked form of a screen |
| `SignLayout.Size( design )` | Width and height in world units, the same on every machine |
| `SignLayout.Pose( point, normal, viewForward )` | Where a screen goes on a surface |
| `SignText.Resolve( text, context )` | Fill placeholders from a `SignContext` |
| `SignWebSource.Read( screen, address )` | Text for `{web}`; only the Extender part overrides it |
| `SignTool.Find( GameObject )` | The screen an object belongs to |

## Host

| Host API | Purpose |
|---|---|
| `SignServerHost.Policy()` | `SignPolicy`: `MaxScreensPerPlayer`, `MaxScreensServer`, `MaxCharsPerLine`, `MaxRequestsPerSecond`, `MaxFontSize`, `MaxScale`, `MaxWidth`, `MaxHeight`, `MaxViewDistance`, `MaxShownChars`. 0 or less lifts a limit |
| `SignServerHost.Place( SignRequest )` / `Update( SignRequest )` | One checked action, returns a `SignResult` with a refusal reason |
| `SignServerHost.Spawn( owner, design, pose, weldTo )` | Create a screen without the limits, for a host game's own use |
| `SignServerHost.CountFor( ownerId )` | Screens an owner has |
| `SignBuildGuard.Use( SignBuildRule rule )` | Extra veto on the surface a screen goes on and on an edited screen. Survives a script reload. `Install( func )` is the older form and still works |
| `SignGameItems.Exclude( new[] { "sign" } )` | Turn the tool off (call on host and clients) |

```csharp
SignServerHost.Policy().MaxScreensPerPlayer = 5;
SignBuildGuard.Use( new DecorateRule() );

public sealed class DecorateRule : SignBuildRule
{
    public override bool Allows( Connection caller, GameObject target, bool duplicate ) => MayDecorate( caller, target );
}
```

Tool actions fire `IToolActionEvents` with the tool before and after, so a listener can cancel. Ownership and Sandbox prop protection apply before any policy.

Refusal reasons: `sign.refuse.unavailable`, `no_target`, `no_screen`, `not_yours`, `empty`, `too_long`, `limit`, `server_total`, `rate`.

The host logs each place, edit, paste and removal as `sign: ...` lines.

## Limits and costs

Screens are drawn by each client with world panels only while shown and within the view distance. A two sided screen uses two. `SignDrawBudget` (client) caps drawn screens at 96, nearest first, and animated updates at 24 screens a frame. A line's placeholders refresh four times a second. Nothing runs per screen on the host beyond sending the clock minute to screens that use `{time}` and, with the Extender, looking up the fetched text for screens that use `{web}`.

## Extender part

`Assets/sign/extender/*.txt` is compiled only when the Extender is running (`SignExtenderLoader`, called when the tool or a screen starts), because a script naming a missing type disables a whole Workshop addon. No `.csx` may name an Extender type.
