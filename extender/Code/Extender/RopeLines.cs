using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>
/// Draws ropes whose material was made for models. A line can't draw such a material, so the rope would be invisible;
/// Sandbox makes a line material only from a Workshop name (<see cref="LineMaterial"/>), not from a plain path.
/// Runs on every client. The rope keeps its own material: the drawable one is on it only while the frame is prepared,
/// so saves, dupes and joining players never get it.
/// An addon that saves or copies a rope from its own OnPreRender would get the drawable one.
/// </summary>
internal sealed class RopeLines : GameObjectSystem<RopeLines>
{
	private const string Template = "entities/trails/line_thickbeam.vmat";
	private const float LookEvery = 0.25f;

	// Made once per material, for all scenes.
	private static readonly Dictionary<Material, Material> Drawable = new();
	private static readonly HashSet<string> Told = new( StringComparer.OrdinalIgnoreCase );

	private readonly List<(LineRenderer Line, Material Own, Material Shown)> _ropes = new();
	private readonly List<(LineRenderer Line, Material Own, Material Shown)> _swapped = new();
	private RealTimeUntil _look;

	public RopeLines( Scene scene ) : base( scene )
	{
		// The engine hands a line's material to the renderer between these two, and sends snapshots after the second.
		Listen( Stage.UpdateBones, 10000, Show, "ExtenderRopesShow" );
		Listen( Stage.FinishUpdate, -10000, PutBack, "ExtenderRopesPutBack" );
	}

	private void Show()
	{
		if ( Scene.IsEditor || Application.IsHeadless ) return;
		PutBack();

		if ( _look )
		{
			_look = LookEvery;
			_ropes.Clear();
			foreach ( var line in Scene.GetAllComponents<LineRenderer>() )
			{
				var own = line.Texturing.Material;
				if ( !CanDraw( own ) && IsRope( line ) && For( own ) is { } shown ) _ropes.Add( (line, own, shown) );
			}
		}

		foreach ( var (line, own, shown) in _ropes )
		{
			if ( !line.IsValid() || line.Texturing.Material != own ) continue;

			line.Texturing = line.Texturing with { Material = shown };
			_swapped.Add( (line, own, shown) );
		}
	}

	private void PutBack()
	{
		foreach ( var (line, own, shown) in _swapped )
		{
			if ( line.IsValid() && line.Texturing.Material == shown )
				line.Texturing = line.Texturing with { Material = own };
		}

		_swapped.Clear();
	}

	// Everything tied like a rope, what falls when it breaks, and the menu's swatches, which have only their name to know them by.
	private bool IsRope( LineRenderer line ) =>
		line.GetComponent<ConstraintCleanup>( true ).IsValid() || line.GetComponent<RopeGib>( true ).IsValid()
		|| ( line.UseVectorPoints && line.GameObject.Name == "rope" );

	// The same test Sandbox uses. No material at all is drawn by the engine's own default line.
	private bool CanDraw( Material material ) =>
		!material.IsValid() || material.ShaderName?.Contains( "line", StringComparison.OrdinalIgnoreCase ) == true;

	private Material For( Material own )
	{
		if ( Drawable.TryGetValue( own, out var made ) && made.IsValid() ) return made;

		// A material that isn't there (yet) is drawn as plain rope and asked again, since it can still be loaded.
		var color = own.ShaderName?.Contains( "error", StringComparison.OrdinalIgnoreCase ) == true ? null : own.GetTexture( "g_tColor" ) ?? own.FirstTexture;
		var line = color is null || color.IsError ? null : Material.Load( Template )?.CreateCopy();
		if ( line is null )
		{
			if ( Told.Add( own.ResourcePath ?? "" ) ) ExtenderLog.Warn( $"Rope material '{own.ResourcePath}' can't be drawn on a rope; plain rope is shown." );
			return Material.Load( RopeLook.RopeMaterial );
		}

		line.Set( "g_tColor", color );
		if ( own.GetTexture( "g_tNormal" ) is { IsError: false } normal ) line.Set( "g_tNormal", normal );

		Drawable[own] = line;
		return line;
	}
}
