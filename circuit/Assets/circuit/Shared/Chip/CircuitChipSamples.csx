/// <summary>
/// The sample programs offered in the Chip editor include a counter, a
/// spinning hologram, a chat command and voice controls.
/// </summary>
public static class CircuitChipSamples
{
	/// <summary>
	/// The ports <see cref="Counter"/> declares (checked by the tests against the compiler).
	/// </summary>
	public const string CounterPorts = "in:Up:number in:Down:number in:Reset:number out:Count:number";

	/// <summary>
	/// Counts presses of Up and Down; Reset sets it back to 0. New chips start with this program.
	/// </summary>
	public const string Counter = @"@name Counter
@inputs Up Down Reset
@outputs Count

# ~Up is true when this run happened because Up changed.
if (~Up & Up) { Count++ }
if (~Down & Down) { Count-- }
if (~Reset & Reset) { Count = 0 }
";

	/// <summary>
	/// A blue cube hologram spinning above the chip, Speed degrees a second (90 when unwired).
	/// </summary>
	public const string Spinner = @"@name Hologram Spinner
@inputs Speed
@outputs Angle
@persist Height

if (first()) {
    Height = 40
    holoCreate(1, entity():pos() + vec(0, 0, Height), vec(0.5, 0.5, 0.5), ang(), vec(0, 150, 255), ""cube"")
    runOnTick(1)
}

Angle = (Angle + (Speed ?: 90) * tickInterval()) % 360
holoPos(1, entity():pos() + vec(0, 0, Height))
holoAng(1, ang(0, Angle, 0))
";

	/// <summary>
	/// Chat commands from the chip's owner: !on and !off switch Light, !say copies the rest of the
	/// line to Said. The commands are hidden from chat.
	/// </summary>
	public const string Chat = @"@name Chat Command
@outputs Light Said:string

event chat(Who:entity, Text:string, Team:number) {
    if (Who != owner()) { exit() }

    local Words = Text:lower():explode("" "")
    switch (Words[1, string]) {
        case ""!on"",
            Light = 1
            hideChat(1)
            print(""Light on"")
            break
        case ""!off"",
            Light = 0
            hideChat(1)
            print(""Light off"")
            break
        case ""!say"",
            Said = Text:sub(6)
            hideChat(1)
            break
    }
}
";

	/// <summary>Requests go through the microphone and speaker inputs. Consent stays local.</summary>
	public const string Voice = @"@name Voice Controls
@inputs Mic:entity Pulse StartListening StartRecording StartPlayback Halt Erase
@outputs Source:entity Listen Record Play Stop Clear Command Matched

# Wire microphone Source to Mic and Matched to Pulse.
# Send Source and Play to the speaker, Listen and Record to the microphone.
# Wire Stop and Clear to both. Each start still requires local approval.
Source = Mic
Stop = Halt
Clear = Erase
Listen = StartListening & !Stop & !Clear
Record = StartRecording & !Listen & !Stop & !Clear
Play = StartPlayback & !Stop & !Clear

# Pulse changes wake the chip. Only configured command numbers are available.
Command = Mic:voiceCommand()
Matched = Pulse & Mic:voiceMatched(1)
";

	/// <summary>
	/// The samples by name, in menu order.
	/// </summary>
	public static readonly string[] Names = { "Counter", "Hologram Spinner", "Chat Command", "Voice Controls" };

	// Keep the sample source available to existing programs and compiler tests.
	public static bool Disabled( string name ) => !CircuitVoice.Available() && name == "Voice Controls";

	/// <summary>
	/// The source of sample <paramref name="name"/>, or null.
	/// </summary>
	public static string Find( string name )
	{
		switch ( name )
		{
			case "Counter": return Counter;
			case "Hologram Spinner": return Spinner;
			case "Chat Command": return Chat;
			case "Voice Controls": return Voice;
			default: return null;
		}
	}
}
