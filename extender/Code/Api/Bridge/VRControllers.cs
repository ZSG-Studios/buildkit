using System;
using Sandbox;
using Sandbox.VR;

namespace Buildkit.Extender;

/// <summary>
/// The player's VR controllers, which scripts cannot read from <c>Input.VR</c>. Local to this machine and read only,
/// apart from vibration. For hands, tracked objects and pointing at world panels scripts already have the engine's
/// <c>VRHand</c>, <c>VRTrackedObject</c>, <c>VRAnchor</c> and <c>WorldInput</c> components.
/// </summary>
public static class VRControllers
{
	/// <summary>Where the head is in the world. <c>Transform.Zero</c> outside VR.</summary>
	public static Transform Head => Input.VR?.Head ?? Transform.Zero;

	/// <summary>This frame's state of one controller. <c>IsValid</c> is false outside VR.</summary>
	public static VRControllerState Read( VRHand.HandSources hand )
	{
		var controller = hand == VRHand.HandSources.Left ? Input.VR?.LeftHand : Input.VR?.RightHand;
		if ( controller is null ) return default;

		return new VRControllerState
		{
			IsValid = true,
			IsHandTracked = controller.IsHandTracked,
			Transform = controller.Transform,
			AimTransform = controller.AimTransform,
			Trigger = controller.Trigger.Value,
			Grip = controller.Grip.Value,
			Joystick = controller.Joystick.Value,
			JoystickPress = new( controller.JoystickPress.IsPressed, controller.JoystickPress.WasPressed ),
			ButtonA = new( controller.ButtonA.IsPressed, controller.ButtonA.WasPressed ),
			ButtonB = new( controller.ButtonB.IsPressed, controller.ButtonB.WasPressed )
		};
	}

	/// <summary>Play one of the engine's haptic effects on a controller. Does nothing outside VR.</summary>
	public static void TriggerHaptics( VRHand.HandSources hand, VRHapticEffect effect, float lengthScale = 1f, float frequencyScale = 1f, float amplitudeScale = 1f )
	{
		var controller = hand == VRHand.HandSources.Left ? Input.VR?.LeftHand : Input.VR?.RightHand;
		if ( controller is null ) return;

		var pattern = effect switch
		{
			VRHapticEffect.SoftImpact => HapticEffect.SoftImpact,
			VRHapticEffect.HardImpact => HapticEffect.HardImpact,
			_ => HapticEffect.Rumble
		};

		// The engine throws from its own update on a frequency or amplitude out of range, so both are clamped.
		static float Clamp( float value, float max ) => float.IsFinite( value ) ? Math.Clamp( value, 0f, max ) : 0f;
		controller.TriggerHaptics( pattern, Clamp( lengthScale, 5f ), Clamp( frequencyScale, 320f ), Clamp( amplitudeScale, 1f ) );
	}

	/// <summary>Stop all vibration on both controllers.</summary>
	public static void StopAllHaptics()
	{
		Input.VR?.LeftHand?.StopAllHaptics();
		Input.VR?.RightHand?.StopAllHaptics();
	}
}

/// <summary>The engine's haptic effects of the same names.</summary>
public enum VRHapticEffect
{
	SoftImpact,
	HardImpact,
	Rumble
}

/// <summary>A button this frame and in the frame before, as the engine's <c>DigitalInput</c>.</summary>
public readonly record struct VRButton( bool IsPressed, bool WasPressed );

/// <summary>One controller, with the names the engine's <c>VRController</c> uses.</summary>
public readonly record struct VRControllerState
{
	public bool IsValid { get; init; }
	public bool IsHandTracked { get; init; }
	public Transform Transform { get; init; }
	public Transform AimTransform { get; init; }
	public float Trigger { get; init; }
	public float Grip { get; init; }
	public Vector2 Joystick { get; init; }
	public VRButton JoystickPress { get; init; }
	public VRButton ButtonA { get; init; }
	public VRButton ButtonB { get; init; }
}
