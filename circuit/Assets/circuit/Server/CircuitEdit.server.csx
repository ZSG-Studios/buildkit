/// <summary>Change an existing device in place, keeping the owned root, joints and undo identity.</summary>
public static class CircuitEdit
{
	public static string Apply( CircuitEditRequest request )
	{
		if ( request is not null )
		{
			request.LossRows = null;
			request.PairLoss = 0;
		}
		if ( request?.Hooks?.Apply is null || !float.IsFinite( request.Scale ) ) return "circuit.refuse.no_target";
		var old = request.Target;
		if ( !Networking.IsHost || !old.IsValid() || request.Caller is null || CircuitLimits.IsPendingTarget( old ) ||
			!CircuitSystem.State().Live.Contains( old ) || !CircuitServerAdapter.CanBuild( request.Caller, old.GameObject ) )
			return "circuit.refuse.not_yours";
		if ( CircuitVoice.Disabled( request.Entry ) || CircuitVoice.Disabled( old.CatalogId ) ) return "circuit.voice.pending";
		var entry = CircuitCatalog.Find( request.Entry );
		var previous = CircuitCatalog.Find( old.CatalogId );
		if ( entry is null || previous is null || !CircuitCatalog.Allowed( old ) || previous.IsGate != entry.IsGate ||
			entry.Id == "chip" || previous.Id == "chip" || previous.Id == "control.fading_door" || entry.Id == "control.fading_door" )
			return "circuit.refuse.unknown_component";
		var reason = CircuitLimits.CheckEdit( request.Caller );
		if ( reason is not null ) return reason;
		var go = old.GameObject;
		var changed = entry.Id != old.CatalogId;
		// Never run an extension factory on a live root after committing wire loss.
		if ( entry.IsExtension || previous.IsExtension )
		{
			if ( changed ) return "circuit.edit.same_extension";
			if ( !old.MatchesExtension( entry ) ) return "circuit.refuse.unknown_component";
			// An add-on that builds its own root may give it another renderer, or none.
			if ( CircuitExtensions.BodyOf( entry.Id ) is null )
			{
				var body = CircuitLooks.Find( entry.Id, CircuitDistrict.Read( go ) );
				if ( body is null || go.GetComponent<ModelRenderer>()?.Model != body.Model() )
					return "circuit.refuse.model_missing";
			}
		}
		if ( request.Settings is not null && request.Settings.Length > 65536 ) return "circuit.refuse.unknown_component";
		var emptySettings = string.IsNullOrEmpty( request.Settings );
		try
		{
			if ( !emptySettings )
			{
				var json = System.Text.Json.Nodes.JsonNode.Parse( request.Settings );
				if ( json is not System.Text.Json.Nodes.JsonObject settings ) return "circuit.refuse.unknown_component";
				emptySettings = settings.Count == 0;
				if ( old is CircuitMagnet magnet && json["Multiple"] is not null &&
					Json.FromNode<bool>( json["Multiple"] ) != magnet.Multiple ) changed = true;
			}
		}
		catch { return "circuit.refuse.unknown_component"; }
		if ( !CircuitMeterScreen.Accepts( entry.Id, request.Settings, old as CircuitMeterScreen ) ) return "circuit.refuse.meter_range";
		// Preserve a legacy 3x screen when editing in place. New sizes still use the placement limit.
		var currentScale = !changed && CircuitTvSize.Screen( entry.Id ) ? CircuitTvSize.Read( old ) : 0f;
		var resize = currentScale > 0 && request.Scale != currentScale &&
			Math.Abs( currentScale - CircuitTvSize.Clamp( request.Scale ) ) > 0.001f;
		string expected = null;
		string relationship = null;
		if ( changed )
		{
			var loss = new CircuitEditLoss();
			var refusal = CircuitNativeReset.Preview( old, request.Caller, out expected, loss );
			if ( refusal is not null )
			{
				CircuitNativeResetPreview.Cancel( request.Caller );
				return refusal;
			}
			relationship = CircuitNativeResetPreview.Pair( old, out var pairLoss );
			if ( relationship is null )
			{
				CircuitNativeResetPreview.Cancel( request.Caller );
				return "circuit.refuse.stale_preview";
			}
			if ( !CircuitNativeResetPreview.Match( request, expected, relationship ) )
			{
				request.LossRows = loss.Text();
				request.PairLoss = pairLoss;
				return "circuit.refuse.confirm_change";
			}
		}
		else
		{
			CircuitNativeResetPreview.Cancel( request.Caller );
			if ( request.Confirmed ) return "circuit.refuse.no_target";
		}
		if ( !changed && !resize )
		{
			if ( entry.IsExtension && emptySettings ) return null;
			request.Hooks.Apply( old, request.Settings );
			CircuitSystem.MarkDirty( old );
			CircuitSystem.Flush();
			if ( go.Network.Active ) go.Network.Refresh( old );
			return null;
		}
		var current = CircuitLooks.Find( previous.Id, CircuitDistrict.Read( go ) );
		var look = CircuitLooks.Find( entry.Id, CircuitDistrict.Read( go ) );
		var renderer = go.GetComponent<ModelRenderer>();
		var collider = go.GetComponent<BoxCollider>();
		if ( look is null || current is null || !renderer.IsValid() || !collider.IsValid() ||
			look.Model() is null || look.Model().IsError ) return "circuit.refuse.no_target";

		var pose = CircuitEditPreview.Pose( old, look, request.Scale );
		if ( !CircuitPlacement.IsFinite( pose.Position ) || !CircuitPlacement.IsFinite( pose.Rotation ) ||
			!CircuitPlacement.IsFinite( pose.Scale ) ) return "circuit.refuse.no_surface";
		if ( !CircuitEditPreview.Clear( old, look, pose ) ) return "circuit.refuse.clearance";

		if ( resize )
		{
			var weld = go.GetComponent<FixedJoint>();
			if ( weld.IsValid() && weld.Body is not null && !CircuitServerAdapter.CanBuild( request.Caller, weld.Body ) ) return "circuit.refuse.not_yours";
			request.Hooks.Apply( old, request.Settings );
			go.WorldTransform = pose;
			if ( weld.IsValid() && weld.Body.IsValid() ) weld.LocalFrame2 = Joint.GetBodyLocalFrame( weld.Body, pose );
			CircuitSystem.MarkDirty( old );
			CircuitSystem.Flush();
			if ( go.Network.Active ) go.Network.Refresh( old );
			return null;
		}
		if ( old is CircuitMagnet && previous.Id == entry.Id )
		{
			var refusal = CircuitNativeReset.Commit( old, request.Caller, expected );
			if ( refusal is not null ) return refusal;
			request.Hooks.Apply( old, request.Settings );
			old.RunThink( 0 );
			if ( go.Network.Active ) go.Network.Refresh( old );
			CircuitSystem.Flush();
			return null;
		}

		// Stage configuration on an inactive body. No old connection has been touched at this point.
		var staged = new GameObject( false, "Circuit edit preview" );
		try
		{
			var trial = entry.Create( staged );
			if ( !trial.IsValid() ) return "circuit.refuse.unknown_component";
			trial.CatalogId = entry.Id;
			request.Hooks.Apply( trial, request.Settings );
			if ( trial.Ports is null ) return "circuit.refuse.no_port";
		}
		finally { staged.Destroy(); }

		var joint = go.GetComponent<FixedJoint>();
		if ( joint.IsValid() && joint.Body is not null && !CircuitServerAdapter.CanBuild( request.Caller, joint.Body ) ) return "circuit.refuse.not_yours";
		// A staged configuration hook ran after confirmation. Check again before the first live write.
		if ( CircuitCatalog.IsExcluded( entry.Id ) || !CircuitCatalog.Allowed( old ) ) return "circuit.refuse.unknown_component";
		if ( CircuitNativeResetPreview.Pair( old, out var currentKind ) != relationship ) return "circuit.refuse.stale_preview";
		var reset = CircuitNativeReset.Commit( old, request.Caller, expected );
		if ( reset is not null ) return reset;
		old.Enabled = false;
		if ( old is CircuitLamp )
		{
			var light = go.GetComponent<PointLight>( true );
			if ( light.IsValid() ) light.Destroy();
		}
		old.Destroy();
		go.WorldTransform = pose;
		if ( joint.IsValid() && joint.Body.IsValid() ) joint.LocalFrame2 = Joint.GetBodyLocalFrame( joint.Body, pose );
		renderer.Model = look.Model();
		renderer.Tint = look.Tint;
		collider.Scale = renderer.Model.Bounds.Size;
		collider.Center = renderer.Model.Bounds.Center;
		CircuitField.Fit( look, renderer, collider );
		var fresh = entry.Create( go );
		fresh.CatalogId = entry.Id;
		if ( look.Field && fresh is CircuitDigitalScreen grid ) grid.Width = 17.2f;
		request.Hooks.Apply( fresh, request.Settings );
		CircuitSystem.MarkDirty( fresh );
		CircuitSystem.Flush();
		if ( go.Network.Active ) go.Network.Refresh();
		return null;
	}
}
