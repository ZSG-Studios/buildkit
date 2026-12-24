using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

namespace Buildkit.Extender;

// The lobby and server a script is in needs nothing here: scripts already have Networking.ServerName, MapName,
// MaxPlayers, Connections, IsDedicatedServer, HostStats, GetData and SetData, and Language.SelectedCode and
// GetPhrase. These are the parts they cannot reach.

/// <summary>One of the engine's languages.</summary>
public sealed class LanguageInfo
{
	internal LanguageInfo( Sandbox.Localization.LanguageInformation language )
	{
		Title = language.Title;
		Abbreviation = language.Abbreviation;
		Parent = language.Parent;
		RightToLeft = language.RightToLeft;
	}

	public string Title { get; }
	public string Abbreviation { get; }
	public string Parent { get; }
	public bool RightToLeft { get; }
}

/// <summary>The engine's list of languages.</summary>
public static class Languages
{
	public static IReadOnlyList<LanguageInfo> List => Sandbox.Localization.Languages.List.Select( x => new LanguageInfo( x ) ).ToArray();

	/// <summary>This player's language.</summary>
	public static LanguageInfo Current => Find( Language.SelectedCode );

	/// <summary>By abbreviation or English title. Null when there is none.</summary>
	public static LanguageInfo Find( string key ) =>
		Sandbox.Localization.Languages.Find( key ) is { } found ? new LanguageInfo( found ) : null;
}

/// <summary>The engine's profiler scope.</summary>
public static class Performance
{
	/// <summary>Run the work inside a scope named "addon: title", so it shows in the performance numbers.</summary>
	public static void Scope( string addon, string title, Action work )
	{
		ExtenderIds.RequireAddon( addon );
		if ( work is null ) return;

		// Each new title is kept by the engine, so it is short and should not change from call to call.
		var name = title is { Length: > 48 } ? title[..48] : title;

		using var scope = Sandbox.Diagnostics.Performance.Scope( $"{addon}: {name}" );
		work();
	}
}

/// <summary>This machine's performance numbers, read only: the engine's PerformanceStats.</summary>
public static class PerformanceStats
{
	/// <summary>Seconds the last frame took.</summary>
	public static double FrameTime => Sandbox.Diagnostics.PerformanceStats.FrameTime;

	public static float GpuFrametime => Sandbox.Diagnostics.PerformanceStats.GpuFrametime;
	public static long BytesAllocated => Sandbox.Diagnostics.PerformanceStats.BytesAllocated;
	public static int Gen0Collections => Sandbox.Diagnostics.PerformanceStats.Gen0Collections;
	public static int Gen1Collections => Sandbox.Diagnostics.PerformanceStats.Gen1Collections;
	public static int Gen2Collections => Sandbox.Diagnostics.PerformanceStats.Gen2Collections;
	public static long GcPause => Sandbox.Diagnostics.PerformanceStats.GcPause;
	public static int Exceptions => Sandbox.Diagnostics.PerformanceStats.Exceptions;
	public static ulong ApproximateProcessMemoryUsage => Sandbox.Diagnostics.PerformanceStats.ApproximateProcessMemoryUsage;

	public static float LastSecondFrameAvg => Sandbox.Diagnostics.PerformanceStats.LastSecond.FrameAvg;
	public static float LastSecondFrameMin => Sandbox.Diagnostics.PerformanceStats.LastSecond.FrameMin;
	public static float LastSecondFrameMax => Sandbox.Diagnostics.PerformanceStats.LastSecond.FrameMax;
}
