/// <summary>
/// Only loaded by Buildkit Play. Frame gaps include engine, rendering and test work.
/// Meter deltas cover measured host lanes only. No per-frame scene scans, strings or I/O.
/// </summary>
public sealed class BuildkitPlayMeter : Component
{
	const int Capacity = 512;
	const double SlowMs = 33.333;
	readonly int[] fixedSteps = new int[Capacity];
	readonly bool[] resets = new bool[Capacity];
	readonly double[] previousFixed = new double[Capacity];
	readonly double[] beforeDriver = new double[Capacity];
	readonly double[] forecast = new double[Capacity];
	int steps;
	readonly double[] stamps = new double[Capacity];
	readonly double[] gaps = new double[Capacity];
	readonly double[] circuit = new double[Capacity];
	readonly double[] blueprint = new double[Capacity];
	readonly double[] stack = new double[Capacity];
	readonly long[] align = new long[Capacity];
	readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
	double previous, lastCircuit, lastBlueprint, lastStack, nextReport;
	long lastAlign;
	int frames, slow, peak = -1;
	double worst;

	// Observe the addon before installing the optional Play consumer.
	bool observed;
	System.Action releaseSafeguard;

	protected override void OnDestroy()
	{
		releaseSafeguard?.Invoke();
		releaseSafeguard = null;
	}

	void ObserveSafeguard()
	{
		var hostPresent = Networking.IsHost && Scene.GetAllComponents<SafeguardHost>().Any( x => x.IsValid() && !x.GameObject.IsDestroyed );
		var viewPresent = Scene.GetAllComponents<SafeguardGhostView>().Any( x => x.IsValid() && !x.GameObject.IsDestroyed );
		if ( !viewPresent || (Networking.IsHost && !hostPresent) ) return;
		observed = true;
		Log.Info( $"[Safeguard startup] host={hostPresent} view={viewPresent}" );
		if ( Networking.IsHost ) releaseSafeguard = BuildkitSafeguardBridge.Install();
	}

	protected override void OnEnabled()
	{
		previous = 0;
		steps = 0;
		peak = -1;
	}

	protected override void OnFixedUpdate() => steps++;

	protected override void OnUpdate()
	{
		if ( !observed ) ObserveSafeguard();
		var now = clock.Elapsed.TotalMilliseconds;
		var c = CircuitTickMeter.State().TotalMs;
		var b = BlueprintTickMeter.State().TotalMs;
		var s = StackTickMeter.State().TotalMs;
		var a = AlignServerHost.Meter().Measured;
		if ( previous > 0 )
		{
			var index = frames % Capacity;
			var gap = now - previous;
			stamps[index] = now;
			fixedSteps[index] = steps;
			resets[index] = c < lastCircuit || b < lastBlueprint || s < lastStack || a < lastAlign;
			previousFixed[index] = double.NaN;
			beforeDriver[index] = double.NaN;
			forecast[index] = double.NaN;
			gaps[index] = gap;
			circuit[index] = Math.Max( 0.0, c - lastCircuit );
			blueprint[index] = Math.Max( 0.0, b - lastBlueprint );
			stack[index] = Math.Max( 0.0, s - lastStack );
			align[index] = Math.Max( 0L, a - lastAlign );
			frames++;
			worst = Math.Max( worst, gap );
			if ( gap >= SlowMs )
			{
				slow++;
				if ( peak < 0 || gap > gaps[peak] )
				{
					peak = index;
					// Only look up a driver when a measured Blueprint step coincided with a new slow peak.
					if ( steps > 0 && b > lastBlueprint )
					{
						var driver = BlueprintPasteDriver.Find( Scene );
						if ( driver.IsValid() )
						{
							previousFixed[index] = driver.PreviousFixedMs;
							beforeDriver[index] = driver.BeforeDriverMs;
							forecast[index] = driver.PredictedSliceMs;
						}
					}
				}
			}
			if ( peak >= 0 && (now >= nextReport || (index + 1) % Capacity == peak) )
			{
				Log.Info( "[Buildkit Play] " + Describe( peak ) );
				nextReport = now + 1000;
				peak = -1;
			}
		}
		steps = 0;
		previous = now;
		lastCircuit = c;
		lastBlueprint = b;
		lastStack = s;
		lastAlign = a;
	}

	string Describe( int index )
	{
		var frame = frames - (frames - 1 - index + Capacity) % Capacity;
		return $"sample={frame} at={stamps[index]:0.00}ms gap={gaps[index]:0.00}ms Circuit={circuit[index]:0.00}ms Blueprint={blueprint[index]:0.00}ms Stack={stack[index]:0.00}ms AlignRequests={align[index]}" +
			$" steps={fixedSteps[index]} reset={resets[index]} priorFixedMs={previousFixed[index]:0.00} beforeDriverMs={beforeDriver[index]:0.00} estimateMs={forecast[index]:0.00}";
	}

	/// <summary>Frame barrier for the Play runner. The owner cancels pending work on scene teardown.</summary>
	public async System.Threading.Tasks.Task<int> NextFrame()
	{
		await Task.Frame();
		return frames;
	}

	public string Summary()
	{
		if ( frames == 0 ) return "Waiting for second update";
		var largest = 0;
		for ( var i = 1; i < Math.Min( frames, Capacity ); i++ )
			if ( gaps[i] > gaps[largest] ) largest = i;
		return $"frames={frames} slow={slow} worst={worst:0.00}ms last={gaps[(frames - 1) % Capacity]:0.00}ms previous={gaps[(frames + Capacity - 2) % Capacity]:0.00}ms recent peak " + Describe( largest );
	}
}
