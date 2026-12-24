using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;
using Sandbox.Diagnostics;

namespace Buildkit.Extender;

public enum JobState
{
	Queued,
	Running,
	Done,
	Failed,
	Cancelled,
	Refused
}

/// <summary>A job spread over frames. Read it and cancel it from the main thread.</summary>
public sealed class Job
{
	internal Job( string addon ) => Addon = addon;

	public string Addon { get; }
	public JobState State { get; internal set; }

	/// <summary>Why the job was refused or failed, otherwise null.</summary>
	public string Error { get; internal set; }

	// One step of the work; true while there is more.
	internal Func<bool> Step;

	// The scene the job was started in. The job is dropped once that scene is gone.
	internal IValid Scene;
	internal Action Apply;

	/// <summary>Drop the job. Its result is never applied.</summary>
	public void Cancel() => Jobs.Queue.Cancel( this );
}

/// <summary>Lets long work notice that it was cancelled.</summary>
public sealed class JobToken
{
	private readonly Job _job;
	internal JobToken( Job job ) => _job = job;
	public bool Cancelled => _job.State == JobState.Cancelled;
}

/// <summary>
/// Spread work over frames so a big task does not freeze the game.
/// Jobs run on the main thread: the engine does not let a script's code run on another one. Each frame the
/// Extender runs job steps for about <see cref="FrameBudgetMs"/> milliseconds. It cannot interrupt a step, so
/// keep each one short: use <see cref="Map"/> or <see cref="Steps"/> for anything long.
/// </summary>
public static class Jobs
{
	public const int MaxRunningPerAddon = 2;
	public const int MaxRunning = 8;
	public const int MaxQueuedPerAddon = 32;
	public const int MaxQueued = 128;
	public const int MaxItems = 100_000;
	public const float FrameBudgetMs = 2f;

	// One queue for every addon.
	internal static readonly JobQueue Queue = new();

	/// <summary>
	/// Run <paramref name="work"/> in one piece on a later frame, then <paramref name="apply"/> with its result.
	/// A refused job (too many queued) has State Refused and says why.
	/// </summary>
	public static Job Run<TIn, TOut>( string addon, TIn data, Func<TIn, JobToken, TOut> work, Action<TOut> apply ) =>
		Queue.Run( addon, data, work, apply );

	/// <summary>
	/// Run <paramref name="work"/> over every item, as many per frame as fit. Results keep the order of the items.
	/// </summary>
	public static Job Map<TIn, TOut>( string addon, TIn[] items, Func<TIn, TOut> work, Action<TOut[]> apply ) =>
		Queue.Map( addon, items, work, apply );

	/// <summary>
	/// Call <paramref name="step"/> until it returns false, as many times per frame as fit, then
	/// <paramref name="done"/>.
	/// </summary>
	public static Job Steps( string addon, Func<JobToken, bool> step, Action done ) => Queue.Steps( addon, step, done );

	/// <summary>Cancel every job an addon has. Call it when your addon starts again or shuts down.</summary>
	public static void Cancel( string addon ) => Queue.Cancel( addon );

	/// <summary>Jobs of an addon that are still queued or running.</summary>
	public static int Pending( string addon ) => Queue.Pending( addon );
}

internal sealed class JobQueue
{
	private readonly List<Job> _waiting = new();
	private readonly List<Job> _running = new();
	private int _next;
	private FastTimer _timer;

	// Milliseconds since this frame's work began. Replaceable so tests can choose.
	internal Func<double> Elapsed;

	// Replaceable so tests run without a game.
	internal Func<IValid> CurrentScene = () => Game.ActiveScene;

	internal JobQueue() => Elapsed = () => _timer.ElapsedMilliSeconds;

	internal Job Run<TIn, TOut>( string addon, TIn data, Func<TIn, JobToken, TOut> work, Action<TOut> apply )
	{
		ExtenderIds.RequireAddon( addon );
		if ( work is null ) throw new ArgumentNullException( nameof( work ) );

		var result = default( TOut );
		return Add( addon, job =>
		{
			var token = new JobToken( job );
			return () => { result = work( data, token ); return false; };
		}, () => apply?.Invoke( result ) );
	}

	internal Job Map<TIn, TOut>( string addon, TIn[] items, Func<TIn, TOut> work, Action<TOut[]> apply )
	{
		if ( items is null ) throw new ArgumentNullException( nameof( items ) );
		if ( work is null ) throw new ArgumentNullException( nameof( work ) );
		ExtenderIds.RequireAddon( addon );

		if ( items.Length > Jobs.MaxItems ) return Refuse( new Job( addon ), $"A job takes at most {Jobs.MaxItems} items." );

		// A copy, so the addon can keep changing its own array while the job runs.
		var input = items.ToArray();
		var results = new TOut[input.Length];
		var at = 0;

		return Add( addon, _ => () =>
		{
			if ( at < input.Length )
			{
				results[at] = work( input[at] );
				at++;
			}

			return at < input.Length;
		}, () => apply?.Invoke( results ) );
	}

	internal Job Steps( string addon, Func<JobToken, bool> step, Action done )
	{
		ExtenderIds.RequireAddon( addon );
		if ( step is null ) throw new ArgumentNullException( nameof( step ) );

		return Add( addon, job =>
		{
			var token = new JobToken( job );
			return () => step( token );
		}, () => done?.Invoke() );
	}

	private Job Add( string addon, Func<Job, Func<bool>> step, Action apply )
	{
		var job = new Job( addon );

		if ( !HostOptions.Jobs ) return Refuse( job, "This game has background jobs switched off." );
		if ( Count( _waiting, addon ) >= Jobs.MaxQueuedPerAddon ) return Refuse( job, "This addon has too many jobs queued." );
		if ( _waiting.Count >= Jobs.MaxQueued ) return Refuse( job, "Too many jobs are queued." );

		job.Scene = CurrentScene();
		job.Step = step( job );
		job.Apply = apply;

		_waiting.Add( job );
		StartWaiting();
		return job;
	}

	/// <summary>Cancel every job an addon has.</summary>
	internal void Cancel( string addon )
	{
		ExtenderIds.RequireAddon( addon );
		foreach ( var job in _waiting.Concat( _running ).ToArray() )
		{
			if ( job.Addon == addon ) Cancel( job );
		}
	}

	/// <summary>Jobs of an addon that are still queued or running.</summary>
	internal int Pending( string addon ) => Count( _waiting, addon ) + Count( _running, addon );

	internal void Cancel( Job job )
	{
		if ( job.State is not (JobState.Queued or JobState.Running) ) return;

		job.State = JobState.Cancelled;
		_waiting.Remove( job );
		_running.Remove( job );
	}

	/// <summary>Run job steps, one job after another, until the frame's time is used. The Extender calls this every frame.</summary>
	internal void Tick()
	{
		_timer = FastTimer.StartNew();

		foreach ( var job in _waiting.Concat( _running ).ToArray() )
		{
			if ( job.Scene is not null && !job.Scene.IsValid ) Cancel( job );
		}

		StartWaiting();

		while ( _running.Count > 0 )
		{
			if ( _next >= _running.Count ) _next = 0;
			Advance( _running[_next] );
			StartWaiting();

			if ( Elapsed() >= Jobs.FrameBudgetMs ) return;
		}
	}

	private void Advance( Job job )
	{
		try
		{
			var more = job.Step();

			// The step may have cancelled its own job.
			if ( job.State != JobState.Running ) return;

			if ( more )
			{
				_next++;
				return;
			}

			_running.Remove( job );
			job.State = JobState.Done;
			job.Apply();
		}
		catch ( Exception e )
		{
			_running.Remove( job );
			Fail( job, e );
		}
	}

	internal void Reset()
	{
		foreach ( var job in _waiting.Concat( _running ).ToArray() ) Cancel( job );
	}

	private void Fail( Job job, Exception e )
	{
		job.State = JobState.Failed;
		job.Error = e.Message;
		ExtenderLog.Warn( $"Job of '{job.Addon}' failed: {e.Message}" );
	}

	private Job Refuse( Job job, string reason )
	{
		job.State = JobState.Refused;
		job.Error = reason;
		return job;
	}

	private int Count( List<Job> jobs, string addon )
	{
		var count = 0;
		foreach ( var job in jobs )
		{
			if ( job.Addon == addon ) count++;
		}

		return count;
	}

	private void StartWaiting()
	{
		for ( var i = 0; i < _waiting.Count && _running.Count < Jobs.MaxRunning; )
		{
			var job = _waiting[i];
			if ( Count( _running, job.Addon ) >= Jobs.MaxRunningPerAddon )
			{
				i++;
				continue;
			}

			_waiting.RemoveAt( i );
			_running.Add( job );
			job.State = JobState.Running;
		}
	}
}
