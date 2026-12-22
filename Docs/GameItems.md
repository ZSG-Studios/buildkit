# Game item restrictions

Each addon supplies its own policy. No other Buildkit addon is required. Install the same exact IDs on the host and every client before the first menu, spawn or save restore. Keep the list in the consuming game. Only trusted game startup code should configure it. Client visibility is a convenience. The host checks the action and still applies normal ownership, permission and budget checks.

## Circuit and saved Blueprints

For a game using both addons, put the following list in shared game code. Call the catalog method on both peers and the format method in a server script. Omit the corresponding call when its addon is absent.

```csharp
public static class GameParts
{
    public static string[] Disabled() => new[]
    {
        "physics.hydraulic", "physics.servo", "physics.magnet",
        "physics.vector_thruster", "physics.hoverball", "physics.weight"
    };
}
```

```csharp
// Server only, using the same list from the game.
BlueprintCircuitFormat.ExcludeParts( GameParts.Disabled() );
```

Call `CircuitCatalog.ExcludePhysicsParts( GameParts.Disabled() )` on the host and each client. Check its boolean result before accepting players. It validates every entry against the physics catalog. This example keeps Forcer and Latch. Blueprint has its own serialized schema and checks children as well as roots. Pass the IDs to both addons so the game refuses an incompatible build before placement. The policy does not rewrite the saved file. `BlueprintCircuitFormat.ExcludeParts` accepts IDs individually and returns no result. For atomic validation of the entire list, check the result of `BlueprintGameItems.Exclude( GameParts.Disabled() )` instead.

## Other controls

| Shared API | Examples of exact IDs |
| --- | --- |
| CircuitGameItems | Catalog IDs such as `gate.add`, `chip` or `physics.weight` |
| BlueprintGameItems | `blueprint` for the tool, Circuit IDs for serialized parts |
| StackGameItems | `stack`, `weld`, `nocollide` |
| AlignGameItems | `align`, `mirror`, `move`, `rotate`, `lines`, `snap`, `offset`, `nudge_move`, `nudge_rotate` |
| AccessGameItems | `keys`, `lockpick`, `hackpad`, `tablet` |
| SafeguardGameItems | `sharing`, `server` for Utilities controls. Existing safety rules remain active. |

For example, `StackGameItems.Exclude( new[] { "weld" } )` still allows ordinary copies. Check `StackGameItems.Allows( "weld" )` when building a custom selector. Also check the parent tool ID. Refresh cached menus when `Revision()` changes. Sandbox can still list a tool or inventory item from fixed metadata. Games that own those lists should filter them with the same policy.

## Lifetime

- All items start allowed. Exclude adds exact, case-sensitive keys for the script lifetime. Null arrays and blank or padded keys fail atomically. A syntactically valid unknown key can cover a future item. It does not validate that the item exists. Repeating the same exclusions is safe.
- For a scoped restriction, retain the action returned by `AccessGameItems.Restrict( new[] { "hackpad" } )`. A null return indicates invalid input. Invoke the action in teardown or finally. It releases only that scope, even when another scope or permanent exclusion covers the same item.
- Script reloads can replace static state while a game startup script remains unchanged. Reapply permanent rules after script reload and at scene initialization, before resuming gameplay. Recreate temporary scopes after a reset. Releasing a scope does not automatically revive a component disabled during restore.
- Run `pwsh -NoProfile -File tools/Test-GameItems.ps1` offline. In saved, stopped Buildkit Play, run `pwsh -NoProfile -File tools/Test.ps1 -Only integration -Filter GameItems` for the six-part profile and restoration.
