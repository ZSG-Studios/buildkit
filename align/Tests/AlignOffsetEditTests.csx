using Sandbox.UI;

public static class AlignOffsetEditTests
{
	static readonly AlignOffsetEditProbe run = new();

	public static string Run() => AlignOffsetEditProbe.RunSliders();
	public static string Begin() => run.Begin();
	public static string Advance() => run.Advance();
	public static void Cleanup() => run.Cleanup();
}

public sealed class AlignOffsetEditProbe
{
	GameObject holder;
	AlignOffsetPanel panel;
	AlignTool tool;
	AlignCheck check;
	int stage;

	// Supported by the ordinary synchronous addon runner.
	public static string RunSliders()
	{
		var owner = new GameObject( false, "bk_align_offset_slider_test" );
		AlignOffsetPanel view = null;
		try
		{
			var target = owner.AddComponent<AlignTool>( false );
			view = new AlignOffsetPanel();
			view.Bind( target );
			var result = new AlignCheck();
			CheckFreeSliders( result, view, target );
			return result.Result();
		}
		finally
		{
			view?.Delete( true );
			owner.DestroyImmediate();
		}
	}

	// Keep the script load mounted. Call Advance after at least one UI frame per step.
	public string Begin()
	{
		Cleanup();
		try
		{
			holder = new GameObject( true, "bk_align_offset_event_test" );
			tool = holder.AddComponent<AlignTool>( false );
			holder.Flags |= GameObjectFlags.NotSaved;
			var screen = holder.AddComponent<ScreenPanel>();
			var root = screen.GetPanel();
			if ( root is null ) throw new System.Exception( "Fixture screen did not create its panel." );

			panel = root.AddChild<AlignOffsetPanel>();
			panel.Bind( tool );
			check = new AlignCheck();
			QueueText( "x", 267.25f, "onsubmit" );
			return "pending: submit";
		}
		catch
		{
			Cleanup();
			throw;
		}
	}

	public string Advance()
	{
		if ( panel is null ) return "fail: no offset event fixture";
		try
		{
			if ( stage == 0 )
			{
				check.Equal( 267.25f, tool.OffsetPosition.x, "typed X commits through submit" );
				check.Equal( 267.25f, Slider( panel, "x" ).Value, "thumb follows the typed X value" );
				QueueText( "yaw", 22.75f, "onblur" );
				stage = 1;
				return "pending: blur";
			}
			if ( stage == 1 )
			{
				check.Equal( 22.75f, tool.OffsetAngles.yaw, "typed yaw commits through blur" );
				Click( Find( panel, "grid-lock" ) );
				stage = 2;
				return "pending: lock";
			}
			if ( stage == 2 )
			{
				var lockedButton = (UIButton)Find( panel, "grid-lock" );
				check.True( tool.GridLock, "lock sets tool GridLock" );
				check.Equal( "lock", lockedButton.Icon, "locked button icon" );
				check.True( lockedButton.HasClass( "grid-locked" ), "locked button style class" );
				check.Equal( 264f, tool.OffsetPosition.x, "lock snaps the full-range X value" );
				check.Equal( 30f, tool.OffsetAngles.yaw, "lock snaps existing yaw" );
				Click( Find( Find( panel, "move-grid" ), "increase" ) );
				stage = 3;
				return "pending: move step";
			}
			if ( stage == 3 )
			{
				check.Equal( 16f, tool.MoveGrid, "move step button changes move grid" );
				check.Equal( 15f, tool.TurnGrid, "move step preserves turn grid" );
				check.Equal( 272f, tool.OffsetPosition.x, "new move grid applies immediately" );
				Click( Find( Find( panel, "turn-grid" ), "decrease" ) );
				stage = 4;
				return "pending: turn step";
			}
			if ( stage == 4 )
			{
				check.Equal( 10f, tool.TurnGrid, "turn step button changes turn grid" );
				check.Equal( 16f, tool.MoveGrid, "turn step preserves move grid" );
				check.Equal( 10f, Slider( panel, "yaw" ).Step, "turn step updates the bound slider" );
				QueueText( "yaw", -14f, "onsubmit" );
				stage = 5;
				return "pending: locked yaw";
			}
			if ( stage == 5 )
			{
				check.Equal( -10f, tool.OffsetAngles.yaw, "edited yaw uses the newly selected turn grid" );
				Click( Find( panel, "zero" ) );
				stage = 6;
				return "pending: reset";
			}
			if ( stage == 6 )
			{
				check.Equal( Vector3.Zero, tool.OffsetPosition, "reset clears offsets" );
				check.Equal( new Angles( 0f, 0f, 0f ), tool.OffsetAngles, "reset clears angles" );
				check.Equal( 0f, Slider( panel, "x" ).Value, "reset updates X slider" );
				check.Equal( (0f).ToString(), ((TextEntry)Find( Find( panel, "axis-yaw" ), "axis-value" )).Text, "reset updates yaw field" );
				check.True( tool.GridLock, "reset preserves lock" );
				Click( Find( panel, "grid-lock" ) );
				stage = 7;
				return "pending: unlock";
			}

			var unlockedButton = (UIButton)Find( panel, "grid-lock" );
			check.True( !tool.GridLock, "unlock clears tool GridLock" );
			check.Equal( "lock_open", unlockedButton.Icon, "unlocked button icon" );
			check.True( !unlockedButton.HasClass( "grid-locked" ), "unlock clears button style class" );
			check.Equal( 16f, tool.MoveGrid, "reset and unlock preserve move step" );
			check.Equal( 10f, tool.TurnGrid, "reset and unlock preserve turn step" );
			CheckFreeSliders( check, panel, tool );
			var failures = check.Result();
			Cleanup();
			return failures == "" ? "pass" : failures;
		}
		catch
		{
			Cleanup();
			throw;
		}
	}

	public void Cleanup()
	{
		panel?.Delete( true );
		if ( holder.IsValid() ) holder.DestroyImmediate();
		panel = null;
		holder = null;
		tool = null;
		check = null;
		stage = 0;
	}

	static void CheckFreeSliders( AlignCheck result, AlignOffsetPanel view, AlignTool target )
	{
		var move = Slider( view, "x" );
		result.Equal( -512f, move.Min, "minimum movement" );
		result.Equal( 512f, move.Max, "maximum movement" );
		result.Equal( 0.125f, move.Step, "fine movement step" );
		result.Equal( 512f, move.TickStep, "centre tick at zero" );
		target.OffsetPosition = new Vector3( 513f, -513f, 128.25f );
		view.Tick();
		view.Tick();
		result.Equal( 512f, target.OffsetPosition.x, "positive hard limit survives slider refresh" );
		result.Equal( -512f, target.OffsetPosition.y, "negative hard limit survives slider refresh" );
		result.Equal( 128.25f, target.OffsetPosition.z, "precise Z preset" );
		result.Equal( 512f, move.Value, "thumb matches the positive endpoint" );
		result.Equal( -512f, Slider( view, "y" ).Value, "thumb matches the negative endpoint" );
		var z = Slider( view, "z" );
		result.Equal( 128.25f, z.Value, "Z thumb reflects preset precision" );
		z.Value = -512f;
		view.Tick();
		result.Equal( -512f, target.OffsetPosition.z, "drag to negative endpoint" );
		z.Value = 512f;
		view.Tick();
		result.Equal( 512f, target.OffsetPosition.z, "drag to positive endpoint" );
		z.Value = 128.25f;
		view.Tick();
		var field = (TextEntry)Find( Find( view, "axis-x" ), "axis-value" );
		result.Equal( (512f).ToString(), field.Text, "field matches the thumb at the limit" );
		move.Value = -511.875f;
		view.Tick();
		result.Equal( -511.875f, target.OffsetPosition.x, "bound X slider keeps unlocked precision" );
		result.Equal( -512f, target.OffsetPosition.y, "moving X preserves Y at the limit" );
		result.Equal( 128.25f, target.OffsetPosition.z, "moving X preserves precise Z" );

		var turn = Slider( view, "yaw" );
		result.Equal( -180f, turn.Min, "minimum rotation" );
		result.Equal( 180f, turn.Max, "maximum rotation" );
		result.Equal( 0.125f, turn.Step, "fine rotation step" );
		result.Equal( 180f, turn.TickStep, "centre tick at zero" );
		turn.Value = 23.125f;
		view.Tick();
		result.Equal( 23.125f, target.OffsetAngles.yaw, "bound yaw slider keeps unlocked precision" );
		result.Equal( -511.875f, target.OffsetPosition.x, "yaw slider preserves X" );
		target.MoveGrid = 32f;
		target.GridLock = true;
		view.Tick();
		result.Equal( 32f, move.Step, "locked slider uses the movement grid" );
		result.Equal( 512f, move.Max, "grid still reaches the positive endpoint" );
		result.Equal( -512f, move.Min, "grid still reaches the negative endpoint" );
		move.Value = 480f;
		view.Tick();
		result.Equal( 480f, target.OffsetPosition.x, "locked slider reaches one grid step below maximum" );
	}

	void QueueText( string axis, float value, string eventName )
	{
		var field = (TextEntry)Find( Find( panel, "axis-" + axis ), "axis-value" );
		field.Text = value.ToString();
		field.CreateEvent( eventName, null, null );
	}

	static void Click( Panel button )
	{
		button.CreateEvent( "onclick", null, null );
	}

	static SliderControl Slider( Panel view, string axis )
	{
		return (SliderControl)Find( Find( view, "axis-" + axis ), "axis-slider" );
	}

	static Panel Find( Panel parent, string className )
	{
		foreach ( var child in parent.Descendants )
			if ( child.HasClass( className ) ) return child;
		throw new System.Exception( "Missing offset control " + className );
	}
}
