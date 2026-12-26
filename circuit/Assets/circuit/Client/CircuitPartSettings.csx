using System.Text.Json.Nodes;

// A draft writes only the field the player changed. Keep other copied settings intact.
// Host ApplyConfiguration still checks ClientEditable and the actual component setters.
public class CircuitPartSettings
{
	public CircuitDraftValues Values { get; set; }

	static CircuitPartSettings ExtensionDraft( CircuitPlacer place )
	{
		var entry = CircuitExtensions.Find( place.Entry );
		if ( entry is null || entry.Settings is null ) return null;
		try
		{
			var draft = entry.Settings.Invoke();
			if ( draft is not CircuitPartSettings settings || entry != CircuitExtensions.Find( place.Entry ) ) return null;
			settings.Values = new CircuitDraftValues( place );
			return settings;
		}
		catch ( Exception error )
		{
			Log.Warning( $"Circuit settings for {entry.Id} failed: {error.Message}" );
			return null;
		}
	}

	public static CircuitPartSettings For( CircuitPlacer place )
	{
		if ( place is null ) return null;
		CircuitPartSettings result;
		switch ( place.Entry )
		{
			case "comms.radio": result = new CircuitWirelessRadioDraft(); break;
			case "comms.notifier": result = new CircuitNotifierDraft(); break;
			case "comms.socket": result = new CircuitDataSocketDraft(); break;
			case "control.fading_door": result = new CircuitFadingDoorDraft(); break;
			case "display.console_screen": result = new CircuitConsoleScreenDraft(); break;
			case "display.digital_screen": result = new CircuitDigitalScreenDraft(); break;
			case "display.indicator": result = new CircuitIndicatorDraft(); break;
			case "display.lamp": result = new CircuitLampDraft(); break;
			case "display.sound_emitter": result = new CircuitSoundEmitterDraft(); break;
			case "display.gauge":
			case "display.graph":
			case "display.progress": result = new CircuitMeterDraft(); break;
			case "display.text_screen": result = new CircuitScreenDraft(); break;
			case "gate.counter": result = new CircuitCounterGateDraft(); break;
			case "gate.timer": result = new CircuitTimerGateDraft(); break;
			case "gate.delay": result = new CircuitDelayGateDraft(); break;
			case "gate.number_to_string": result = new CircuitNumberToStringGateDraft(); break;
			case "gate.pulse": result = new CircuitPulseGateDraft(); break;
			case "input.button": result = new CircuitButtonDraft(); break;
			case "display.camera": result = new CircuitFeedCameraDraft(); break;
			case "input.constant": result = new CircuitConstantDraft(); break;
			case "input.numpad": result = new CircuitNumpadInputDraft(); break;
			case "input.numpad_output": result = new CircuitNumpadOutputDraft(); break;
			case "physics.forcer": result = new CircuitForcerDraft(); break;
			case "physics.hoverball": result = new CircuitHoverballDraft(); break;
			case "physics.latch": result = new CircuitWeldLatchDraft(); break;
			case "physics.vector_thruster": result = new CircuitVectorThrusterDraft(); break;
			case "physics.servo": result = new CircuitServoDraft(); break;
			case "physics.magnet": result = new CircuitMagnetDraft(); break;
			case "physics.weight": result = new CircuitWeightDraft(); break;
			case "physics.hydraulic": result = new CircuitHydraulicDraft(); break;
			case "physics.prop_control": result = new CircuitPropControlDraft(); break;
			case "physics.wheel": result = new CircuitWheelDraft(); break;
			case "sensor.ranger": result = new CircuitRangerDraft(); break;
			case "sensor.gps": result = new CircuitGpsDraft(); break;
			case "sensor.speedometer": result = new CircuitSpeedometerDraft(); break;
			case "sensor.target_finder": result = new CircuitTargetFinderDraft(); break;
			case "sensor.zone": result = new CircuitZoneDraft(); break;
			case "gate.if": result = new CircuitIfDraft(); break;
			case "gate.select": result = new CircuitSelectDraft(); break;
			case "gate.list": result = new CircuitListDraft(); break;
			case "gate.random": result = new CircuitRandomDraft(); break;
			case "gate.remap": result = new CircuitRemapDraft(); break;
			case "gate.smooth": result = new CircuitSmoothDraft(); break;
			case "gate.look_at": result = new CircuitLookAtDraft(); break;
			case "gate.sequencer": result = new CircuitSequencerDraft(); break;
			case "gate.on_change": result = new CircuitOnChangeDraft(); break;
			case "gate.player_filter": result = new CircuitPlayerFilterDraft(); break;
			case "gate.add":
			case "gate.subtract":
			case "gate.multiply":
			case "gate.divide":
			case "gate.modulo":
			case "gate.power":
			case "gate.min":
			case "gate.max":
			case "gate.equal":
			case "gate.not_equal":
			case "gate.less":
			case "gate.less_equal":
			case "gate.greater":
			case "gate.greater_equal":
			case "gate.string_concat":
			case "gate.string_equal":
			case "gate.atan2": result = new CircuitTypedPairDraft(); break;
			case "gate.clamp": result = new CircuitClampDraft(); break;
			case "gate.vector_scale": result = new CircuitVectorScaleDraft(); break;
			case "gate.vector_compose": result = new CircuitVectorComposeDraft(); break;
			case "gate.angle_compose": result = new CircuitAngleComposeDraft(); break;
			case "gate.string_find": result = new CircuitStringFindDraft(); break;
			case "gate.string_replace": result = new CircuitStringReplaceDraft(); break;
			case "gate.string_substring": result = new CircuitStringSubstringDraft(); break;
			default: return ExtensionDraft( place );
		}
		result.Values = new CircuitDraftValues( place );
		return result;
	}

}

/// <summary>Every part has a nameplate, so its tag colour has a row of its own.</summary>
public sealed class CircuitTagDraft
{
	public CircuitDraftValues Values { get; set; }

	// Unset shows the district's accent.
	[Property, Title( "#circuit.setting.tag_color" )]
	public Color TagColor
	{
		get => Values.Read( "TagColor" ) is { } node && Json.FromNode<Color>( node ) is var tag && tag.a > 0
			? tag : CircuitLabelScreens.AccentColour( Values.District );
		set
		{
			// A picker handing back the shown accent is not a choice: the part keeps following its district.
			if ( value == TagColor ) return;
			Values.Write( "TagColor", Json.ToNode( value ) );
		}
	}
}

public sealed class CircuitDraftValues
{
	readonly CircuitPlacer place;
	readonly string entry;
	readonly CircuitCatalogEntry extension;

	public CircuitDraftValues( CircuitPlacer target )
	{
		place = target;
		entry = target.Entry;
		extension = CircuitExtensions.Find( entry );
	}

	string snapshot;
	JsonObject cached;

	JsonObject Values()
	{
		if ( place.Entry == entry && cached is not null && snapshot == place.Settings ) return cached;
		snapshot = place.Settings;
		cached = new JsonObject();
		if ( place.Entry != entry || string.IsNullOrEmpty( snapshot ) ) return cached;
		try
		{
			if ( JsonNode.Parse( snapshot ) is JsonObject values ) cached = values;
		}
		catch { /* A malformed saved preset should still allow a fresh edit. */ }
		return cached;
	}

	public int District => place.District;

	bool Current() => place.Entry == entry && CircuitExtensions.Find( entry ) == extension;

	public JsonNode Read( string key ) => Current() ? Values()[key] : null;

	public void Write( string key, JsonNode value )
	{
		if ( !Current() ) return;
		var values = Values();
		values[key] = value;
		snapshot = values.ToJsonString();
		place.Settings = snapshot;
	}
}

public sealed class CircuitWirelessRadioDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.channel" ), Range( 1, 9999 )]
	public int Channel
	{
		get => Values.Read( "Channel" ) is { } node ? Json.FromNode<int>( node ) : 1;
		set => Values.Write( "Channel", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.public" )]
	public bool Shared
	{
		get => Values.Read( "Shared" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Shared", Json.ToNode( value ) );
	}
}

public sealed class CircuitDataSocketDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.range" ), Range( 1, 128 )]
	public float Range
	{
		get => Values.Read( "Range" ) is { } node ? Json.FromNode<float>( node ) : 16;
		set => Values.Write( "Range", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.weld" )]
	public bool Weld
	{
		get => Values.Read( "Weld" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Weld", Json.ToNode( value ) );
	}
}

public sealed class CircuitFadingDoorDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.activation" )]
	public CircuitDoorActivation Activation
	{
		get => Values.Read( "Activation" ) is { } node ? Json.FromNode<CircuitDoorActivation>( node ) : CircuitDoorActivation.Timed;
		set => Values.Write( "Activation", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.seconds" ), Range( 0.25f, 30 )]
	public float Seconds
	{
		get => Values.Read( "Seconds" ) is { } node ? Json.FromNode<float>( node ) : 3;
		set => Values.Write( "Seconds", Json.ToNode( value ) );
	}
}

public sealed class CircuitConsoleScreenDraft : CircuitScreenDraft
{
	[Property, Title( "#circuit.setting.lines" ), Range( 1, 16 )]
	public int Lines
	{
		get => Values.Read( "Lines" ) is { } node ? Json.FromNode<int>( node ) : 8;
		set => Values.Write( "Lines", Json.ToNode( value ) );
	}
}

public sealed class CircuitDigitalScreenDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.resolution" ), Range( 1, 32 )]
	public int Resolution
	{
		get => Values.Read( "Resolution" ) is { } node ? Json.FromNode<int>( node ) : 16;
		set => Values.Write( "Resolution", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.width" ), Range( 8, 256 )]
	public float Width
	{
		get => Values.Read( "Width" ) is { } node ? Json.FromNode<float>( node ) : 48;
		set => Values.Write( "Width", Json.ToNode( value ) );
	}
}

public sealed class CircuitIndicatorDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.on_color" )]
	public Color OnColor
	{
		get => Values.Read( "OnColor" ) is { } node ? Json.FromNode<Color>( node ) : new Color( 0.2f, 0.9f, 0.3f );
		set => Values.Write( "OnColor", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.off_color" )]
	public Color OffColor
	{
		get => Values.Read( "OffColor" ) is { } node ? Json.FromNode<Color>( node ) : new Color( 0.9f, 0.2f, 0.15f );
		set => Values.Write( "OffColor", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.on_value" )]
	public float OnValue
	{
		get => Values.Read( "OnValue" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "OnValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.off_value" )]
	public float OffValue
	{
		get => Values.Read( "OffValue" ) is { } node ? Json.FromNode<float>( node ) : 0f;
		set => Values.Write( "OffValue", Json.ToNode( value ) );
	}
}

public sealed class CircuitLampDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.color" )]
	public Color Colour
	{
		get => Values.Read( "Colour" ) is { } node ? Json.FromNode<Color>( node ) : new Color( 1, 0.9f, 0.7f );
		set => Values.Write( "Colour", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.brightness" ), Range( 0.1f, 10 )]
	public float Brightness
	{
		get => Values.Read( "Brightness" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "Brightness", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.radius" ), Range( 16, 1024 )]
	public float Radius
	{
		get => Values.Read( "Radius" ) is { } node ? Json.FromNode<float>( node ) : 256;
		set => Values.Write( "Radius", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.cast_light" )]
	public bool CastLight
	{
		get => Values.Read( "CastLight" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "CastLight", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.on_color" )]
	public Color OnColor
	{
		get => Values.Read( "OnColor" ) is { } node ? Json.FromNode<Color>( node ) : new Color( 0.2f, 0.9f, 0.3f );
		set => Values.Write( "OnColor", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.off_color" )]
	public Color OffColor
	{
		get => Values.Read( "OffColor" ) is { } node ? Json.FromNode<Color>( node ) : new Color( 0.9f, 0.2f, 0.15f );
		set => Values.Write( "OffColor", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.on_value" )]
	public float OnValue
	{
		get => Values.Read( "OnValue" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "OnValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.off_value" )]
	public float OffValue
	{
		get => Values.Read( "OffValue" ) is { } node ? Json.FromNode<float>( node ) : 0f;
		set => Values.Write( "OffValue", Json.ToNode( value ) );
	}
}

public sealed class CircuitSoundEmitterDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}

	// The named picker owns this value. Do not expose the serialized path as a text box.
	public string Sound
	{
		get => Values.Read( "Sound" ) is { } node ? Json.FromNode<string>( node ) : CircuitSounds.Path( 0 );
		set => Values.Write( "Sound", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.volume" ), Range( 0, 1 )]
	public float Volume
	{
		get => Values.Read( "Volume" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "Volume", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.pitch" ), Range( 0.5f, 2 )]
	public float Pitch
	{
		get => Values.Read( "Pitch" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "Pitch", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.loop" )]
	public bool Loop
	{
		get => Values.Read( "Loop" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "Loop", Json.ToNode( value ) );
	}
}

public class CircuitScreenDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.color" )]
	public Color Colour
	{
		get => Values.Read( "Colour" ) is { } node ? Json.FromNode<Color>( node ) : Color.White;
		set => Values.Write( "Colour", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.text_size" ), Range( 4, 64 )]
	public float TextSize
	{
		get => Values.Read( "TextSize" ) is { } node ? Json.FromNode<float>( node ) : 16;
		set => Values.Write( "TextSize", Json.ToNode( value ) );
	}
}

public sealed class CircuitCounterGateDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.step" ), Range( -1000, 1000 )]
	public float Step
	{
		get => Values.Read( "Step" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "Step", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.minimum" ), Range( -1000000000, 1000000000 )]
	public float Minimum
	{
		get => Values.Read( "Minimum" ) is { } node ? Json.FromNode<float>( node ) : -1000000000;
		set => Values.Write( "Minimum", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.maximum" ), Range( -1000000000, 1000000000 )]
	public float Maximum
	{
		get => Values.Read( "Maximum" ) is { } node ? Json.FromNode<float>( node ) : 1000000000;
		set => Values.Write( "Maximum", Json.ToNode( value ) );
	}
}

public sealed class CircuitTimerGateDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.target" ), Range( 0, 1000000 )]
	public float Target
	{
		get => Values.Read( "Target" ) is { } node ? Json.FromNode<float>( node ) : 0f;
		set => Values.Write( "Target", Json.ToNode( value ) );
	}
}

public sealed class CircuitDelayGateDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.seconds" ), Range( 0, 60 )]
	public float Seconds
	{
		get => Values.Read( "Seconds" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "Seconds", Json.ToNode( value ) );
	}
}

public sealed class CircuitNumberToStringGateDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.decimals" ), Range( 0, 10 )]
	public int Decimals
	{
		get => Values.Read( "Decimals" ) is { } node ? Json.FromNode<int>( node ) : 2;
		set => Values.Write( "Decimals", Json.ToNode( value ) );
	}
}

public sealed class CircuitPulseGateDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.interval" ), Range( 0.02f, 3600 )]
	public float Interval
	{
		get => Values.Read( "Interval" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "Interval", Json.ToNode( value ) );
	}
}

public sealed class CircuitButtonDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.toggle" )]
	public bool Toggle
	{
		get => Values.Read( "Toggle" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Toggle", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.on_value" )]
	public float OnValue
	{
		get => Values.Read( "OnValue" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "OnValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.off_value" )]
	public float OffValue
	{
		get => Values.Read( "OffValue" ) is { } node ? Json.FromNode<float>( node ) : 0f;
		set => Values.Write( "OffValue", Json.ToNode( value ) );
	}
}

public sealed class CircuitFeedCameraDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => Values.Read( "Relative" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Relative", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.fov" ), Range( 0, 150 )]
	public float Fov
	{
		get => Values.Read( "Fov" ) is { } node ? Json.FromNode<float>( node ) : 0f;
		set => Values.Write( "Fov", Json.ToNode( value ) );
	}
}

public sealed class CircuitConstantDraft : CircuitPartSettings
{
	// Text boxes, so a secret can stand there as stars.
	[Property, Title( "#circuit.setting.value" )]
	public string Value
	{
		get => Secret ? CircuitSecrets.Stars : $"{(Values.Read( "Value" ) is { } node ? Json.FromNode<float>( node ) : 0f)}";
		set
		{
			if ( Typed( value ) is { } text && float.TryParse( text, out var number ) ) Values.Write( "Value", Json.ToNode( number ) );
		}
	}

	[Property, Title( "#circuit.setting.text" )]
	public string Message
	{
		get => Secret ? CircuitSecrets.Stars : Values.Read( "Message" ) is { } node ? Json.FromNode<string>( node ) : "";
		set
		{
			if ( Typed( value ) is { } text ) Values.Write( "Message", Json.ToNode( text ) );
		}
	}

	// What the player typed. Null for stars left alone, which are never a value.
	string Typed( string text )
	{
		if ( !Secret ) return text ?? "";
		var typed = (text ?? "").Trim( '*' );
		return typed.Length == 0 ? null : typed;
	}

	[Property, Title( "#circuit.setting.secret" )]
	[Description( "#circuit.setting.secret.hint" )]
	public bool Secret
	{
		get => Values.Read( "Secret" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "Secret", Json.ToNode( value ) );
	}
}

public sealed class CircuitNumpadInputDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.key" )]
	public ClientInput Key
	{
		get => Values.Read( "Key" ) is { } node ? Json.FromNode<ClientInput>( node ) : default;
		set => Values.Write( "Key", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.pad" ), Range( 0, 9 )]
	public int Pad
	{
		get => Values.Read( "Pad" ) is { } node ? Json.FromNode<int>( node ) : 0;
		set => Values.Write( "Pad", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool Toggle
	{
		get => Values.Read( "Toggle" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Toggle", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.on_value" )]
	public float OnValue
	{
		get => Values.Read( "OnValue" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "OnValue", Json.ToNode( value ) );
	}
}

public sealed class CircuitNumpadOutputDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.pad" ), Range( 0, 9 )]
	public int Pad
	{
		get => Values.Read( "Pad" ) is { } node ? Json.FromNode<int>( node ) : 0;
		set => Values.Write( "Pad", Json.ToNode( value ) );
	}
}

public sealed class CircuitForcerDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.length" ), Range( 1, 4096 )]
	public float Length
	{
		get => Values.Read( "Length" ) is { } node ? Json.FromNode<float>( node ) : 100;
		set => Values.Write( "Length", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.strength" ), Range( 1, 10000 )]
	public float Strength
	{
		get => Values.Read( "Strength" ) is { } node ? Json.FromNode<float>( node ) : 1000;
		set => Values.Write( "Strength", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

public sealed class CircuitHoverballDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.strength" ), Range( 1, 20 )]
	public float Strength
	{
		get => Values.Read( "Strength" ) is { } node ? Json.FromNode<float>( node ) : 5;
		set => Values.Write( "Strength", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.move_speed" ), Range( 1, 1000 )]
	public float Speed
	{
		get => Values.Read( "Speed" ) is { } node ? Json.FromNode<float>( node ) : 100;
		set => Values.Write( "Speed", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

public sealed class CircuitWeldLatchDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.range" ), Range( 1, 256 )]
	public float Range
	{
		get => Values.Read( "Range" ) is { } node ? Json.FromNode<float>( node ) : 32;
		set => Values.Write( "Range", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

public sealed class CircuitVectorThrusterDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.thrust" ), Range( -10000, 10000 )]
	public float Thrust
	{
		get => Values.Read( "Thrust" ) is { } node ? Json.FromNode<float>( node ) : 0;
		set => Values.Write( "Thrust", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => Values.Read( "Relative" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Relative", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.at_mount" )]
	public bool AtMount
	{
		get => Values.Read( "AtMount" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "AtMount", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

public sealed class CircuitWeightDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.mass" ), Range( 0.1f, 50000 )]
	public float BaseMass
	{
		get => Values.Read( "BaseMass" ) is { } node ? Json.FromNode<float>( node ) : 50;
		set => Values.Write( "BaseMass", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

public sealed class CircuitRangerDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.range" ), Range( 1, 4096 )]
	public float Range
	{
		get => Values.Read( "Range" ) is { } node ? Json.FromNode<float>( node ) : 256;
		set => Values.Write( "Range", Json.ToNode( value ) );
	}
}

public sealed class CircuitGpsDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.motion_face" )]
	public CircuitMotionFace ReadoutMode
	{
		get => Values.Read( "ReadoutMode" ) is { } node ? Json.FromNode<CircuitMotionFace>( node ) : CircuitMotionFace.Position;
		set => Values.Write( "ReadoutMode", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => Values.Read( "Relative" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Relative", Json.ToNode( value ) );
	}
}

public sealed class CircuitSpeedometerDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.local" )]
	public bool Relative
	{
		get => Values.Read( "Relative" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Relative", Json.ToNode( value ) );
	}
}

public sealed class CircuitTargetFinderDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.range" ), Range( 1, 4096 )]
	public float Range
	{
		get => Values.Read( "Range" ) is { } node ? Json.FromNode<float>( node ) : 512;
		set => Values.Write( "Range", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.players" )]
	public bool Players
	{
		get => Values.Read( "Players" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Players", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.props" )]
	public bool Props
	{
		get => Values.Read( "Props" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Props", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.npcs" )]
	public bool Npcs
	{
		get => Values.Read( "Npcs" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Npcs", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.pick" )]
	public CircuitFinderPick Pick
	{
		get => Values.Read( "Pick" ) is { } node ? Json.FromNode<CircuitFinderPick>( node ) : CircuitFinderPick.Nearest;
		set => Values.Write( "Pick", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.through_walls" )]
	public bool ThroughWalls
	{
		get => Values.Read( "ThroughWalls" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "ThroughWalls", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.trace_only" )]
	public bool TraceOnly
	{
		get => Values.Read( "TraceOnly" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "TraceOnly", Json.ToNode( value ) );
	}
}

public sealed class CircuitZoneDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.range" ), Range( 1, 4096 )]
	public float Range
	{
		get => Values.Read( "Range" ) is { } node ? Json.FromNode<float>( node ) : 256;
		set => Values.Write( "Range", Json.ToNode( value ) );
	}
}

// The listed players have their own picker under this.
public sealed class CircuitPlayerFilterDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.filter.rule" )]
	public CircuitFilterRule Rule
	{
		get => Values.Read( "Rule" ) is { } node ? Json.FromNode<CircuitFilterRule>( node ) : CircuitFilterRule.Lists;
		set => Values.Write( "Rule", Json.ToNode( value ) );
	}
}

public sealed class CircuitMeterDraft : CircuitScreenDraft
{
	[Property, Title( "#circuit.setting.minimum" )]
	public float Minimum
	{
		get => Values.Read( "Minimum" ) is { } node ? Json.FromNode<float>( node ) : 0;
		set => Values.Write( "Minimum", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.maximum" )]
	public float Maximum
	{
		get => Values.Read( "Maximum" ) is { } node ? Json.FromNode<float>( node ) : 100;
		set => Values.Write( "Maximum", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.units" )]
	public string Units
	{
		get => Values.Read( "Units" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "Units", Json.ToNode( value ) );
	}
}

public sealed class CircuitServoDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.speed" )]
	public float Speed
	{
		get => Values.Read( "Speed" ) is { } node ? Json.FromNode<float>( node ) : 90;
		set => Values.Write( "Speed", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.torque" )]
	public float Torque
	{
		get => Values.Read( "Torque" ) is { } node ? Json.FromNode<float>( node ) : 10000;
		set => Values.Write( "Torque", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

public sealed class CircuitHydraulicDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.move_speed" ), Range( 0, 10000 )]
	public float Speed
	{
		get => Values.Read( "Speed" ) is { } node ? Json.FromNode<float>( node ) : 0;
		set => Values.Write( "Speed", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

public sealed class CircuitPropControlDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.color" )]
	public Color Colour
	{
		get => Values.Read( "Colour" ) is { } node ? Json.FromNode<Color>( node ) : Color.White;
		set => Values.Write( "Colour", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.visible" )]
	public bool Visible
	{
		get => Values.Read( "Visible" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Visible", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.solid" )]
	public bool Solid
	{
		get => Values.Read( "Solid" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Solid", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

public sealed class CircuitIfDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.then" )]
	public string ThenValue
	{
		get => Values.Read( "ThenValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "ThenValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.else" )]
	public string ElseValue
	{
		get => Values.Read( "ElseValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "ElseValue", Json.ToNode( value ) );
	}
}

public sealed class CircuitSelectDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.a" )]
	public string AValue
	{
		get => Values.Read( "AValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "AValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.b" )]
	public string BValue
	{
		get => Values.Read( "BValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "BValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.c" )]
	public string CValue
	{
		get => Values.Read( "CValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "CValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.d" )]
	public string DValue
	{
		get => Values.Read( "DValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "DValue", Json.ToNode( value ) );
	}
}

public sealed class CircuitListDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.index" ), Range( 1, 1024 )]
	public int Index
	{
		get => Values.Read( "Index" ) is { } node ? Json.FromNode<int>( node ) : 1;
		set => Values.Write( "Index", Json.ToNode( value ) );
	}
}

public sealed class CircuitRandomDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.minimum" )]
	public float Min
	{
		get => Values.Read( "Min" ) is { } node ? Json.FromNode<float>( node ) : 0;
		set => Values.Write( "Min", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.maximum" )]
	public float Max
	{
		get => Values.Read( "Max" ) is { } node ? Json.FromNode<float>( node ) : 100;
		set => Values.Write( "Max", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.whole" )]
	public bool Whole
	{
		get => Values.Read( "Whole" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Whole", Json.ToNode( value ) );
	}
}

public sealed class CircuitRemapDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.in_min" )]
	public float InMin
	{
		get => Values.Read( "InMin" ) is { } node ? Json.FromNode<float>( node ) : 0;
		set => Values.Write( "InMin", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.in_max" )]
	public float InMax
	{
		get => Values.Read( "InMax" ) is { } node ? Json.FromNode<float>( node ) : 100;
		set => Values.Write( "InMax", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.out_min" )]
	public float OutMin
	{
		get => Values.Read( "OutMin" ) is { } node ? Json.FromNode<float>( node ) : 0;
		set => Values.Write( "OutMin", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.out_max" )]
	public float OutMax
	{
		get => Values.Read( "OutMax" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "OutMax", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.clamp" )]
	public bool Clamp
	{
		get => Values.Read( "Clamp" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Clamp", Json.ToNode( value ) );
	}
}

public sealed class CircuitSmoothDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.speed" )]
	public float Speed
	{
		get => Values.Read( "Speed" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "Speed", Json.ToNode( value ) );
	}
}

public sealed class CircuitLookAtDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.flat" )]
	public bool Flat
	{
		get => Values.Read( "Flat" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "Flat", Json.ToNode( value ) );
	}
}

public sealed class CircuitSequencerDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.steps" ), Range( 1, 8 )]
	public int Steps
	{
		get => Values.Read( "Steps" ) is { } node ? Json.FromNode<int>( node ) : 4;
		set => Values.Write( "Steps", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.seconds" ), Range( 0.02f, 3600 )]
	public float Seconds
	{
		get => Values.Read( "Seconds" ) is { } node ? Json.FromNode<float>( node ) : 1;
		set => Values.Write( "Seconds", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.loop" )]
	public bool Loop
	{
		get => Values.Read( "Loop" ) is { } node ? Json.FromNode<bool>( node ) : true;
		set => Values.Write( "Loop", Json.ToNode( value ) );
	}
}

public sealed class CircuitOnChangeDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.seconds" ), Range( 0, 60 )]
	public float Seconds
	{
		get => Values.Read( "Seconds" ) is { } node ? Json.FromNode<float>( node ) : 0.1f;
		set => Values.Write( "Seconds", Json.ToNode( value ) );
	}
}

public sealed class CircuitMagnetDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.multiple" )]
	public bool Multiple
	{
		get => Values.Read( "Multiple" ) is { } node ? Json.FromNode<bool>( node ) : false;
		set => Values.Write( "Multiple", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.pickup_limit" )]
	public int Limit
	{
		get => Values.Read( "Limit" ) is { } node ? Json.FromNode<int>( node ) : 4;
		set => Values.Write( "Limit", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.range" )]
	public float Range
	{
		get => Values.Read( "Range" ) is { } node ? Json.FromNode<float>( node ) : 96;
		set => Values.Write( "Range", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.strength" )]
	public float Strength
	{
		get => Values.Read( "Strength" ) is { } node ? Json.FromNode<float>( node ) : 2000;
		set => Values.Write( "Strength", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.throw_speed" ), Range( 0, 4000 )]
	public float ThrowSpeed
	{
		get => Values.Read( "ThrowSpeed" ) is { } node ? Json.FromNode<float>( node ) : 1000;
		set => Values.Write( "ThrowSpeed", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.toggle" )]
	public bool ToggleOn
	{
		get => Values.Read( "ToggleOn" ) is { } node && Json.FromNode<bool>( node );
		set => Values.Write( "ToggleOn", Json.ToNode( value ) );
	}
}

/// <summary>What A and B hold while nothing is wired to them.</summary>
public sealed class CircuitTypedPairDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.a" )]
	public string AValue
	{
		get => Values.Read( "AValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "AValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.b" )]
	public string BValue
	{
		get => Values.Read( "BValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "BValue", Json.ToNode( value ) );
	}
}

/// <summary>Clamp's typed limits.</summary>
public sealed class CircuitClampDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.value" )]
	public string ValueValue
	{
		get => Values.Read( "ValueValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "ValueValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.minimum" )]
	public string MinValue
	{
		get => Values.Read( "MinValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "MinValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.maximum" )]
	public string MaxValue
	{
		get => Values.Read( "MaxValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "MaxValue", Json.ToNode( value ) );
	}
}

/// <summary>Scale's typed factor.</summary>
public sealed class CircuitVectorScaleDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.vector" )]
	public string VectorValue
	{
		get => Values.Read( "VectorValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "VectorValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.scale" )]
	public string ScaleValue
	{
		get => Values.Read( "ScaleValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "ScaleValue", Json.ToNode( value ) );
	}
}

/// <summary>A vector's typed parts.</summary>
public sealed class CircuitVectorComposeDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.x" )]
	public string XValue
	{
		get => Values.Read( "XValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "XValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.y" )]
	public string YValue
	{
		get => Values.Read( "YValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "YValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.z" )]
	public string ZValue
	{
		get => Values.Read( "ZValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "ZValue", Json.ToNode( value ) );
	}
}

/// <summary>An angle's typed parts.</summary>
public sealed class CircuitAngleComposeDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.pitch" )]
	public string PitchValue
	{
		get => Values.Read( "PitchValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "PitchValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.yaw" )]
	public string YawValue
	{
		get => Values.Read( "YawValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "YawValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.roll" )]
	public string RollValue
	{
		get => Values.Read( "RollValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "RollValue", Json.ToNode( value ) );
	}
}

/// <summary>The typed text to search for.</summary>
public sealed class CircuitStringFindDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.text" )]
	public string TextValue
	{
		get => Values.Read( "TextValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "TextValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.search" )]
	public string SearchValue
	{
		get => Values.Read( "SearchValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "SearchValue", Json.ToNode( value ) );
	}
}

/// <summary>The typed text to find and its replacement.</summary>
public sealed class CircuitStringReplaceDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.text" )]
	public string TextValue
	{
		get => Values.Read( "TextValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "TextValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.find" )]
	public string FindValue
	{
		get => Values.Read( "FindValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "FindValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.with" )]
	public string WithValue
	{
		get => Values.Read( "WithValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "WithValue", Json.ToNode( value ) );
	}
}

/// <summary>The typed start and length.</summary>
public sealed class CircuitStringSubstringDraft : CircuitPartSettings
{
	[Property, Title( "#circuit.setting.text" )]
	public string TextValue
	{
		get => Values.Read( "TextValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "TextValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.start" )]
	public string StartValue
	{
		get => Values.Read( "StartValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "StartValue", Json.ToNode( value ) );
	}

	[Property, Title( "#circuit.setting.length" )]
	public string LengthValue
	{
		get => Values.Read( "LengthValue" ) is { } node ? Json.FromNode<string>( node ) : "";
		set => Values.Write( "LengthValue", Json.ToNode( value ) );
	}
}
