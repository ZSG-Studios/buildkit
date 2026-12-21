using Sandbox.UI;

/// <summary>Per-tool cache for authored action captions missing from a local HUD catalog.</summary>
public sealed class CircuitActionCaptions
{
	CircuitCaptionPanel panel;

	public string For( ToolMode tool, string key )
	{
		var local = Connection.Local;
		if ( local is null || !tool.IsValid() || !tool.Active || tool.IsProxy || tool.Network.Owner != local )
		{
			Release();
			return key;
		}
		var player = tool.Player;
		if ( !player.IsValid() || !player.IsLocalPlayer || player.Network.Owner != local )
		{
			Release();
			return key;
		}

		if ( panel is null || panel.Retired )
		{
			// A sibling leaves the notice stack, its child count and height untouched.
			var hud = Notices.Current?.Panel?.Parent;
			if ( hud is null ) return key;
			panel = hud.AddChild<CircuitCaptionPanel>();
		}
		return panel.Caption( key );
	}

	public void Release()
	{
		if ( panel is not null && !panel.Retired ) panel.Delete( true );
		panel = null;
	}
}

// Mounted only for a local tool so native language changes reach the cache.
public sealed class CircuitCaptionPanel : Panel
{
	readonly Dictionary<string, string> captions = new();
	readonly Label probe;
	public bool Retired { get; private set; }

	public CircuitCaptionPanel()
	{
		Style.Display = DisplayMode.None;
		probe = AddChild<Label>();
	}

	public override void LanguageChanged()
	{
		base.LanguageChanged();
		captions.Clear();
	}

	public string Caption( string key )
	{
		if ( captions.TryGetValue( key, out var value ) ) return value;
		// Re-tokenize even if this was the last key used before the language switch.
		probe.Text = "";
		probe.Text = key;
		value = key;
		if ( probe.Text == key || probe.Text == key.Substring( 1 ) ||
			key == "#circuit.tool.wire.description" || key == "#circuit.tool.spawn.description" ||
			key == "#circuit.hint.wire_other" )
		{
			CircuitSheetPhrase.Set( probe, key );
			value = probe.Text;
		}
		captions[key] = value;
		return value;
	}

	public override void OnDeleted()
	{
		Retired = true;
		base.OnDeleted();
	}
}
