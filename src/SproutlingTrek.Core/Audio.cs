namespace SproutlingTrek.Core;

/// <summary>Makes the game's little sound effects from scratch (no sample files).</summary>
public static class SoundSynth
{
    public const int SampleRate = 22050;

    private static float[] Tone(double seconds, Func<double, double> freqAt, Func<double, double> envAt, double square = 0)
    {
        int n = (int)(seconds * SampleRate);
        var buf = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)SampleRate;
            double p = t / seconds;
            phase += 2 * Math.PI * freqAt(p) / SampleRate;
            double s = Math.Sin(phase);
            if (square > 0) s = (1 - square) * s + square * Math.Sign(s);
            buf[i] = (float)(s * envAt(p));
        }
        return buf;
    }

    private static float[] Noise(double seconds, Func<double, double> envAt, int seed, double smooth)
    {
        int n = (int)(seconds * SampleRate);
        var buf = new float[n];
        var rng = new Random(seed);
        double last = 0;
        for (int i = 0; i < n; i++)
        {
            double r = rng.NextDouble() * 2 - 1;
            last = last * smooth + r * (1 - smooth);
            buf[i] = (float)(last * envAt(i / (double)n) * 2.2);
        }
        return buf;
    }

    private static float[] Concat(params float[][] parts) => parts.SelectMany(p => p).ToArray();

    private static double Decay(double p) => Math.Pow(1 - p, 2);

    public static float[] Make(SoundId id) => id switch
    {
        SoundId.Click => Tone(0.03, _ => 1400, p => 0.35 * (1 - p)),
        SoundId.Pop => Tone(0.07, p => 500 + 500 * p, p => 0.4 * Decay(p)),
        SoundId.Assign => Tone(0.08, p => 900 - 200 * p, p => 0.4 * Decay(p), 0.3),
        SoundId.Saved => Concat(Tone(0.07, _ => 880, p => 0.35 * Decay(p)), Tone(0.12, _ => 1320, p => 0.35 * Decay(p))),
        SoundId.Splat => Noise(0.2, p => 0.6 * Decay(p), 7, 0.8),
        SoundId.Bloop => Tone(0.25, p => 300 - 180 * p, p => 0.45 * Decay(p)),
        SoundId.Clink => Concat(Tone(0.05, _ => 2000, p => 0.3 * Decay(p)), Tone(0.05, _ => 2400, p => 0.3 * Decay(p))),
        SoundId.Denied => Tone(0.12, _ => 160, p => 0.35 * (1 - p), 0.6),
        SoundId.Wake => Concat(Tone(0.06, _ => 660, p => 0.35 * Decay(p)), Tone(0.1, p => 880 + 120 * p, p => 0.35 * Decay(p))),
        SoundId.Puff => Concat(Tone(0.05, p => 420 + 500 * p, p => 0.4 * (1 - p)), Noise(0.45, p => 0.5 * Decay(p), 21, 0.55)),
        SoundId.Win => Concat(
            Tone(0.12, _ => 523, p => 0.35 * Decay(p)), Tone(0.12, _ => 659, p => 0.35 * Decay(p)),
            Tone(0.12, _ => 784, p => 0.35 * Decay(p)), Tone(0.35, _ => 1047, p => 0.35 * Decay(p))),
        SoundId.Lose => Concat(
            Tone(0.18, _ => 392, p => 0.35 * Decay(p)), Tone(0.18, _ => 330, p => 0.35 * Decay(p)),
            Tone(0.4, _ => 262, p => 0.35 * Decay(p))),
        _ => Array.Empty<float>(),
    };
}

/// <summary>
/// Mixes sound effects and a gentle, original background tune into 16-bit mono samples.
/// Thread-safe: the host's audio thread calls <see cref="Fill"/> while the game calls <see cref="Play"/>.
/// </summary>
public sealed class Mixer : ISoundOut
{
    private readonly Dictionary<SoundId, float[]> _bank = new();
    private readonly List<(float[] Data, int Pos)> _voices = new();
    private readonly object _gate = new();
    private long _musicSample;

    public Mixer()
    {
        foreach (SoundId id in Enum.GetValues<SoundId>()) _bank[id] = SoundSynth.Make(id);
    }

    public bool SoundOn { get; set; } = true;
    public bool MusicOn { get; set; } = true;
    public float MusicVolume { get; set; } = 0.11f;

    public void Play(SoundId id)
    {
        if (!SoundOn) return;
        lock (_gate)
        {
            // Avoid a wall of identical sounds when many happen in the same moment.
            if (_voices.Count(v => v.Data == _bank[id] && v.Pos < 600) >= 1) return;
            if (_voices.Count > 12) _voices.RemoveAt(0);
            _voices.Add((_bank[id], 0));
        }
    }

    // An original eight-bar tune: bass roots and a soft melody, in A minor / C major.
    private static readonly int[] Roots = { 57, 53, 48, 55, 57, 53, 55, 52 };
    private static readonly int[] Melody =
    {
        69, -1, 72, 71, 69, -1, 64, -1,
        65, -1, 69, 67, 65, 64, 62, -1,
        64, -1, 67, -1, 72, 71, 67, -1,
        71, -1, 67, 69, 71, -1, 74, -1,
        76, -1, 74, 72, 69, -1, 72, -1,
        69, 72, 77, -1, 76, 74, 72, -1,
        71, -1, 74, -1, 71, 67, 69, 71,
        72, -1, 71, -1, 69, -1, -1, -1,
    };

    private const double StepSeconds = 0.25;

    private static double Freq(int midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

    private double MusicSample(long n)
    {
        double t = n / (double)SoundSynth.SampleRate;
        int step = (int)(t / StepSeconds);
        double inStep = t - step * StepSeconds;
        int bar = (step / 8) % Roots.Length;
        int idx = step % Melody.Length;

        double s = 0;
        // bass: one note per bar, plucked on beats 1 and 3
        int bassStep = step % 8;
        int lastPluck = bassStep < 4 ? 0 : 4;
        double bassT = (bassStep - lastPluck) * StepSeconds + inStep;
        double bf = Freq(Roots[bar] - 12);
        s += 0.5 * Math.Sin(2 * Math.PI * bf * bassT) * Math.Exp(-bassT * 2.2);
        // arpeggio sparkle
        int[] chord = { 0, 4, 7, 12 };
        bool minor = Roots[bar] is 57 or 52;
        int third = minor ? 3 : 4;
        int arpNote = Roots[bar] + (step % 4 == 1 ? third : step % 4 == 2 ? 7 : step % 4 == 3 ? 12 : 0) + 12;
        _ = chord;
        s += 0.18 * Math.Sin(2 * Math.PI * Freq(arpNote) * inStep) * Math.Exp(-inStep * 9);
        // melody, holding through rests
        int m = Melody[idx];
        int back = 0;
        while (m < 0 && back < 3)
        {
            back++;
            m = Melody[(idx - back + Melody.Length) % Melody.Length];
        }
        if (m > 0)
        {
            double mt = inStep + back * StepSeconds;
            double env = Math.Min(1, mt * 40) * Math.Exp(-mt * 2.5);
            double f = Freq(m);
            s += 0.45 * env * (Math.Sin(2 * Math.PI * f * mt) + 0.25 * Math.Sin(4 * Math.PI * f * mt));
        }
        return s;
    }

    public void Fill(short[] buffer)
    {
        lock (_gate)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                double s = 0;
                if (MusicOn) s += MusicSample(_musicSample) * MusicVolume;
                _musicSample++;
                for (int v = 0; v < _voices.Count; v++)
                {
                    var (data, pos) = _voices[v];
                    if (pos < data.Length) s += data[pos] * 0.8;
                    _voices[v] = (data, pos + 1);
                }
                buffer[i] = (short)(Math.Clamp(s, -1, 1) * 30000);
            }
            _voices.RemoveAll(v => v.Pos >= v.Data.Length);
        }
    }
}
