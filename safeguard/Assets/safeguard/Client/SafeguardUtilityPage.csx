using Sandbox.UI;

[Title( "Safeguard" ), Group( "#spawnmenu.utility.group.utilities" ), Icon( "shield" ), Order( 5 )]
public sealed class SafeguardUtilityPage : UtilityPage
{
	readonly Dictionary<string,string> data = new();
	Guid target;
	Guid player;
	int section = -1;
	int revision;
	int gameRevision;
	bool started;
	bool pending;
	bool confirm;
	int peers;
	double until;
	double received;
	double grantEnd;
	double next;
	Label status;
	bool removal;
	Panel body;

	public SafeguardUtilityPage()
	{
		AddClass( "sg-page" );
	}

	public override bool IsPageVisible() => SafeguardGameItems.Allows( "sharing" ) ||
		(SafeguardGameItems.Allows( "server" ) && Connection.Local != null && Permissions.Has( Connection.Local, Permissions.Admin ));

	// UtilityTab creates and deletes discovery instances. Only a mounted page may request state.
	public override void Tick()
	{
		base.Tick();
		if ( !IsVisible || Parent == null ) return;
		if ( !IsPageVisible() )
		{
			if ( started )
			{
				body.DeleteChildren( true );
				data.Clear();
				started = false;
				pending = false;
				player = Guid.Empty;
				target = Guid.Empty;
			}
			return;
		}
		if ( !started || gameRevision != SafeguardGameItems.Revision() )
		{
			started = true;
			gameRevision = SafeguardGameItems.Revision();
			pending = false;
			confirm = false;
			removal = false;
			data.Clear();
			player = Guid.Empty;
			target = Guid.Empty;
			Setup();
			Render();
			Send( "read", "", 0 );
		}
		var now = RealTime.Now;
		if ( revision != SafeguardMenu.State().Revision ) Display( SafeguardMenu.State().Reply );
		if ( pending && now >= until )
		{
			pending = false;
			data.Clear();
			target = Guid.Empty;
			Render();
			status.Text = SafeguardPhrase.Resolve( "#safeguard.page.retry" );
		}
		if ( now < next ) return;
		next = now + 1;
		if ( !pending && grantEnd > 0 && now >= grantEnd ) Render();
		if ( SafeguardGameItems.Allows( "sharing" ) && section == -1 && (peers != Connection.All.Count() || (player != Guid.Empty && Connection.Find( player ) == null)) )
		{
			player = Guid.Empty;
			confirm = false;
			Render();
		}
	}

	void Setup()
	{
		if ( body != null ) return;
		StyleSheet.Parse( @"
			@import ""/UI/Theme.scss"";
			@mixin component-theme {
				.sg-page {
					width: 100%; min-width: 0; flex-direction: column; color: $ui-text;
					font-family: $body-font; font-size: $ui-settings-font; pointer-events: all;
					.sg-block, .sg-rule { width: 100%; min-width: 0; flex-direction: column; gap: $hud-radius; flex-shrink: 0; }
					.sg-block { padding: $hud-radius-sm; }
					.sg-rule { background-color: $ui-well; padding: $hud-radius; border-radius: $ui-menu-radius; }
					.sg-line { min-width: 0; flex-direction: row; gap: $hud-radius; width: 100%; flex-shrink: 0; flex-wrap: wrap; align-items: center; }
					.sg-title { @include ui-section-header; margin-top: $hud-radius; }
					.sg-copy, .sg-title, .sg-caption { white-space: normal; min-width: 0; max-width: 100%; height: auto; }
					.sg-copy, .sg-title { flex-shrink: 0; }
					.sg-block > .sg-copy, .sg-rule > .sg-copy { width: 100%; padding: 2px 0; }
					.sg-caption { flex-shrink: 1; text-align: center; pointer-events: none; }
					.sg-builder .sg-caption { white-space: nowrap; text-overflow: ellipsis; overflow: hidden; }
					.sg-permission .sg-copy { flex-grow: 1; }
					.sg-permission .sg-btn { flex-grow: 0; min-width: 40%; }
					.sg-btn { @include ui-sidebar-row; height: auto; min-height: $ui-menu-control-height; min-width: 76px; max-width: 100%; flex-shrink: 0;
						padding: 6px $hud-radius; border-radius: $ui-menu-radius; flex-grow: 1; align-items: center;
						justify-content: center; background-color: $ui-well;
						&.selected { @include ui-selected( $ui-catalog-selected-bg ); .sg-caption { color: $ui-selected-text; } }
					}
					.sg-input { @include ui-text-entry; min-width: 96px; max-width: 100%; width: 48%; flex-shrink: 0; min-height: $ui-menu-control-height; flex-grow: 1; }
				}
			}
			@import ""/UI/Theme/Apply.scss"";", true );
		body = AddChild<Panel>( "sg-block" );
	}

	Panel Button( Panel parent, string text, Action action, bool selected, string tip = null )
	{
		var button = parent.AddChild<Panel>( "sg-btn" );
		button.SetClass( "selected", selected );
		button.Tooltip = tip ?? SafeguardPhrase.Resolve( text + "_tip" );
		button.AddChild<Label>( "sg-caption" ).Text = SafeguardPhrase.Resolve( text );
		button.AddEventListener( "onclick", e =>
		{
			e.StopPropagation();
			if ( !pending && button.Parent != null ) action();
		} );
		return button;
	}

	public void Section( string text ) { body.AddChild<Label>( "sg-title" ).Text = SafeguardPhrase.Resolve( text ); }
	public void Note( string text ) { body.AddChild<Label>( "sg-copy" ).Text = SafeguardPhrase.Resolve( text ); }

	void Send( string op, string key, int value )
	{
		if ( pending || !IsPageVisible() ) return;
		if ( op != "read" && !SafeguardGameItems.Allows( op == "rule" ? "server" : "sharing" ) ) return;
		pending = true;
		until = RealTime.Now + 5;
		status.Text = SafeguardPhrase.Resolve( "#safeguard.page.wait" );
		revision = SafeguardMenu.State().Revision;
		var who = op == "trust" || op == "prop" ? player : Guid.Empty;
		SafeguardMenu.Request( op, op == "prop" ? target : Guid.Empty, who, key, value );
	}

	public void Display( string reply )
	{
		started = true;
		Setup();
		revision = SafeguardMenu.State().Revision;
		pending = false;
		removal = false;
		confirm = false;
		data.Clear();
		foreach ( var line in (reply ?? "").Split( '\n' ) )
		{
			var at = line.IndexOf( '=' );
			if ( at > 0 ) data[line.Substring( 0, at )] = line.Substring( at + 1 ).Trim();
		}
		target = Guid.Empty;
		if ( data.TryGetValue( "target", out var raw ) && Guid.TryParse( raw, out var id ) ) target = id;
		received = RealTime.Now;
		Render();
	}

	bool Admin() => SafeguardGameItems.Allows( "server" ) && data.TryGetValue( "admin", out var flag ) && flag == "1";

	public void AdminSection( int index )
	{
		removal = false;
		section = Admin() && index >= 0 && index < 5 ? index : -1;
		confirm = false;
		Render();
	}

	void Render()
	{
		grantEnd = 0;
		body.DeleteChildren( true );
		var sharing = SafeguardGameItems.Allows( "sharing" );
		if ( !Admin() ) section = -1;
		else if ( !sharing && section < 0 ) section = 0;
		if ( !IsPageVisible() ) return;
		var nav = body.AddChild<Panel>( "sg-line" );
		if ( sharing ) Button( nav, "#safeguard.page.sharing", () => AdminSection( -1 ), section < 0 ).AddClass( "sg-player" );
		if ( Admin() ) Button( nav, "#safeguard.page.server", () => AdminSection( 0 ), section >= 0 ).AddClass( "sg-admin" );
		Button( nav, "#safeguard.page.refresh", () => Send( "read", "", 0 ), false );
		status = body.AddChild<Label>( "sg-copy" );
		data.TryGetValue( "result", out var result );
		status.Text = SafeguardPhrase.Resolve( result == "ok" ? "#safeguard.page.ready" : result == "busy" ? "#safeguard.page.busy" :
			result == "missing" ? "#safeguard.page.missing" : pending ? "#safeguard.page.wait" : "#safeguard.page.denied" );
		if ( section < 0 ) { if ( sharing ) Sharing(); return; }
		var tabs = body.AddChild<Panel>( "sg-line" );
		Button( tabs, "#safeguard.page.grants", () => AdminSection( 0 ), section == 0 );
		Button( tabs, "#safeguard.page.motion", () => AdminSection( 1 ), section == 1 );
		Button( tabs, "#safeguard.page.damage", () => AdminSection( 2 ), section == 2 );
		Button( tabs, "#safeguard.page.guards", () => AdminSection( 3 ), section == 3 );
		Button( tabs, "#safeguard.page.pickups", () => AdminSection( 4 ), section == 4 );
		SafeguardUtilityRules.Build( this, data, section );
	}

	void Sharing()
	{
		peers = Connection.All.Count();
		Section( "#safeguard.page.builders" );
		Note( "#safeguard.page.scope" );
		var count = 0;
		foreach ( var other in Connection.All )
		{
			if ( other == Connection.Local || other.Id == Guid.Empty ) continue;
			var id = other.Id;
			count++;
			var pick = Button( body, "", () => { player = id; confirm = false; Render(); }, player == id, SafeguardPhrase.Resolve( "#safeguard.page.builder_tip" ) );
			pick.AddClass( "sg-builder" );
			var name = pick.Children.OfType<Label>().FirstOrDefault();
			if ( name == null ) continue;
			name.Tokenize = false;
			name.Text = other.DisplayName;
		}
		if ( count == 0 ) Note( "#safeguard.page.solo" );
		if ( player != Guid.Empty && Connection.Find( player ) != null )
		{
			Section( "#safeguard.page.prop" );
			if ( target == Guid.Empty ) Note( "#safeguard.page.aim" );
			else Permissions( "prop" );
			Section( "#safeguard.page.trusted" );
			Note( "#safeguard.page.broad" );
			Permissions( "trust" );
		}
		Section( "#safeguard.page.reset" );
		Note( "#safeguard.page.clearhint" );
		Button( body, confirm ? "#safeguard.page.confirm" : "#safeguard.page.clear", () =>
		{
			if ( confirm ) Send( "clear", "", 0 );
			else { confirm = true; Render(); }
		}, confirm ).AddClass( "sg-clear" );
		if ( confirm ) Button( body, "#safeguard.page.cancel", () => { confirm = false; Render(); }, false );
	}

	void Permissions( string op )
	{
		Permission( op, "locks", "#safeguard.page.locks" );
		Permission( op, "collisions", "#safeguard.page.collisions" );
		Permission( op, "keypad", "#safeguard.page.keypad" );
	}

	void Permission( string op, string key, string title )
	{
		var line = body.AddChild<Panel>( "sg-line" );
		line.AddClass( "sg-permission" );
		line.AddChild<Label>( "sg-copy" ).Text = SafeguardPhrase.Resolve( title );
		var tip = SafeguardPhrase.Resolve( title + "_tip" ) + " " + SafeguardPhrase.Resolve( "#safeguard.page." + op + "_tip" );
		var active = false;
		if ( data.TryGetValue( op + "." + player + "." + key, out var raw ) &&
			int.TryParse( raw, out var seconds ) && seconds > RealTime.Now - received )
		{
			active = true;
			if ( grantEnd == 0 || received + seconds < grantEnd ) grantEnd = received + seconds;
		}
		if ( active ) tip += " " + SafeguardPhrase.Resolve( "#safeguard.page.revoke_tip" );
		Button( line, active ? "#safeguard.page.revoke" : "#safeguard.page.grant",
			() => Send( op, key, active ? 0 : 1 ), active, tip );
	}

	public void Rule( Dictionary<string,string> values, string key, string title, int step, int minimum = 0, int maximum = 1 )
	{
		if ( !Admin() || !values.TryGetValue( key, out var raw ) || !int.TryParse( raw, out var value ) ) return;
		var box = body.AddChild<Panel>( "sg-rule" );
		var tip = SafeguardPhrase.Resolve( title + "_tip" );
		box.Tooltip = tip;
		box.AddChild<Label>( "sg-copy" ).Text = SafeguardPhrase.Resolve( title );
		var line = box.AddChild<Panel>( "sg-line" );
		if ( step <= 0 )
		{
			Button( line, step == 0 ? "#safeguard.page.off" : "#safeguard.page.freeze", () => Send( "rule", key, 0 ), value == 0, tip );
			Button( line, step == 0 ? "#safeguard.page.on" : removal ? "#safeguard.page.danger" : "#safeguard.page.remove", () =>
			{
				if ( step < 0 && value == 0 && !removal ) { removal = true; Render(); }
				else Send( "rule", key, 1 );
			}, value == 1, tip );
			return;
		}
		var entry = line.AddChild<TextEntry>( "sg-input" );
		entry.Text = raw;
		var range = minimum + " – " + maximum;
		var hint = box.AddChild<Label>( "sg-copy" );
		hint.Text = range;
		entry.Tooltip = tip + " " + range;
		Button( line, "#safeguard.page.apply", () =>
		{
			if ( !int.TryParse( entry.Text, out var number ) || number < minimum || number > maximum )
			{
				hint.Text = SafeguardPhrase.Resolve( "#safeguard.page.number" ) + " " + range;
				return;
			}
			if ( key == "MaxThrowSpeed" || key == "FreezeThrowAbove" )
			{
				if ( !values.TryGetValue( "MaxThrowSpeed", out var a ) || !int.TryParse( a, out var cap ) ||
					!values.TryGetValue( "FreezeThrowAbove", out var b ) || !int.TryParse( b, out var freeze ) ) return;
				if ( key == "MaxThrowSpeed" ) cap = number;
				else freeze = number;
				if ( freeze > 0 && freeze < cap )
				{
					hint.Text = SafeguardPhrase.Resolve( "#safeguard.page.threshold" ) + " " + range;
					return;
				}
			}
			Send( "rule", key, number );
		}, false, entry.Tooltip );
	}
}
