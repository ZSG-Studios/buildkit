# Run tools/Circuit/Generate.ps1 after changing circuit.lang. -Check never writes.
# For a staged overlay, supply -Circuit <addon folder> and optionally -Language <source file>.
[CmdletBinding()]
param(
    [string] $Circuit = (Join-Path $PSScriptRoot '../../circuit'),
    [string] $Language,
    [switch] $Check
)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Circuit -PathType Container)) { throw "Missing addon $Circuit" }
$Circuit = (Resolve-Path -LiteralPath $Circuit).ProviderPath
$assets = Join-Path $Circuit 'Assets/circuit'
if (!$Language) { $Language = Join-Path $assets 'circuit.lang' }
$source = Get-Content -LiteralPath $Language -Raw -Encoding utf8 | ConvertFrom-Json
if ($source.'@prefix' -cne 'circuit') { throw 'Expected Circuit phrases' }

# BuildKit English captions from circuit.lang, independent of cached guest labels.
# Keep tokenized notices on the separate receipt path.
$allow = @'
tool.wire.description
tool.spawn.description
category.input
category.display
category.comms
component.numpad
component.pod
component.lamp
component.text_screen
component.sound_emitter
component.gps
component.ranger
component.target_finder
component.forcer
component.vector_thruster
component.hoverball
component.hydraulic
component.weight
component.latch
component.radio
component.plug
chip.title
chip.tool.name
hint.wire_other
hint.wire_cycle
sheet.step_other
sheet.step_unwire
batch.add
batch.ambiguous
batch.apply
batch.clear
batch.destinations
batch.duplicate
batch.input_limit
batch.keep
batch.manual
batch.manual_hint
batch.match
batch.missing
batch.none
batch.occupied
batch.refresh
batch.remove
batch.removed
batch.replace
batch.replacing
batch.review
batch.self
batch.source
batch.stale
batch.target
batch.target_limit
tab.choose
tab.empty
tab.fixed
tab.search
tab.title
component.door
component.fading_door
component.microphone
component.voice_speaker
gate.voice_command
setting.commands
voice.record
voice.listen
voice.play
voice.allow
voice.deny
voice.stop
voice.revoke
voice.recording
voice.listening
voice.playing
voice.waiting
voice.saved
voice.unavailable
mode.sound_mode
mode.voice
camera.look
camera.set
camera.leave
camera.aim
component.feed_camera
component.gauge
component.graph
component.keypad
component.magnet
component.monitor
component.progress
component.servo
discover.connected
discover.fade
discover.movement
discover.position
discover.rotation
door.hardware
door.install
door.key
door.keypad
door.smart
door.snap_hint
door.unlock_seconds
door.unlock_hint
edit.cancel
edit.confirm
edit.forget
edit.lost
edit.native
edit.no_wires
edit.none
edit.pair
edit.ports
edit.review
edit.same_extension
edit.weld
hint.bend
hint.edit
hint.forget_input
hint.link
hint.select_controller
hint.toggle_target
hint.undo_bend
keypad.clear
keypad.confirm
keypad.hint
keypad.set
mode.console
mode.digital
mode.listen
mode.monitor
mode.plug
mode.send
mode.socket
mode.text
refuse.clearance
refuse.door_busy
refuse.door_fit
refuse.door_same
refuse.meter_range
refuse.model_missing
refuse.native_links
refuse.paint
refuse.preview_limit
refuse.stale_preview
route.add_hint
setting.port_names
sheet.wiring
sheet.no_part
hint.wire_pick
hint.unwire_port
hint.pick_input
hint.pick_output
hint.pin
hint.unpin
setting.follow
route.source
route.destination
hint.wire_cancel
sheet.unwired
sheet.step_pick
tool.wire.name
route.edit
route.hide
route.move
route.move_hint
route.remove
route.save
route.show
route.width
setting.activation
setting.advanced
setting.model_style
setting.choose
setting.sound_file
model.industrial
model.residential
model.commercial
model.underground
setting.cast_light
setting.loop
setting.maximum
setting.minimum
setting.motion_face
setting.multiple
setting.pickup_limit
setting.snap_route
setting.speed
setting.through_walls
setting.torque
setting.tv_scale
setting.units
setting.visible_cable
setting.wire_paint
sheet.effective_frequency
tool.door.description
tool.door.name
wire.label
wire.rename
wire.clear_label
wire.label_hint
wire.uuid
wire.combine
wire.combine0
wire.combine1
wire.combine2
wire.combine3
wire.combine4
wire.combine5
gate.player_filter
wire.single_replace
wire.disconnect
refuse.combine
refuse.duplicate_wire
refuse.multiple
wire.in
wire.out
wire.paint0
wire.paint1
wire.paint2
wire.paint3
wire.paint4
wire.paint5
wire.paint6
wire.paint7
wire.paint8
wire.paint9
'@
$exclude = @('refuse.confirm_change','refuse.confirm_pair','refuse.confirm_weld','refuse.chip_layout')
$seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
$ids = [Collections.Generic.List[string]]::new()
foreach ($key in ($allow -split '\s+')) {
    if ($key -cnotmatch '^[a-zA-Z0-9_.]+$' -or !$seen.Add($key) -or $key -in $exclude -or
        $source.PSObject.Properties.Name -cnotcontains $key) {
        throw "Duplicate, protected, unknown or invalid key $key"
    }
    $ids.Add("circuit.$key")
}
$ids.Sort([StringComparer]::Ordinal)
$lines = [Collections.Generic.List[string]]::new()
$lines.AddRange([string[]]@(
    'using Sandbox.UI;',
    '',
    '// Generated by Generate.ps1 from circuit.lang. Only pass authored label keys here.',
    'public static class CircuitSheetPhrase',
    '{',
    '    // For authored captions consumed by APIs which take strings instead of labels.',
    '    public static string Resolve( string key )',
    '    {',
    '        if ( string.IsNullOrEmpty( key ) || !key.StartsWith( "#circuit.", StringComparison.Ordinal ) ) return key;',
    '        var label = new Label();',
    '        try { Set( label, key ); return label.Text; }',
    '        finally { label.Delete( true ); }',
    '    }',
    '',
    '    public static void Set( Label label, string key )',
    '    {',
    '        if ( string.IsNullOrEmpty( key ) || !key.StartsWith( "#circuit.", StringComparison.Ordinal ) ) return;',
    '        switch ( key )',
    '        {'
))
foreach ($id in $ids) {
    $en = $source.PSObject.Properties[$id.Substring(8)].Value.en
    if ($en -isnot [string] -or [string]::IsNullOrWhiteSpace($en) -or $en.Length -gt 240 -or
        $en -match '[\p{Cc}{}#<>]' -or $en -ceq $id) { throw "Unsafe or tokenized phrase $id" }
    $literal = $en.Replace('\','\\').Replace('"','\"')
    $lines.Add('            case "#' + $id + '": label.Text = "' + $literal + '"; return;')
}
$lines.AddRange([string[]]@('            default: label.Text = key; return;','        }','    }','}'))
$out = Join-Path $assets 'Client/CircuitSheetPhrase.csx'
$text = [string]::Join([char]10,$lines) + [char]10
$bytes = [Text.UTF8Encoding]::new($false).GetBytes($text)
if ($Check) {
    if (![IO.File]::Exists($out) -or
        [Convert]::ToBase64String([IO.File]::ReadAllBytes($out)) -cne [Convert]::ToBase64String($bytes)) {
        throw "Missing or stale $out. Run tools/Circuit/Generate.ps1 without -Check."
    }
} else {
    [IO.File]::WriteAllBytes($out,$bytes)
}
Write-Output "$($ids.Count) static labels, $($bytes.Length) UTF-8 bytes"
