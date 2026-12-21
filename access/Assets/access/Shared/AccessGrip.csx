// Per-instance rest samples in hold_R coordinates. Rotate each original link about its joint,
// carrying its children along without stretching them or feeding last frame back into this one.
public sealed class AccessDigit
{
	string a;
	string b;
	string c;
	Transform first;
	Transform second;
	Transform tip;
	int rootIndex;
	int midIndex;
	int tipIndex;
	bool valid;

	public bool Bind( SkinnedModelRenderer driver, Transform hold, string name )
	{
		a = "finger_" + name + "_0_R";
		b = "finger_" + name + "_1_R";
		c = "finger_" + name + "_2_R";
		var one = driver.GetBoneObject( a );
		var two = driver.GetBoneObject( b );
		var three = driver.GetBoneObject( c );
		valid = one.IsValid() && two.IsValid() && three.IsValid();
		if ( !valid ) return false;
		rootIndex = driver.Model.Bones.GetBone( a ).Index;
		midIndex = driver.Model.Bones.GetBone( b ).Index;
		tipIndex = driver.Model.Bones.GetBone( c ).Index;
		first = hold.ToLocal( one.WorldTransform );
		second = hold.ToLocal( two.WorldTransform );
		tip = hold.ToLocal( three.WorldTransform );
		var l0 = (second.Position - first.Position).Length;
		var l1 = (tip.Position - second.Position).Length;
		return first.Position.Length < 8f && second.Position.Length < 8f && tip.Position.Length < 8f &&
			l0 > 0.1f && l0 < 3f && l1 > 0.1f && l1 < 3f;
	}

	public void Pose( SkinnedModelRenderer driver, Transform hold, float baseAngle, float midAngle, float tipAngle, float sweep )
	{
		var side = Rotation.FromRoll( sweep );
		var r0 = side * Rotation.FromYaw( baseAngle );
		var r1 = side * Rotation.FromYaw( midAngle );
		var r2 = side * Rotation.FromYaw( tipAngle );
		var p0 = first.Position;
		var p1 = p0 + r0 * (second.Position - p0);
		var p2 = p1 + r1 * (tip.Position - second.Position);
		driver.SceneModel.SetBoneOverride( rootIndex, hold.ToWorld( new Transform( p0, r0 * first.Rotation, first.Scale ) ) );
		driver.SceneModel.SetBoneOverride( midIndex, hold.ToWorld( new Transform( p1, r1 * second.Rotation, second.Scale ) ) );
		driver.SceneModel.SetBoneOverride( tipIndex, hold.ToWorld( new Transform( p2, r2 * tip.Rotation, tip.Scale ) ) );
	}
}

/// <summary>Local Access view only. Animation has no effect on the eye ray, authority or door timing.</summary>
public sealed class AccessGrip
{
	SkinnedModelRenderer rig;
	SkinnedModelRenderer hands;
	Vector3 rest;
	Rotation baseRotation;
	double equipped;
	double changed;
	bool held;
	float origin;
	float blend;
	float phase;

	static float Ease( double elapsed, float duration )
	{
		var t = Math.Clamp( (float)elapsed / duration, 0f, 1f );
		return t * t * (3f - 2f * t);
	}

	readonly AccessDigit thumb = new();
	readonly AccessDigit index = new();
	readonly AccessDigit middle = new();
	readonly AccessDigit ring = new();
	readonly AccessDigit pinky = new();
	bool ready;

	bool Bind( Transform hold )
	{
		return thumb.Bind( rig, hold, "thumb" ) && index.Bind( rig, hold, "index" ) &&
			middle.Bind( rig, hold, "middle" ) && ring.Bind( rig, hold, "ring" ) && pinky.Bind( rig, hold, "pinky" );
	}

	public float Blend => blend;
	public bool Ready => ready;

	public void Clear()
	{
		ready = false;
		if ( rig.IsValid() && rig.SceneModel is not null ) rig.SceneModel.ClearBoneOverrides();
		if ( rig.IsValid() ) { rig.LocalPosition = rest; rig.LocalRotation = baseRotation; }
		if ( hands.IsValid() ) { hands.LocalPosition = rest; hands.LocalRotation = baseRotation; }
		rig = null;
		hands = null;
		held = false;
		origin = 0f;
		blend = 0f;
		phase = 0f;
	}

	public void Draw( SkinnedModelRenderer driver, SkinnedModelRenderer arms, ModelRenderer item,
		bool electronic, bool active, int percent )
	{
		if ( !driver.IsValid() || !arms.IsValid() || !item.IsValid() ) { Clear(); return; }
		var now = Time.NowDouble;
		if ( driver != rig || hands != arms )
		{
			Clear();
			rig = driver;
			hands = arms;
			rest = driver.LocalPosition;
			baseRotation = driver.LocalRotation;
			equipped = now;
			changed = now;
		}
		if ( active != held )
		{
			origin = blend;
			changed = now;
			held = active;
		}

		var t = Ease( now - changed, held ? 0.21f : 0.18f );
		blend = held ? origin + (1f - origin) * t : origin * (1f - t);
		if ( held ) phase = (float)(now - changed);
		var draw = 1f - Ease( now - equipped, 0.29f );
		var stroke = MathF.Sin( phase * (electronic ? 7.5f : 10.5f) );
		var tap = MathF.Max( 0f, stroke );
		var pressure = tap * tap * blend;
		// Pivot around the wrist. The model, hand and arm stay together through draw, use and recovery.
		var pitch = electronic ? -4f * blend + 0.65f * pressure : blend * (5f + 1.8f * stroke);
		var yaw = electronic ? 5f * blend : -2.5f * blend;
		var roll = electronic ? 5f * blend : 4f * stroke * blend;
		var turn = Rotation.From( pitch + 4f * draw, yaw, roll - 4f * draw );
		var shift = electronic ? new Vector3( 0.3f, 1.8f, 1.1f ) : new Vector3( 0.35f + 0.28f * stroke, 0.8f, 0.55f );
		var pivot = new Vector3( 14f, -8f, -12f );
		var offset = rest + pivot - turn * pivot + shift * blend - Vector3.Up * (3.5f * draw);
		driver.LocalRotation = turn * baseRotation;
		driver.LocalPosition = offset;
		arms.LocalRotation = driver.LocalRotation;
		arms.LocalPosition = offset;
		var parent = item.GameObject.Parent;
		if ( driver.SceneModel is null || !parent.IsValid() ) return;
		var hold = parent.WorldTransform;
		if ( now - equipped < 0.3 ) return;
		if ( !ready ) ready = Bind( hold );
		if ( !ready ) return;
		hold = driver.WorldTransform.ToLocal( hold );
		if ( hold.Position.Length > 48f ) return;
		if ( electronic )
		{
			// Support the slab on spread fingertips. Thumb lifts, reaches and presses at the lower bezel.
			var relax = 4f * draw - 2f * blend;
			index.Pose( rig, hold, -43f - relax, -136f - relax, -177f, -3f );
			middle.Pose( rig, hold, -57f - relax, -150f - relax, -188f, 0f );
			ring.Pose( rig, hold, -66f - relax, -151f - relax, -189f, 2f );
			pinky.Pose( rig, hold, -80f - relax, -141f - relax, -168f, 6f );
			var lift = 4f * blend - 4f * pressure;
			thumb.Pose( rig, hold, 29f + lift, 26f + lift, 14f - 3f * pressure, -3f + 10f * blend );
		}
		else
		{
			// Wrap the fingertips along the broad cheek of the handle, with the thumb
			// above the index. Keep the grip stable as the wrist turns.
			var guide = hold.ToWorld( new Transform( new Vector3( 0.44f, -0.2f, 0.57f ), Rotation.Identity ) );
			index.Pose( rig, guide, -2f + 2f * pressure, -34f + 2f * pressure, -46f + 3f * pressure, -3f - 3f * blend );
			middle.Pose( rig, guide, -2f, -23f, -37f, 0f );
			ring.Pose( rig, guide, -5f, -24f, -30f, 1f );
			pinky.Pose( rig, guide, -9f, -21f, -26f, 1f );
			thumb.Pose( rig, guide, 11f, 16f, 15f, -4f );
		}
	}
}
