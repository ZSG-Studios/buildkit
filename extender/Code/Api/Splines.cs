using System;
using System.Collections.Generic;
using Sandbox;

namespace Buildkit.Extender;

/// <summary>The engine's Spline.HandleMode.</summary>
public enum SplineHandleMode
{
	Auto,
	Linear,
	Mirrored,
	Split
}

/// <summary>The engine's Spline.Point. In and Out are relative to Position.</summary>
public sealed class SplinePoint
{
	public Vector3 Position { get; set; }
	public Vector3 In { get; set; }
	public Vector3 Out { get; set; }
	public SplineHandleMode Mode { get; set; }
	public float Roll { get; set; }
	public Vector3 Scale { get; set; } = Vector3.One;
	public Vector3 Up { get; set; } = Vector3.Up;

	internal Spline.Point ToEngine() => new()
	{
		Position = Position,
		In = In,
		Out = Out,
		Mode = (Spline.HandleMode)Math.Clamp( (int)Mode, 0, (int)SplineHandleMode.Split ),
		Roll = Roll,
		Scale = Scale,
		Up = Up
	};
}

/// <summary>The engine's Spline.Sample.</summary>
public sealed class SplineSample
{
	internal SplineSample( Spline.Sample sample )
	{
		Position = sample.Position;
		Tangent = sample.Tangent;
		Roll = sample.Roll;
		Scale = sample.Scale;
		Up = sample.Up;
		Distance = sample.Distance;
	}

	public Vector3 Position { get; }
	public Vector3 Tangent { get; }
	public float Roll { get; }
	public Vector3 Scale { get; }
	public Vector3 Up { get; }
	public float Distance { get; }
}

/// <summary>
/// The engine's Spline, which scripts cannot name. It is local data: nothing is networked or drawn, so send the
/// points yourself if other players need them. Sampling needs at least two points, and a wrong index throws.
/// </summary>
public sealed class SplinePath
{
	public const int MaxPoints = 1024;

	private readonly Spline _spline = new();

	public int PointCount => _spline.PointCount;
	public int SegmentCount => _spline.SegmentCount;
	public float Length => _spline.Length;
	public BBox Bounds => _spline.Bounds;

	public bool IsLoop
	{
		get => _spline.IsLoop;
		set => _spline.IsLoop = value;
	}

	/// <summary>False when the spline already has MaxPoints.</summary>
	public bool AddPoint( SplinePoint point ) => InsertPoint( PointCount, point );

	public bool InsertPoint( int pointIndex, SplinePoint point )
	{
		ArgumentNullException.ThrowIfNull( point );
		if ( PointCount >= MaxPoints ) return false;

		// Adding at the end of a loop would put the point after the one that closes it.
		if ( pointIndex == PointCount && !IsLoop ) _spline.AddPoint( point.ToEngine() );
		else _spline.InsertPoint( pointIndex, point.ToEngine() );
		return true;
	}

	/// <summary>Splits the spline without changing its shape. The new point's index, or -1 when full.</summary>
	public int AddPointAtDistance( float distance, bool inferTangentModes = false ) =>
		PointCount >= MaxPoints ? -1 : _spline.AddPointAtDistance( distance, inferTangentModes );

	public void UpdatePoint( int pointIndex, SplinePoint point )
	{
		ArgumentNullException.ThrowIfNull( point );
		_spline.UpdatePoint( pointIndex, point.ToEngine() );
	}

	public void RemovePoint( int pointIndex ) => _spline.RemovePoint( pointIndex );

	public void Clear() => _spline.Clear();

	/// <summary>A copy: change it and give it back with UpdatePoint.</summary>
	public SplinePoint GetPoint( int pointIndex )
	{
		var point = _spline.GetPoint( pointIndex );
		return new SplinePoint
		{
			Position = point.Position,
			In = point.In,
			Out = point.Out,
			Mode = (SplineHandleMode)(int)point.Mode,
			Roll = point.Roll,
			Scale = point.Scale,
			Up = point.Up
		};
	}

	public SplineSample SampleAtDistance( float distance ) => new( _spline.SampleAtDistance( distance ) );
	public SplineSample SampleAtClosestPosition( Vector3 position ) => new( _spline.SampleAtClosestPosition( position ) );
	public float GetDistanceAtPoint( int pointIndex ) => _spline.GetDistanceAtPoint( pointIndex );
	public float GetSegmentLength( int segmentIndex ) => _spline.GetSegmentLength( segmentIndex );
	public BBox GetSegmentBounds( int segmentIndex ) => _spline.GetSegmentBounds( segmentIndex );
	public List<Vector3> ConvertToPolyline() => _spline.ConvertToPolyline();
}
