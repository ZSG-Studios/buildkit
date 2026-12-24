// Offline formant synthesizer for the Speaker's clips. Original code, no recordings and no system voices.
using System;
using System.Collections.Generic;
using System.IO;

public static class Synth
{
	public const int Rate = 16000;
	// One glottal period for syllable pieces. Every piece puts its pulses at multiples of this from its
	// own start and is cut at multiples of it, so two halves of a vowel join in phase.
	public const int Period = 140;
	// Tuning, set by the clarity check.
	public static double Stretch = 1.4, Noise = 0.8, Bandwidth = 1.8, Lift = 0.72, Breath = 0.35, Glide = 1.4;
	public static double Burst = 12, Aspirate = 45, Pitch = 105, Nasal = 0.55, Liquid = 0.65, Open = 0.48;

	class Frame { public double F1, F2, F3, Av, Ah, Af, Fc, Bw, Nasal; }
	class Phone { public double F1, F2, F3, G1, G2, G3; public int Ms; public string Kind; public double Fc, Bw, Noise; public bool Voiced, Glide; }

	static Phone V( double f1, double f2, double f3, int ms ) { return new Phone { Kind = "vowel", F1 = f1, F2 = f2, F3 = f3, Ms = ms, Voiced = true }; }
	static Phone D( double f1, double f2, double f3, double g1, double g2, double g3 ) { return new Phone { Kind = "vowel", F1 = f1, F2 = f2, F3 = f3, G1 = g1, G2 = g2, G3 = g3, Glide = true, Ms = 180, Voiced = true }; }
	static Phone S( string kind, double f1, double f2, double f3, int ms ) { return new Phone { Kind = kind, F1 = f1, F2 = f2, F3 = f3, Ms = ms, Voiced = true }; }
	static Phone Fr( double f2, double fc, double bw, double noise, bool voiced, int ms ) { return new Phone { Kind = "fric", F1 = 300, F2 = f2, F3 = 2600, Fc = fc, Bw = bw, Noise = noise, Voiced = voiced, Ms = ms }; }
	static Phone St( double f2, double fc, double bw, double noise, bool voiced ) { return new Phone { Kind = "stop", F1 = 220, F2 = f2, F3 = 2600, Fc = fc, Bw = bw, Noise = noise, Voiced = voiced, Ms = 90 }; }

	static readonly Dictionary<string, Phone> Phones = new Dictionary<string, Phone>
	{
		{ "IY", V( 280, 2280, 3000, 150 ) }, { "IH", V( 400, 1980, 2560, 100 ) }, { "EH", V( 550, 1820, 2500, 115 ) },
		{ "AE", V( 690, 1700, 2420, 150 ) }, { "AA", V( 730, 1100, 2440, 150 ) }, { "AO", V( 580, 860, 2420, 150 ) },
		{ "UH", V( 450, 1040, 2250, 100 ) }, { "UW", V( 310, 900, 2240, 140 ) }, { "AH", V( 620, 1200, 2400, 105 ) },
		{ "ER", V( 480, 1340, 1650, 150 ) },
		{ "EY", D( 520, 1850, 2550, 330, 2200, 2800 ) }, { "AY", D( 730, 1150, 2450, 380, 2050, 2650 ) },
		{ "OY", D( 540, 850, 2420, 380, 2050, 2650 ) }, { "AW", D( 730, 1200, 2450, 420, 900, 2300 ) },
		{ "OW", D( 560, 1000, 2400, 350, 830, 2250 ) },
		{ "W", S( "glide", 300, 650, 2200, 70 ) }, { "Y", S( "glide", 270, 2250, 3000, 60 ) },
		{ "R", S( "glide", 330, 1100, 1400, 80 ) }, { "L", S( "glide", 360, 1050, 2900, 75 ) },
		{ "M", S( "nasal", 260, 1000, 2150, 80 ) }, { "N", S( "nasal", 260, 1650, 2550, 70 ) }, { "NG", S( "nasal", 260, 2100, 2650, 85 ) },
		{ "F", Fr( 1100, 4800, 4000, 0.16, false, 110 ) }, { "V", Fr( 1100, 4800, 4000, 0.10, true, 75 ) },
		{ "TH", Fr( 1400, 5500, 3500, 0.13, false, 105 ) }, { "DH", Fr( 1400, 4500, 3500, 0.05, true, 55 ) },
		{ "S", Fr( 1700, 5800, 1100, 0.55, false, 120 ) }, { "Z", Fr( 1700, 5800, 1100, 0.30, true, 90 ) },
		{ "SH", Fr( 1900, 2900, 1100, 0.55, false, 120 ) }, { "ZH", Fr( 1900, 2900, 1100, 0.30, true, 85 ) },
		{ "HH", new Phone { Kind = "asp", F1 = 500, F2 = 1500, F3 = 2500, Ms = 75 } },
		{ "P", St( 800, 1000, 1500, 0.35, false ) }, { "B", St( 800, 800, 1500, 0.20, true ) },
		{ "T", St( 1750, 4600, 2200, 0.55, false ) }, { "D", St( 1750, 4000, 2200, 0.30, true ) },
		{ "K", St( 2100, 2200, 700, 0.60, false ) }, { "G", St( 2100, 2000, 700, 0.35, true ) },
		{ "CH", St( 1900, 3000, 1200, 0.60, false ) }, { "JH", St( 1900, 2900, 1200, 0.35, true ) },
	};

	public static bool IsVowel( string p ) { return Phones[p].Kind == "vowel"; }

	static void Add( List<Frame> track, int samples, double f1, double f2, double f3, double av, double ah, double af, double fc, double bw, double nasal )
	{
		for ( var i = 0; i < samples; i++ )
			track.Add( new Frame { F1 = f1, F2 = f2, F3 = f3, Av = av, Ah = ah, Af = af, Fc = fc, Bw = bw, Nasal = nasal } );
	}

	static int Ms( double ms ) { return (int)(ms * Rate / 1000.0); }

	// Returns the sample where each phone starts and how long it is.
	static List<Frame> Track( string[] phones, double[] scale, List<int> starts, List<int> lengths )
	{
		var t = new List<Frame>();
		for ( var k = 0; k < phones.Length; k++ )
		{
			var p = Phones[phones[k]];
			var next = k + 1 < phones.Length ? Phones[phones[k + 1]] : null;
			var prev = k > 0 ? Phones[phones[k - 1]] : null;
			var begin = t.Count;
			var n = Ms( p.Ms * scale[k] * Stretch );
			if ( p.Kind == "vowel" )
			{
				// Even number of periods: the middle falls on a pulse.
				n = Math.Max( 2, (int)Math.Round( n / (2.0 * Period) ) ) * 2 * Period;
				for ( var i = 0; i < n; i++ )
				{
					var a = p.Glide ? Math.Min( 1, Math.Max( 0, (i / (double)n - 0.25) / 0.6 ) ) : 0;
					Add( t, 1, p.F1 + (p.G1 - p.F1) * a, p.F2 + (p.G2 - p.F2) * a, p.F3 + (p.G3 - p.F3) * a, 1, 0, 0, 2000, 1000, 0 );
				}
			}
			else if ( p.Kind == "glide" ) Add( t, n, p.F1, p.F2, p.F3, Liquid, 0, 0, 2000, 1000, 0 );
			else if ( p.Kind == "nasal" ) Add( t, n, p.F1, p.F2, p.F3, Nasal, 0, 0, 2000, 1000, 1 );
			else if ( p.Kind == "asp" )
			{
				var v = next ?? p;
				Add( t, n, v.F1, v.F2, v.F3, 0, 0.35, 0, 2000, 1000, 0 );
			}
			else if ( p.Kind == "fric" )
			{
				var f2 = next != null && next.Kind == "vowel" ? (p.F2 + next.F2) / 2 : p.F2;
				Add( t, n, p.F1, f2, p.F3, p.Voiced ? 0.28 : 0, 0, p.Noise, p.Fc, p.Bw, 0 );
			}
			else
			{
				// Closure, burst, then breath into the following sound for unvoiced stops.
				var affricate = phones[k] == "CH" || phones[k] == "JH";
				Add( t, Ms( p.Voiced ? 55 : 65 ) , p.F1, p.F2, p.F3, p.Voiced ? 0.10 : 0, 0, 0, p.Fc, p.Bw, 0 );
				Add( t, Ms( affricate ? 80 : Burst ), p.F1, p.F2, p.F3, p.Voiced ? 0.15 : 0, 0, p.Noise, p.Fc, p.Bw, 0 );
				var after = next != null && (next.Kind == "vowel" || next.Kind == "glide") ? next : null;
				var f1 = after != null ? (p.F1 + after.F1) / 2 : p.F1;
				var f2b = after != null ? (p.F2 + after.F2) / 2 : p.F2;
				var f3 = after != null ? after.F3 : p.F3;
				if ( !p.Voiced && !affricate ) Add( t, Ms( after != null ? Aspirate : 30 ), f1, f2b, f3, 0, after != null ? 0.22 : 0.08, after != null ? 0 : p.Noise * 0.3, p.Fc, p.Bw, 0 );
				else if ( after != null ) Add( t, Ms( 15 ), f1, f2b, f3, 0.6, 0, 0, p.Fc, p.Bw, 0 );
			}
			starts.Add( begin );
			lengths.Add( t.Count - begin );
		}
		return t;
	}

	static double[] Smooth( double[] x, int window )
	{
		var y = new double[x.Length];
		double sum = 0; var count = 0;
		for ( var i = -window / 2; i < x.Length; i++ )
		{
			var add = i + window / 2; var drop = i - window / 2 - 1;
			if ( add < x.Length ) { sum += x[add]; count++; }
			if ( drop >= 0 ) { sum -= x[drop]; count--; }
			if ( i >= 0 ) y[i] = sum / count;
		}
		return y;
	}

	class Res
	{
		double y1, y2, x1, x2;
		// Unity gain at 0 Hz, as a vocal tract formant.
		public double Low( double x, double f, double bw )
		{
			var r = Math.Exp( -Math.PI * bw / Rate );
			var b = 2 * r * Math.Cos( 2 * Math.PI * f / Rate );
			var c = -r * r;
			var y = (1 - b - c) * x + b * y1 + c * y2;
			y2 = y1; y1 = y; return y;
		}
		// Band pass with unity gain at its centre, for frication noise.
		public double Band( double x, double f, double bw )
		{
			var r = Math.Exp( -Math.PI * bw / Rate );
			var y = (1 - r) * (x - x2) + 2 * r * Math.Cos( 2 * Math.PI * f / Rate ) * y1 - r * r * y2;
			x2 = x1; x1 = x; y2 = y1; y1 = y; return y;
		}
		public double Zero( double x, double f, double bw )
		{
			var r = Math.Exp( -Math.PI * bw / Rate );
			var b = 2 * r * Math.Cos( 2 * Math.PI * f / Rate );
			var c = -r * r;
			var y = (x - b * x1 - c * x2) / (1 - b - c);
			x2 = x1; x1 = x; return y;
		}
	}

	// pitch: null holds one Period (syllable pieces), else Hz at each sample.
	static double[] Render( List<Frame> t, Func<double, double> pitch )
	{
		var n = t.Count;
		double[] f1 = new double[n], f2 = new double[n], f3 = new double[n], av = new double[n], ah = new double[n], af = new double[n], nasal = new double[n];
		for ( var i = 0; i < n; i++ ) { f1[i] = t[i].F1; f2[i] = t[i].F2; f3[i] = t[i].F3; av[i] = t[i].Av; ah[i] = t[i].Ah; af[i] = t[i].Af; nasal[i] = t[i].Nasal; }
		f1 = Smooth( f1, Ms( 35 * Glide ) ); f2 = Smooth( f2, Ms( 45 * Glide ) ); f3 = Smooth( f3, Ms( 45 * Glide ) );
		av = Smooth( av, Ms( 10 ) ); ah = Smooth( ah, Ms( 8 ) ); af = Smooth( af, Ms( 4 ) ); nasal = Smooth( nasal, Ms( 10 ) );
		var random = new Random( 7 );
		Res r1 = new Res(), r2 = new Res(), r3 = new Res(), r4 = new Res(), r5 = new Res(), nz = new Res(), np = new Res(), fr = new Res(), fr2 = new Res();
		var output = new double[n];
		double phase = 0, last = 0, lastOut = 0;
		var period = (double)Period;
		for ( var i = 0; i < n; i++ )
		{
			if ( pitch == null ) phase = (i % Period) / (double)Period;
			else
			{
				phase += 1 / period;
				if ( phase >= 1 ) { phase -= 1; period = Rate / pitch( i / (double)n ); }
			}
			// Rosenberg pulse, differentiated for lip radiation.
			double g = 0;
			if ( phase < Open ) g = 0.5 * (1 - Math.Cos( Math.PI * phase / Open ));
			else if ( phase < Open * 1.4 ) g = Math.Cos( Math.PI * (phase - Open) / (Open * 0.8) );
			var voice = (g - last) * 9; last = g;
			var noise = random.NextDouble() * 2 - 1;
			var x = voice * av[i] + noise * ah[i] * Breath;
			x = r1.Low( x, f1[i], 70 * Bandwidth );
			x = r2.Low( x, f2[i], 100 * Bandwidth );
			x = r3.Low( x, f3[i], 160 * Bandwidth );
			x = r4.Low( x, 3500, 250 );
			x = r5.Low( x, 4500, 350 );
			var nose = np.Low( nz.Zero( x, 900, 200 ), 270, 100 );
			x = x * (1 - nasal[i]) + nose * nasal[i];
			var frication = fr.Band( noise, t[i].Fc, t[i].Bw ) + 0.4 * fr2.Band( noise, Math.Min( 7000, t[i].Fc * 1.35 ), t[i].Bw );
			var y = x + frication * af[i] * Noise;
			// Gentle high lift so consonants and the upper formants carry.
			output[i] = y - Lift * lastOut; lastOut = y;
		}
		return output;
	}

	static short[] Pcm( double[] x, int from, int to, double gain )
	{
		var data = new short[to - from];
		for ( var i = from; i < to; i++ )
		{
			var v = x[i] * gain;
			// Soft limit: loud vowels round off instead of clipping.
			v = Math.Tanh( v );
			data[i - from] = (short)(v * 30000);
		}
		return data;
	}

	const double Gain = 0.55;

	static void Fade( short[] d, bool start, bool end )
	{
		var n = Math.Min( 64, d.Length );
		for ( var i = 0; i < n; i++ )
		{
			if ( start ) d[i] = (short)(d[i] * i / n);
			if ( end ) d[d.Length - 1 - i] = (short)(d[d.Length - 1 - i] * i / n);
		}
	}

	/// <summary>A whole word with its own intonation. Stressed phones end in "1".</summary>
	public static short[] Word( string spelled )
	{
		var parts = spelled.Split( new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries );
		var phones = new string[parts.Length];
		var scale = new double[parts.Length];
		var stress = -1;
		for ( var i = 0; i < parts.Length; i++ )
		{
			phones[i] = parts[i].TrimEnd( '1' );
			var stressed = parts[i].EndsWith( "1" );
			if ( stressed ) stress = i;
			scale[i] = IsVowel( phones[i] ) ? (stressed ? 1.2 : 0.75) : 1.0;
		}
		// The last syllable is drawn out, as before a pause.
		for ( var i = parts.Length - 1; i >= 0; i-- ) if ( IsVowel( phones[i] ) ) { scale[i] *= 1.15; break; }
		var starts = new List<int>(); var lengths = new List<int>();
		var track = Track( phones, scale, starts, lengths );
		var at = stress < 0 ? 0.3 : (starts[stress] + lengths[stress] * 0.4) / track.Count;
		Func<double, double> pitch = u => Pitch - 18 * u + 16 * Math.Exp( -Math.Pow( (u - at) / 0.18, 2 ) );
		var x = Render( track, pitch );
		var pcm = Pcm( x, 0, x.Length, Gain );
		Fade( pcm, true, true );
		return pcm;
	}

	static short[] Piece( string[] phones, int vowel, int half )
	{
		var scale = new double[phones.Length];
		for ( var i = 0; i < phones.Length; i++ ) scale[i] = 1;
		var starts = new List<int>(); var lengths = new List<int>();
		var track = Track( phones, scale, starts, lengths );
		var x = Render( track, null );
		var from = 0; var to = x.Length;
		if ( vowel >= 0 )
		{
			var middle = (starts[vowel] + lengths[vowel] / 2) / Period * Period;
			// Pulses count from the render's start, so cutting on a multiple keeps both halves in phase.
			if ( half == 0 ) to = middle; else from = middle;
		}
		var pcm = Pcm( x, from, to, Gain );
		Fade( pcm, vowel < 0 || half == 0, vowel < 0 || half == 1 );
		return pcm;
	}

	public static short[] Onset( string c, string v ) { return Piece( new[] { c, v }, 1, 0 ); }
	public static short[] Rime( string v, string c ) { return Piece( new[] { v, c }, 0, 1 ); }
	public static short[] Head( string v ) { return Piece( new[] { v }, 0, 0 ); }
	public static short[] Tail( string v ) { return Piece( new[] { v }, 0, 1 ); }
	public static short[] Single( string c ) { return Piece( new[] { c }, -1, 0 ); }

	// The engine's compiler turns 16 kHz wavs into silent zero-length sounds, so clips are saved at 22.05 kHz.
	public const int OutRate = 22050;
	static short[] Resample( short[] data )
	{
		var result = new short[(int)((long)data.Length * OutRate / Rate)];
		for ( var i = 0; i < result.Length; i++ )
		{
			var at = (double)i * Rate / OutRate;
			double sum = 0, weight = 0;
			for ( var k = (int)at - 7; k <= (int)at + 8; k++ )
			{
				var x = Math.PI * (at - k);
				var w = (Math.Abs( x ) < 1e-9 ? 1 : Math.Sin( x ) / x) * (0.5 + 0.5 * Math.Cos( x / 8 ));
				sum += w * data[Math.Max( 0, Math.Min( data.Length - 1, k ) )];
				weight += w;
			}
			result[i] = (short)Math.Max( -32768, Math.Min( 32767, Math.Round( sum / weight ) ) );
		}
		return result;
	}

	public static void Save( string path, short[] data )
	{
		data = Resample( data );
		using ( var w = new BinaryWriter( File.Create( path ) ) )
		{
			w.Write( new[] { 'R', 'I', 'F', 'F' } ); w.Write( 36 + data.Length * 2 ); w.Write( new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' } );
			w.Write( 16 ); w.Write( (short)1 ); w.Write( (short)1 ); w.Write( OutRate ); w.Write( OutRate * 2 ); w.Write( (short)2 ); w.Write( (short)16 );
			w.Write( new[] { 'd', 'a', 't', 'a' } ); w.Write( data.Length * 2 );
			foreach ( var s in data ) w.Write( s );
		}
	}
}
