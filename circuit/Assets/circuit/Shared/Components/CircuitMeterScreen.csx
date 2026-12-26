[Title( "#circuit.component.text_screen" ), Icon( "speed" )]
public sealed class CircuitMeterScreen : CircuitScreen
{
	// Keep original readings so a range edit rescales the entire trace.
	readonly Queue<double> history = new();
	const int Capacity = 24;
	const float Interval = 0.1f;
	float elapsed;
	float drawnMinimum;
	float drawnMaximum;
	string drawnUnits;
	string ownUnits = "";
	float ownMinimum;
	[Property, ClientEditable, Title( "#circuit.setting.minimum" )] public float Minimum { get => ownMinimum; set { if ( MayEditSettings( Rpc.Caller ) ) ownMinimum = value; } }
	float ownMaximum = 100;
	[Property, ClientEditable, Title( "#circuit.setting.maximum" )] public float Maximum { get => ownMaximum; set { if ( MayEditSettings( Rpc.Caller ) ) ownMaximum = value; } }
	[Property, ClientEditable, Title( "#circuit.setting.units" )] public string Units { get => ownUnits; set { if ( MayEditSettings( Rpc.Caller ) ) ownUnits = value; } }

	[SignalInput] public float Value { get => (float)Number( "Value" ); set => Receive( "Value", value ); }

	// Validate the complete proposed pair before placement or an existing-device edit.
	// Setters cannot validate individually because both ends may move past the old range.
	public static bool Accepts( string entry, string settings, CircuitMeterScreen current = null )
	{
		if ( entry != "display.gauge" && entry != "display.graph" && entry != "display.progress" ) return true;
		var retain = current.IsValid() && current.CatalogId == entry;
		var low = retain ? current.Minimum : 0f;
		var high = retain ? current.Maximum : 100f;
		try
		{
			if ( !string.IsNullOrEmpty( settings ) )
			{
				if ( settings.Length > 65536 || System.Text.Json.Nodes.JsonNode.Parse( settings ) is not System.Text.Json.Nodes.JsonObject obj ) return false;
				foreach ( var pair in obj )
				{
					var min = pair.Key.Equals( "Minimum", StringComparison.OrdinalIgnoreCase );
					if ( !min && !pair.Key.Equals( "Maximum", StringComparison.OrdinalIgnoreCase ) ) continue;
					if ( pair.Key != (min ? "Minimum" : "Maximum") || pair.Value is null ||
						pair.Value.GetValueKind() != System.Text.Json.JsonValueKind.Number ) return false;
					var value = Json.FromNode<float>( pair.Value );
					if ( min ) low = value;
					else high = value;
				}
			}
		}
		catch { return false; }
		return float.IsFinite( low ) && float.IsFinite( high ) && low < high;
	}

	protected override void DefinePorts( CircuitPorts ports )
	{
		ports.Input( "Value", CircuitType.Number );
		DefineScreenPorts( ports );
		ports.Setting( "Minimum", CircuitType.Number );
		ports.Setting( "Maximum", CircuitType.Number );
		ports.Setting( "Units", CircuitType.String );
	}

	// The wired range and unit, else the settings.
	float Low => SettingNumber( "Minimum", Minimum );
	float High => SettingNumber( "Maximum", Maximum );
	string Unit => SettingText( "Units", Units );

	protected override void Evaluate()
	{
		ReadScreenSettings();
		if ( CatalogId != "display.graph" || drawnMinimum != Low || drawnMaximum != High ||
			drawnUnits != Unit || string.IsNullOrEmpty( Showing ) ) Display( false );
	}

	protected override void Think( float delta )
	{
		base.Think( delta );
		if ( CatalogId != "display.graph" || !float.IsFinite( delta ) || delta <= 0 ) return;
		elapsed += delta;
		if ( elapsed + 0.000001f < Interval ) return;
		elapsed = Math.Max( 0, elapsed - Interval );
		if ( elapsed >= Interval ) elapsed = 0;
		Display( true );
	}

	void Display( bool sample )
	{
		var low = drawnMinimum = Low;
		var high = drawnMaximum = High;
		drawnUnits = Unit;
		var span = (double)high - low;
		if ( !double.IsFinite( span ) || span <= 0 ) { Show( "MIN ≥ MAX" ); return; }
		var raw = Number( "Value" );
		var amount = Math.Clamp( (raw - low) / span, 0, 1 );
		var units = drawnUnits ?? "";
		if ( units.Length > 8 ) units = units.Substring( 0, 8 );
		var reading = $"{raw:0.##} {units.Replace( '\n', ' ' ).Replace( '\r', ' ' )}";
		if ( CatalogId == "display.graph" )
		{
			if ( sample )
			{
				if ( history.Count >= Capacity ) history.Dequeue();
				history.Enqueue( raw );
			}
			var trace = new char[history.Count];
			var index = 0;
			foreach ( var point in history )
			{
				var height = Math.Clamp( (point - low) / span, 0, 1 );
				trace[index++] = "▁▂▃▄▅▆▇█"[(int)Math.Round( height * 7 )];
			}
			Show( reading + "\n" + new string( trace ) );
			return;
		}
		if ( CatalogId == "display.gauge" )
		{
			var needle = "←↖↑↗→".Substring( (int)Math.Round( amount * 4 ), 1 );
			Show( $"╭──┬──╮\n{low:0.#}   {needle}   {high:0.#}\n{reading}" );
			return;
		}
		var n = (int)Math.Round( amount * 12 );
		Show( reading + "\n" + "████████████".Substring( 0, n ) + "░░░░░░░░░░░░".Substring( n ) );
	}
}
