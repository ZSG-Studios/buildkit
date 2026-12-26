using Sandbox.UI;

/// <summary>
/// Changes how a prop's material looks. Primary applies the settings, secondary copies them from the
/// aimed prop, reload puts the original back. The aimed prop previews the settings for you alone.
/// </summary>
[Title( "#surface.tool.name" )]
[Icon( "format_paint" )]
[ClassName( "surface" )]
[Group( "#tool.group.render" )]
public sealed class SurfaceTool : ToolMode
{
	[Property, Title( "#surface.setting.preview" ), Description( "#surface.tip.preview" ), Group( "#surface.group.apply" ), Order( 0 )]
	public bool Preview { get; set; } = true;

	/// <summary>The material slot to change, -1 for all.</summary>
	[Property, Range( -1, 15 ), Step( 1 ), Title( "#surface.setting.slot" ), Description( "#surface.tip.slot" ), Group( "#surface.group.apply" ), Order( 1 )]
	public int Slot { get; set; } = -1;

	/// <summary>A material path or cloud ident; empty keeps the prop's own.</summary>
	[Property, ResourceSelect( Extension = "material", AllowPackages = true, Popup = true ), Title( "#surface.setting.path" ), Description( "#surface.tip.path" ), Group( "#surface.group.apply" ), Order( 2 )]
	public string MaterialPath { get; set; } = "";

	[Property, Title( "#surface.setting.tint" ), Description( "#surface.tip.tint" ), Group( "#surface.group.colour" ), Order( 10 )]
	public Color Tint { get; set; } = Color.White;

	[Property, Range( 0, 4 ), Step( 0.05f ), Title( "#surface.setting.brightness" ), Description( "#surface.tip.brightness" ), Group( "#surface.group.colour" ), Order( 11 )]
	public float Brightness { get; set; } = 1f;

	[Property, Range( 0.1f, 1 ), Step( 0.05f ), Title( "#surface.setting.opacity" ), Description( "#surface.tip.opacity" ), Group( "#surface.group.colour" ), Order( 12 )]
	public float Opacity { get; set; } = 1f;

	[Property, Title( "#surface.setting.scale" ), Description( "#surface.tip.scale" ), Group( "#surface.group.texture" ), Order( 20 )]
	public Vector2 Scale { get; set; } = Vector2.One;

	[Property, Title( "#surface.setting.offset" ), Description( "#surface.tip.offset" ), Group( "#surface.group.texture" ), Order( 21 )]
	public Vector2 Offset { get; set; }

	[Property, Title( "#surface.setting.scroll" ), Description( "#surface.tip.scroll" ), Group( "#surface.group.texture" ), Order( 22 )]
	public Vector2 Scroll { get; set; }

	[Property, Range( 0, 8 ), Step( 0.1f ), Title( "#surface.setting.gloss" ), Description( "#surface.tip.gloss" ), Group( "#surface.group.finish" ), Order( 30 )]
	public float Gloss { get; set; } = 1f;

	[Property, Title( "#surface.setting.use_metalness" ), Description( "#surface.tip.use_metalness" ), Group( "#surface.group.finish" ), Order( 31 )]
	public bool UseMetalness { get; set; }

	[Property, Range( 0, 1 ), Step( 0.05f ), Title( "#surface.setting.metalness" ), Description( "#surface.tip.metalness" ), Group( "#surface.group.finish" ), Order( 32 )]
	public float Metalness { get; set; }

	[Property, Range( 0, 1 ), Step( 0.05f ), Title( "#surface.setting.normal" ), Description( "#surface.tip.normal" ), Group( "#surface.group.finish" ), Order( 33 )]
	public float NormalStrength { get; set; } = 1f;

	/// <summary>A surface resource for footsteps and impacts; empty keeps the prop's own.</summary>
	[Property, ResourceSelect( Extension = "surface", Popup = true ), Title( "#surface.setting.footsteps" ), Description( "#surface.tip.footsteps" ), Group( "#surface.group.finish" ), Order( 34 )]
	public string SurfacePath { get; set; } = "";

	[Property, Range( 0, 6 ), Step( 0.25f ), Title( "#surface.setting.glow" ), Description( "#surface.tip.glow" ), Group( "#surface.group.glow" ), Order( 40 )]
	public float Glow { get; set; }

	[Property, Title( "#surface.setting.glow_color" ), Description( "#surface.tip.glow_color" ), Group( "#surface.group.glow" ), Order( 41 )]
	public Color GlowColor { get; set; } = Color.White;

	[Button( "#surface.button.reset" ), Description( "#surface.tip.reset" ), Group( "#surface.group.apply" ), Order( 3 )]
	public void ResetSettings()
	{
		Load( new SurfaceSettings() );
		SurfacePath = "";
		Slot = -1;
	}

	public override string Description => "#surface.tool.description";

	readonly SurfaceAim aim = new();

	// Overrides, not registered actions: a script reload drops the delegates a registration holds.
	bool actions;

	/// <summary>Whether this tool acts on its inputs yet.</summary>
	public bool Listening => actions;

	public override string PrimaryAction => Hint( "#surface.hint.apply" );
	public override string SecondaryAction => Hint( "#surface.hint.pick" );
	public override string ReloadAction => Hint( "#surface.hint.restore" );

	string Hint( string phrase ) => actions && SurfaceGameItems.Allows( "surface" ) ? phrase : null;

	protected override void OnStart()
	{
		base.OnStart();
		actions = !IsProxy;
	}

	protected override void OnDisabled()
	{
		aim.Clear();
		base.OnDisabled();
	}

	/// <summary>The settings the panel holds now.</summary>
	public SurfaceSettings Settings() => new SurfaceSettings
	{
		Material = SurfaceText.Path( MaterialPath ),
		Tint = Tint,
		Brightness = Brightness,
		Scale = Scale,
		Offset = Offset,
		Scroll = Scroll,
		Gloss = Gloss,
		UseMetalness = UseMetalness,
		Metalness = Metalness,
		NormalStrength = NormalStrength,
		Glow = Glow,
		GlowColor = GlowColor,
		Opacity = Opacity
	};

	/// <summary>Put settings into the panel.</summary>
	public void Load( SurfaceSettings settings )
	{
		MaterialPath = settings.Material;
		Tint = settings.Tint;
		Brightness = settings.Brightness;
		Scale = settings.Scale;
		Offset = settings.Offset;
		Scroll = settings.Scroll;
		Gloss = settings.Gloss;
		UseMetalness = settings.UseMetalness;
		Metalness = settings.Metalness;
		NormalStrength = settings.NormalStrength;
		Glow = settings.Glow;
		GlowColor = settings.GlowColor;
		Opacity = settings.Opacity;
	}

	public override void OnControl()
	{
		if ( !SurfaceGameItems.Allows( "surface" ) )
		{
			IsValidState = false;
			aim.Clear();
			return;
		}

		var select = TraceSelect();
		var root = select.IsValid() ? SurfaceTargets.Root( select.GameObject ) : null;
		IsValidState = root.IsValid() && OwnableExtensions.HasAccess( root, Connection.Local );

		if ( Preview && IsValidState ) aim.Show( root, Slot, Settings() );
		else aim.Clear();

		base.OnControl();
		if ( !actions ) return;
		if ( Input.Pressed( "attack1" ) ) OnApply();
		if ( Input.Pressed( "attack2" ) ) OnCopy();
		if ( Input.Pressed( "reload" ) ) OnRestore();
	}

	void OnApply()
	{
		var select = TraceSelect();
		if ( !select.IsValid() || SurfaceTargets.Root( select.GameObject ) is null ) return;

		// The host's answer replaces the preview.
		aim.Clear();
		var settings = Settings();
		Apply( select.GameObject, settings.Write(), Slot, SurfacePath ?? "" );
		ShootEffects( select );

		// A material that can't show a setting says so, instead of nothing happening.
		if ( Ignored( select.GameObject, settings, Slot ) is { } phrase ) Say( "block", SurfaceLook.Invalid, phrase, 4 );
	}

	// The notice last shown for each phrase: the same line is not stacked while it is still up.
	static readonly Dictionary<string, NoticePanel> said = new();

	// A notice on this machine only. Sandbox's notices show their text as given and scripts can't
	// translate, so the text label is switched back to treating its "#phrase" as a language token.
	static void Say( string icon, Color color, string phrase, float seconds )
	{
		if ( said.TryGetValue( phrase, out var last ) && last.IsValid() && !last.IsDeleting ) return;

		var notice = Notices.AddNotice( icon, color, phrase, seconds );
		if ( notice is null ) return;

		foreach ( var label in notice.Descendants.OfType<Label>() )
		{
			if ( !label.HasClass( "text" ) ) continue;

			// Cleared first, so setting the same text again is seen as a change and resolved.
			label.Text = "";
			label.Tokenize = true;
			label.Text = phrase;
		}

		said[phrase] = notice;
	}

	static string Ignored( GameObject hit, SurfaceSettings settings, int slot )
	{
		if ( settings.Material != "" )
			return SurfaceMaterials.Known( settings.Material ) ? SurfaceShader.Ignored( SurfaceMaterials.Get( settings.Material, null )?.ShaderName, settings ) : null;

		foreach ( var renderer in SurfaceTargets.Renderers( SurfaceTargets.Root( hit ) ) )
		{
			if ( !renderer.Model.IsValid() ) continue;
			var materials = renderer.Model.Materials;
			for ( var index = 0; index < materials.Length; index++ )
			{
				if ( slot >= 0 && index != slot ) continue;
				if ( SurfaceShader.Ignored( (renderer.MaterialOverride ?? materials[index])?.ShaderName, settings ) is { } phrase ) return phrase;
			}
		}
		return null;
	}

	// The eyedropper: it only reads what is aimed at.
	void OnCopy()
	{
		var select = TraceSelect();
		var player = Toolgun?.Owner;
		if ( !select.IsValid() || !player.IsValid() ) return;

		// The selection point has no triangle, which is what names a map face: trace to it again.
		// (The toolgun's own aim ray is out of a script's reach.)
		var eye = Player.EyeTransform.Position;
		var point = select.WorldPosition();
		var hit = Scene.Trace.Ray( eye, point + ( point - eye ).Normal * 8f ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
		if ( !Pick( select.GameObject, hit.Collider, hit.Triangle, hit.HitPosition ) )
		{
			// Map brushwork has no model and no face to ask. The engine's drawn-geometry trace would name its
			// material, but scripts are refused it on Steam 26.12.18 and on master 5d496313 (Check-Steam's
			// script member check): SceneWorld.Trace, MeshTraceRequest.Ray, Run and RunAll, and its Result's
			// Material and SceneObject. SceneTrace.UseRenderMeshes is editor only.
			var world = SurfaceTargets.Root( select.GameObject ) is null && !select.GameObject.GetComponent<ModelRenderer>().IsValid();
			Say( "block", SurfaceLook.Invalid, world ? "#surface.pick.world" : "#surface.pick.nothing", 4 );
			return;
		}

		Say( "colorize", SurfaceLook.Accent, MaterialPath == "" ? "#surface.pick.look" : "#surface.pick.done", 3 );
		ShootEffects( select );
	}

	/// <summary>
	/// Pick up the material, colour and look of what is aimed at: a prop, an entity, a model in the map,
	/// a face of a scene map's mesh or a layer of terrain. Returns false when there is nothing that can be
	/// read there, as on the walls of a compiled map: scripts can't trace the drawn geometry.
	/// </summary>
	public bool Pick( GameObject hit, Collider collider, int triangle, Vector3 at = default )
	{
		if ( collider is Terrain ground )
		{
			// The layer that shows most where the crosshair is; a hole shows none.
			if ( ground.GetMaterialAtWorldPosition( at ) is not { IsHole: false } there || there.GetDominantMaterial() is not { } layer ||
				!SurfaceMaterials.Known( layer.ResourcePath ) ) return false;
			Load( new SurfaceSettings { Material = layer.ResourcePath } );
			SurfacePath = "";
			return true;
		}


		if ( SurfaceTargets.Root( hit ) is null && collider is MeshComponent mesh )
		{
			var face = mesh.GetMaterial( triangle );
			// The tool materials mark invisible faces; there is nothing to paste.
			if ( face is null || face.ResourcePath.StartsWith( "materials/tools/" ) ) return false;
			Take( face, mesh.Color );
			return true;
		}

		return Copy( hit );
	}

	void Take( Material material, Color colour )
	{
		// A cloud material's path only loads while its package is mounted; keep the ident.
		Load( new SurfaceSettings
		{
			Material = Cloud.ResolvePrimaryAsset( material.ResourcePath )?.FullIdent ?? material.ResourcePath,
			Tint = SurfaceText.Unit( colour )
		} );
		SurfacePath = "";
	}

	/// <summary>
	/// Take the settings of what is aimed at: a prop's Surface look, or its material. Returns whether
	/// there was anything to take.
	/// </summary>
	public bool Copy( GameObject hit )
	{
		var root = SurfaceTargets.Root( hit );
		if ( root is null ) return CopyMaterial( hit );

		var document = SurfaceDocument.Read( root.GetComponent<SurfaceState>()?.Look );
		var settings = SurfaceSettings.Read( document.For( Slot ).Write() );
		if ( settings.Material == "" )
		{
			var renderer = SurfaceTargets.Renderers( root )[0];
			var slots = renderer.Model.IsValid() ? renderer.Model.Materials.Length : 0;
			var index = Math.Clamp( Slot, 0, Math.Max( 0, slots - 1 ) );
			var material = renderer.MaterialOverride;
			// A cloud material's path only loads while its package is mounted; keep the ident.
			if ( material is not null ) settings.Material = Cloud.ResolvePrimaryAsset( material.ResourcePath )?.FullIdent ?? material.ResourcePath;
			else if ( slots > 0 && settings.IsNeutral() ) settings.Material = renderer.Model.Materials[index]?.ResourcePath ?? "";
		}

		// A colour given by Sandbox's Colour tool is on the renderer, not in a Surface look.
		if ( settings.Tint == Color.White ) settings.Tint = SurfaceText.Unit( SurfaceTargets.Renderers( root )[0].Tint );

		Load( settings );
		SurfacePath = document.Surface;
		return true;
	}

	/// <summary>
	/// Take only the material of a model Surface cannot change, such as one placed in the map.
	/// A compiled map's brushwork has no model renderer, so nothing is copied from it.
	/// </summary>
	bool CopyMaterial( GameObject hit )
	{
		if ( !hit.IsValid() || hit.GetComponentInParent<Player>().IsValid() ) return false;
		var renderer = hit.GetComponent<ModelRenderer>();
		if ( !renderer.IsValid() || !renderer.Model.IsValid() ) return false;

		var material = renderer.MaterialOverride;
		if ( material is null && renderer.Model.Materials.Length > 0 )
			material = renderer.Model.Materials[Math.Clamp( Slot, 0, renderer.Model.Materials.Length - 1 )];
		if ( material is null ) return false;

		Take( material, renderer.Tint );
		return true;
	}

	void OnRestore()
	{
		var select = TraceSelect();
		if ( !select.IsValid() || SurfaceTargets.Root( select.GameObject ) is null ) return;

		aim.Clear();
		Restore( select.GameObject );
		ShootEffects( select );
	}

	/// <summary>Owner → host: apply a look. The host reads, clamps and checks all of it.</summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Apply( GameObject target, string settings, int slot, string surface )
	{
		if ( settings is null || settings.Length > 1024 ) return;
		var caller = Rpc.Caller;
		var request = new SurfaceRequest { Caller = caller, Target = target, Slot = slot, Settings = SurfaceSettings.Read( settings ), Surface = surface };

		System.Action<SurfaceRefusal> tell = refusal => SurfaceRefuse.Send( caller, refusal.Reason, refusal.Tokens );
		System.Action finish = () =>
		{
			// The player may have left while the material was being fetched.
			if ( !this.IsValid() ) return;
			var refusal = Act( request, false );
			if ( refusal is not null ) tell( refusal );
		};

		if ( SurfaceHost.Hooks().Resolve( request, finish, tell ) ) return;
		finish();
	}

	/// <summary>Owner → host: put the original look back.</summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Restore( GameObject target )
	{
		var caller = Rpc.Caller;
		var refusal = Act( new SurfaceRequest { Caller = caller, Target = target }, true );
		if ( refusal is not null ) SurfaceRefuse.Send( caller, refusal.Reason, refusal.Tokens );
	}

	/// <summary>Host: one tool action, with Sandbox's events, undo and tracking around the host hook.</summary>
	public SurfaceRefusal Act( SurfaceRequest request, bool restore )
	{
		var input = restore ? ToolInput.Reload : ToolInput.Primary;
		if ( !FireToolAction( input ) ) return SurfaceRefusal.Quiet();

		var hooks = SurfaceHost.Hooks();
		var refusal = restore ? hooks.Reset( request ) : hooks.Apply( request );
		if ( refusal is not null ) return refusal;

		if ( request.Undo.IsValid() ) AddUndoObject( request.Undo, "#surface.undo" );
		FirePostToolAction( input );
		return null;
	}
}
