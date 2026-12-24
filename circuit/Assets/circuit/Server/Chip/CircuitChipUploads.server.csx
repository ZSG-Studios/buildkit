//
// Host only. The chip tool's host actions.
//

/// <summary>
/// What the chip tool asks the host to do, after the tool has checked the action and the
/// target's ownership: place a chip or give one a new program (<see cref="Upload"/>), compile a
/// program for the editor's error list (<see cref="Check"/>), and restart a chip
/// (<see cref="Reset"/>). Every upload is size-checked and compiled before anything changes.
/// Compiling is the expensive part, so each player may ask for at most CompilesPerSecond of
/// them (checks, uploads and resets together).
/// </summary>
public static class CircuitChipUploads
{
	/// <summary>
	/// The catalogue id chips are spawned under.
	/// </summary>
	public const string Entry = "chip";

	/// <summary>
	/// Places a chip running the uploaded program, or gives the target chip that program.
	/// </summary>
	public static CircuitChipResult Upload( CircuitChipRequest request )
	{
		if ( CircuitCatalog.IsExcluded( Entry ) ) return CircuitChipResult.Refuse( "circuit.refuse.unknown_component" );
		if ( CircuitLimits.IsPendingTarget( request?.Target ) || CircuitLimits.IsPendingRoot( request?.WeldTo ) ) return CircuitChipResult.Refuse( "circuit.refuse.no_target" );

		var refused = Unpack( request, out var bundle, out var code );
		if ( refused is not null ) return refused;
		if ( !code.Ok ) return CircuitChipResult.Refuse( "circuit.chip.refuse.errors", CircuitChipDiagnostic.Pack( code.Diagnostics ) );

		if ( request.Target is not null )
		{
			if ( !request.Target.IsValid() ) return CircuitChipResult.Refuse( "circuit.refuse.no_target" );

			if ( !CircuitServerAdapter.CanBuild( request.Caller, request.Target.GameObject ) ) return CircuitChipResult.Refuse( "circuit.refuse.not_yours" );
			var chipTarget = request.Target;
			var limit = CircuitChipPolicy.Current().MaxChipsPerPlayer;
			var owner = CircuitSystem.OwnerOf( chipTarget );
			if ( owner != Guid.Empty && limit > 0 && CircuitSystem.RunningBy( owner, chipTarget ) >= limit )
				return CircuitChipResult.Refuse( "circuit.chip.refuse.limit" );

			// PortSpec encodes ordered direction, name and type. Even an unwired change needs approval.
			var changed = (chipTarget.PortSpec ?? "") != (code.PortSpec ?? "");
			if ( changed || request.LayoutReview is not null )
			{
				var current = new CircuitChipBundle { Source = chipTarget.Source, Includes = chipTarget.IncludeMap() };
				var review = chipTarget.PortSpec + "\n" + current.Pack();
				if ( request.LayoutReview is null )
				{
					var refusal = CircuitNativeReset.Preflight( chipTarget, request.Caller );
					if ( refusal is not null ) return CircuitChipResult.Refuse( refusal );
					request.LayoutReview = review;
					request.NativeReview = CircuitNativeReset.Signature( chipTarget );
					return CircuitChipResult.Refuse( "circuit.refuse.chip_layout" );
				}
				if ( !changed || review != request.LayoutReview )
					return CircuitChipResult.Refuse( "circuit.refuse.stale_preview" );
				var error = CircuitNativeReset.Commit( chipTarget, request.Caller, request.NativeReview );
				if ( error is not null ) return CircuitChipResult.Refuse( error );
			}
			chipTarget.CodeFromGuest = !request.Caller.IsHost;
			CircuitChipSystem.Program( request.Target, bundle, code );
			return CircuitChipResult.Done( null, Halt( request.Target ) );
		}

		var policy = CircuitChipPolicy.Current();
		if ( CircuitChipSystem.ChipsOf( request.Caller ) >= policy.MaxChipsPerPlayer ) return CircuitChipResult.Refuse( "circuit.chip.refuse.limit" );

		var spawned = CircuitLimits.Spawn( new CircuitSpawnRequest { Caller = request.Caller, Entry = Entry, District = request.District, Surface = request.Surface, WeldTo = request.WeldTo } );
		if ( !spawned.Ok ) return CircuitChipResult.Refuse( spawned.Reason );

		var chip = spawned.Object.Components.Get<CircuitChipComponent>( FindMode.EverythingInSelf );
		chip.CodeFromGuest = !request.Caller.IsHost;
		chip.Source = bundle.Source;
		chip.Includes = bundle.Includes.Select( x => new CircuitChipInclude { Path = x.Key, Source = x.Value } ).ToList();
		chip.PortSpec = code.PortSpec;
		chip.Redeclare();
		CircuitChipSystem.State().Fresh.Add( chip );

		return CircuitChipResult.Done( spawned.Object );
	}

	/// <summary>
	/// Compiles the uploaded program and reports its diagnostics; changes nothing.
	/// </summary>
	public static CircuitChipResult Check( CircuitChipRequest request )
	{
		if ( CircuitCatalog.IsExcluded( Entry ) ) return CircuitChipResult.Refuse( "circuit.refuse.unknown_component" );
		var refused = Unpack( request, out _, out var code );
		if ( refused is not null ) return refused;

		return code.Ok ? CircuitChipResult.Done( null ) : CircuitChipResult.Refuse( "circuit.chip.refuse.errors", CircuitChipDiagnostic.Pack( code.Diagnostics ) );
	}

	/// <summary>
	/// Restarts the target chip from scratch (clearing a halt).
	/// </summary>
	public static CircuitChipResult Reset( CircuitChipRequest request )
	{
		if ( CircuitCatalog.IsExcluded( Entry ) ) return CircuitChipResult.Refuse( "circuit.refuse.unknown_component" );
		if ( request?.Caller is null ) return CircuitChipResult.Refuse( "circuit.refuse.unavailable" );
		if ( !request.Target.IsValid() || CircuitLimits.IsPendingTarget( request.Target ) ) return CircuitChipResult.Refuse( "circuit.refuse.no_target" );
		if ( !Compiles().TryUse( request.Caller.Id, Time.NowDouble, CircuitChipPolicy.Current().CompilesPerSecond ) ) return CircuitChipResult.Refuse( "circuit.refuse.too_fast" );

		if ( !CircuitServerAdapter.CanBuild( request.Caller, request.Target.GameObject ) ) return CircuitChipResult.Refuse( "circuit.refuse.not_yours" );
		CircuitChipSystem.Restart( request.Target );
		return CircuitChipResult.Done( null, Halt( request.Target ) );
	}

	/// <summary>
	/// The compile rate limit (checks, uploads and resets per player per second), for tests.
	/// </summary>
	public static CircuitRateLimit Compiles() => CircuitLimits.Compiles();

	static string Halt( CircuitChipComponent chip )
	{
		var error = chip.Error ?? "";
		return error.Length > 0 ? CircuitChipDiagnostic.Pack( new[] { CircuitChipDiagnostic.At( "", 0, 0, error ) } ) : "";
	}

	static CircuitChipResult Unpack( CircuitChipRequest request, out CircuitChipBundle bundle, out CircuitChipCompiled code )
	{
		bundle = null;
		code = null;
		if ( request?.Caller is null ) return CircuitChipResult.Refuse( "circuit.refuse.unavailable" );

		var policy = CircuitChipPolicy.Current();
		var allow = policy.Refusal( request.Caller );
		if ( allow is not null ) return CircuitChipResult.Refuse( allow );

		var packed = request.Bundle ?? "";
		if ( packed.Length > policy.MaxUploadChars ) return CircuitChipResult.Refuse( "circuit.chip.refuse.too_big" );
		if ( !Compiles().TryUse( request.Caller.Id, Time.NowDouble, policy.CompilesPerSecond ) ) return CircuitChipResult.Refuse( "circuit.refuse.too_fast" );

		bundle = CircuitChipBundle.Unpack( packed, policy.MaxIncludes );
		if ( bundle is null ) return CircuitChipResult.Refuse( "circuit.chip.refuse.bad_upload" );
		if ( bundle.Length > policy.MaxSourceChars ) return CircuitChipResult.Refuse( "circuit.chip.refuse.too_big" );

		code = CircuitChipSystem.Compile( bundle );
		return null;
	}
}
