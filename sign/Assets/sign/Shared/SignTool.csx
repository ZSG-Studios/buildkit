using Sandbox.UI;

/// <summary>
/// Place text screens. Primary places on a surface (or welds to a prop), secondary writes the
/// current settings onto the aimed screen, reload copies a screen's settings into the tool.
/// The host checks and does everything (Server/SignServerHost.server.csx).
/// </summary>
[Title( "#sign.tool.name" )]
[Icon( "subtitles" )]
[ClassName( "sign" )]
[Group( "#tool.group.tools" )]
public sealed class SignTool : ToolMode, ICustomSettingsSheet
{
	/// <summary>Everything the next screen will show (see <see cref="SignDesign"/>).</summary>
	[Property, Title( "#sign.setting.design" )]
	public string Design { get; set; } = SignDesign.Default().Write();

	public override string Description => "#sign.tool.description";

	string parsedFrom;
	SignDesign parsed;
	SignView preview;

	/// <summary>The settings as a design. A string that isn't one reads as the default.</summary>
	public SignDesign Current()
	{
		if ( parsedFrom == Design && parsed is not null ) return parsed;
		parsedFrom = Design;
		parsed = SignDesign.Read( Design ) ?? SignDesign.Default();
		return parsed;
	}

	/// <summary>A copy of the design to change and hand to <see cref="Store"/>.</summary>
	public SignDesign Editable() => SignDesign.Read( Current().Write() ) ?? SignDesign.Default();

	public void Store( SignDesign design ) => Design = design.Clamp().Write();

	protected override void OnStart()
	{
		base.OnStart();
		actions = !IsProxy;
		// Last: code after a load may still run in the old script generation.
		SignExtenderLoader.Load();
	}

	// Overrides, not RegisterAction: a callback the engine holds dies at a script reload.
	bool actions;

	public override string PrimaryAction => actions && Allowed() ? "#sign.hint.place" : null;
	public override string SecondaryAction => actions && Allowed() && Aimed().IsValid() ? "#sign.hint.update" : null;
	public override string ReloadAction => actions && Allowed() && Aimed().IsValid() ? "#sign.hint.copy" : null;

	static bool Allowed() => SignGameItems.Allows( "sign" );

	/// <summary>The screen under the crosshair, or null.</summary>
	SignScreen Aimed()
	{
		var select = TraceSelect();
		return select.IsValid() ? Find( select.GameObject ) : null;
	}

	/// <summary>The screen <paramref name="go"/> belongs to, or null.</summary>
	public static SignScreen Find( GameObject go ) => go.IsValid() ? go.Components.Get<SignScreen>( FindMode.EverythingInSelfAndAncestors ) : null;

	public override void OnControl()
	{
		if ( !Allowed() )
		{
			IsValidState = false;
			preview?.Close();
			return;
		}

		var select = TraceSelect();
		var design = Current();
		IsValidState = select.IsValid() && design.HasText() && OwnableExtensions.HasAccess( select.GameObject, Connection.Local );

		var screen = select.IsValid() ? Find( select.GameObject ) : null;
		if ( select.IsValid() && !screen.IsValid() )
		{
			var hit = select.WorldTransform();
			var pose = SignLayout.Pose( hit.Position, hit.Rotation.Forward, Player.EyeTransform.ForwardRay.Forward );
			preview ??= new SignView();
			preview.Draw( GameObject, pose, design, Design, null, SignLook.Ghost( IsValidState ) );
		}
		else
		{
			preview?.Close();
		}

		base.OnControl();
		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) OnPlace();
		if ( Input.Pressed( "attack2" ) ) OnUpdateScreen();
		if ( Input.Pressed( "reload" ) ) OnCopy();
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		preview?.Close();
	}

	void OnPlace()
	{
		var select = TraceSelect();
		if ( !Allowed() || !select.IsValid() || Find( select.GameObject ).IsValid() ) return;

		var hit = select.WorldTransform();
		Place( select.GameObject, hit.Position, hit.Rotation.Forward, Player.EyeTransform.ForwardRay.Forward, Design );
		ShootEffects( select );
	}

	void OnUpdateScreen()
	{
		var select = TraceSelect();
		if ( !Allowed() || !select.IsValid() || !Find( select.GameObject ).IsValid() ) return;

		Apply( select.GameObject, Design );
		ShootEffects( select );
	}

	void OnCopy()
	{
		var screen = Aimed();
		var design = screen.IsValid() ? screen.Current() : null;
		if ( !Allowed() || design is null ) return;

		Design = design.Write();
		ShootEffects( TraceSelect() );
	}

	/// <summary>Owner → host: place a screen at a point on <paramref name="target"/>.</summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Place( GameObject target, Vector3 position, Vector3 normal, Vector3 viewForward, string design )
	{
		var request = new SignRequest { Caller = Rpc.Caller, Target = target, Position = position, Normal = normal, ViewForward = viewForward, Design = design };
		Answer( request.Caller, ActPlace( request ) );
	}

	/// <summary>Owner → host: write a design onto the aimed screen.</summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Apply( GameObject target, string design )
	{
		var request = new SignRequest { Caller = Rpc.Caller, Target = target, Design = design };
		Answer( request.Caller, ActUpdate( request ) );
	}

	static void Answer( Connection caller, SignResult result )
	{
		if ( !result.Ok() ) SignRefuse.Send( caller, result.Reason, result.Tokens );
	}

	/// <summary>Host: one place action, with the tool events, ownership check and undo entry.</summary>
	public SignResult ActPlace( SignRequest request )
	{
		if ( !FireToolAction( ToolInput.Primary ) ) return SignResult.Quiet();
		if ( !request.Target.IsValid() ) return SignResult.Refuse( "sign.refuse.no_target" );
		if ( !OwnableExtensions.HasAccess( request.Target, request.Caller ) ) return SignResult.Refuse( "sign.refuse.not_yours" );

		var result = SignHost.Hooks().Place( request );
		if ( !result.Ok() ) return result;

		AddUndoObject( result.Screen, "#sign.undo" );
		Track( result.Screen );
		FirePostToolAction( ToolInput.Primary );
		return result;
	}

	/// <summary>Host: one update action on an existing screen.</summary>
	public SignResult ActUpdate( SignRequest request )
	{
		if ( !FireToolAction( ToolInput.Secondary, updatingExisting: true ) ) return SignResult.Quiet();
		if ( !Find( request.Target ).IsValid() ) return SignResult.Refuse( "sign.refuse.no_screen" );
		if ( !OwnableExtensions.HasAccess( request.Target, request.Caller ) ) return SignResult.Refuse( "sign.refuse.not_yours" );

		var result = SignHost.Hooks().Update( request );
		if ( result.Ok() ) FirePostToolAction( ToolInput.Secondary );
		return result;
	}

	public void BuildSettingsSheet( Panel body )
	{
		if ( !Allowed() )
		{
			body.AddChild<Label>().Text = "#sign.refuse.unavailable";
			return;
		}
		body.AddChild<SignSheet>().Bind( this );
	}
}
