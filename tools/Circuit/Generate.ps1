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
component.zone
component.player_info
component.object_info
component.prop_control
setting.npcs
setting.pick
setting.visible
setting.solid
filter.rule
refuse.secret
choice.pick.nearest
choice.pick.farthest
choice.pick.health
choice.rule.lists
choice.rule.me
choice.rule.listed
choice.rule.except
monitor.too_many
setting.a
setting.b
setting.c
setting.d
setting.x
setting.y
setting.z
setting.yaw
setting.roll
setting.then
setting.else
setting.scale
setting.search
setting.find
setting.with
setting.start
setting.target
setting.secret
setting.secret.hint
setting.vector
setting.move_speed
setting.throw_speed
wire.settings
wire.wired_setting
wire.combine6
wire.combine7
wire.combine8
wire.combine9
wire.note.found
wire.note.something
wire.note.name
wire.note.words
wire.note.list
wire.note.first
wire.note.found_number
wire.note.read_number
wire.note.yaw
wire.note.length
wire.note.position
wire.note.forward
wire.note.all_axes
wire.note.facing
wire.note.heading
wire.note.as_yaw
refuse.needs_object
refuse.needs_place
refuse.needs_table
refuse.table_gives
setting.index
setting.flat
setting.whole
setting.in_min
setting.in_max
setting.out_min
setting.out_max
setting.clamp
setting.steps
component.ranger
component.target_finder
component.forcer
component.vector_thruster
component.hoverball
component.hydraulic
component.weight
component.wheel
component.latch
component.radio
component.plug
chip.title
chip.tool.name
hint.wire_other
hint.wire_cycle
hint.wire_open
setting.auto_open
sheet.step_open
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
help.full_guide
help.hint
setting.tag_color
filter.all
filter.selected
filter.unselected
filter.players
filter.search
filter.allow
filter.block
filter.remove
filter.prev
filter.next
filter.only
filter.except
filter.empty
filter.none
filter.full
filter.invalid
wire.configure
wire.back
wire.updating
wire.updated
wire.live_hint
wire.stale
chip.editor.tip.name
chip.editor.tip.check
chip.editor.tip.save
chip.editor.tip.new
chip.editor.tip.delete
chip.editor.tip.cancel
chip.editor.tip.position
chip.editor.tip.complete
chip.editor.tip.sample
chip.editor.tip.file
chip.editor.tip.jump
chip.editor.tip.include
filter.tip.allow
filter.tip.block
filter.tip.selected
filter.tip.all
setting.reset_hint
setting.edit_hint
tip.activation
tip.brightness
tip.cast_light
tip.channel
tip.color
tip.decimals
tip.fov
tip.interval
tip.key
tip.length
tip.lines
tip.local
tip.loop
tip.mass
tip.maximum
tip.minimum
tip.motion_face
tip.multiple
tip.off_color
tip.off_value
tip.on_color
tip.on_value
tip.pad
tip.pickup_limit
tip.pitch
tip.players
tip.props
tip.public
tip.radius
tip.range
tip.resolution
tip.seconds
tip.speed
tip.step
tip.strength
tip.text
tip.text_size
tip.through_walls
tip.toggle
tip.torque
tip.units
tip.value
tip.volume
tip.weld
tip.width
door.tip_fading
door.tip_edit_fading
door.tip_key
door.tip_keypad
door.tip_smart
setting.tip_model
setting.tip_sound
setting.tip_sound_preview
tab.tip_search
chip.tool.description
placement.uuid
placement.identity_hint
placement.ports
placement.ports_hint
placement.inputs
placement.outputs
wire.configure_device
wire.configure_help
wire.configure_busy
wire.choose_device
wire.no_devices
wire.more_devices
wire.scan
wire.label_only
wire.label_help
wire.uuid_help
wire.copy_hint
camera.look
camera.set
camera.leave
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
route.move
route.move_hint
route.remove
route.save
route.width
setting.activation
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
setting.trace_only
setting.torque
setting.wheel_torque
setting.top_speed
setting.brake_torque
setting.max_steer
setting.grip
setting.suspension
setting.stiffness
setting.reversed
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
# UISheet hands scripts a resolved caption. Match only authored property labels.
$lines.RemoveAt($lines.Count - 1)
$lines.AddRange([string[]]@('','    public static string FieldHint( string caption )','    {','        switch ( caption )','        {'))
foreach ($id in $ids) {
    if (!$id.StartsWith('circuit.tip.')) { continue }
    $key = 'setting.' + $id.Substring('circuit.tip.'.Length)
    $caption = $source.PSObject.Properties[$key].Value.en
    if ([string]::IsNullOrWhiteSpace($caption) -or $caption -match '[\p{Cc}]') { throw "Missing field name $key" }
    $lines.Add('            case "' + $caption.Replace('\','\\').Replace('"','\"') + '": return Resolve( "#' + $id + '" );')
}
$lines.AddRange([string[]]@('            default: return null;','        }','    }','}'))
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
