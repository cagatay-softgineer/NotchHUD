using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>What the music is doing at one moment, for the Cockpit to move with it. All values are 0 to 1.</summary>
public readonly record struct Pulse(float Level, float Bass, float High, float Kick, int Beats, float[] Bands, double SinceBeat, double Period = 0)
{
    public static readonly Pulse None = new(0, 0, 0, 0, 0, new float[Beat.BandCount], 99);
    public bool Quiet => Level < 0.02f && Kick < 0.02f;
}

/// <summary>
/// Finds the beat in a stream of samples: a spectrum in a few bands, a level that adapts to the volume, and a kick
/// each time the low end jumps clearly above how it has been jumping lately. Samples come in; nothing is kept but
/// the last second of numbers, and nothing leaves the PC.
/// </summary>
public sealed class Beat
{
    public const int BandCount = 24;
    const float Lowest = 30, Highest = 16000;
    const double Gap = 0.27;          // seconds between two kicks at least: 220 beats a minute
    const int Memory = 96;            // steps of onset kept for the threshold, about a second
    internal static float LowHz = 160, Sigma = 1.5f, Sure = 1.6f; // chosen with the music suite: "music tune" and "music tunelive"
    const float LeastRise = 0.3f;     // a kick rises 1.5 or more; a steady tone's wobble 0.03

    readonly int _size, _hop, _rate;
    readonly float[] _window, _ring, _re, _im, _mag, _logWas;
    float _fluxWas, _fluxWas2;
    readonly int[] _bandFrom, _bandTo;
    readonly float[] _bands = new float[BandCount], _bandPeak = new float[BandCount], _shown = new float[BandCount];
    readonly float[] _onsets = new float[Memory];
    int _fill, _since, _onsetAt, _beats;
    float _levelPeak = 1e-4f, _level, _bass, _high, _power = 1, _confidence;
    readonly float[] _odf;            // onsets of the last six seconds, for the tempo
    int _odfAt;
    double _period, _next;
    int _doubt;
    float _rise;
    double _clock, _lastBeat = -99, _silentFor;

    public Beat(int sampleRate)
    {
        _rate = Math.Clamp(sampleRate, 8000, 384000);
        _size = _rate > 64000 ? 2048 : 1024;
        _hop = _size / 2;
        _window = new float[_size];
        for (int i = 0; i < _size; i++) _window[i] = 0.5f - 0.5f * MathF.Cos(MathF.Tau * i / (_size - 1));
        (_ring, _re, _im) = (new float[_size], new float[_size], new float[_size]);
        _mag = new float[_size / 2];
        _logWas = new float[_size / 2];
        _odf = new float[(int)(6.0 * _rate / _hop)];
        (_bandFrom, _bandTo) = (new int[BandCount], new int[BandCount]);
        float binHz = (float)_rate / _size, top = Math.Min(Highest, _rate / 2f - binHz);
        for (int b = 0; b < BandCount; b++)
        {
            float lo = Lowest * MathF.Pow(top / Lowest, (float)b / BandCount), hi = Lowest * MathF.Pow(top / Lowest, (float)(b + 1) / BandCount);
            _bandFrom[b] = Math.Max(1, (int)(lo / binHz));
            _bandTo[b] = Math.Max(_bandFrom[b] + 1, (int)MathF.Ceiling(hi / binHz));
        }
        for (int b = 0; b < BandCount; b++) _bandPeak[b] = 1e-3f;
    }

    public int Rate => _rate;

    /// <summary>The tempo followed, in beats a minute, 0 when there is none; and how clear it is.</summary>
    public (double Bpm, float Sure, float Rise) Tempo => (_period > 0 ? 60 / _period : 0, _confidence, _rise);

    /// <summary>Seconds of sound taken in so far.</summary>
    public double Clock => _clock;

    /// <summary>Takes in samples, one channel, -1 to 1.</summary>
    public void Add(ReadOnlySpan<float> mono)
    {
        foreach (float s in mono)
        {
            _ring[_fill++ % _size] = s;
            if (++_since < _hop || _fill < _size) continue;
            _since = 0;
            Step();
        }
        if (_fill > _size * 64) _fill = _fill % _size + _size; // keeps the position in the ring without growing for ever
    }

    /// <summary>Time without sound, as when the player pauses and Windows sends nothing at all.</summary>
    public void Silence(double seconds)
    {
        int steps = (int)(seconds * _rate / _hop);
        for (int i = 0; i < Math.Min(steps, 200); i++) { Array.Clear(_re); Array.Clear(_im); Analyse(0); }
        if (steps > 200) _clock += (steps - 200) * (double)_hop / _rate;
    }

    void Step()
    {
        int start = _fill - _size;
        double sum = 0;
        for (int i = 0; i < _size; i++)
        {
            float s = _ring[(start + i) % _size];
            sum += s * s;
            _re[i] = s * _window[i];
            _im[i] = 0;
        }
        Fft(_re, _im);
        Analyse(MathF.Sqrt((float)(sum / _size)));
    }

    void Analyse(float rms)
    {
        double dt = (double)_hop / _rate;
        _clock += dt;
        int half = _size / 2;
        for (int i = 0; i < half; i++) _mag[i] = MathF.Sqrt(_re[i] * _re[i] + _im[i] * _im[i]) / _size;

        // Level: loud music and quiet music both move, the level is measured against what it has been lately.
        _silentFor = rms < 2e-4f ? _silentFor + dt : 0;
        _levelPeak = Math.Max(rms, _levelPeak * (float)Math.Exp(-dt / 8)); // forgets a loud song in about 8 s
        _levelPeak = Math.Max(_levelPeak, 0.01f);
        float level = _silentFor > 0.3 ? 0 : Math.Clamp(rms / _levelPeak, 0, 1);
        _level = Follow(_level, level, dt, 0.03, 0.25);

        float bass = 0, high = 0;
        for (int b = 0; b < BandCount; b++)
        {
            float e = 0;
            for (int i = _bandFrom[b]; i < Math.Min(_bandTo[b], half); i++) e += _mag[i];
            e /= Math.Max(1, Math.Min(_bandTo[b], half) - _bandFrom[b]);
            _bandPeak[b] = Math.Max(Math.Max(e, 1e-5f), _bandPeak[b] * (float)Math.Exp(-dt / 6));
            float v = _silentFor > 0.3 ? 0 : Math.Clamp(MathF.Sqrt(e / _bandPeak[b]), 0, 1);
            _bands[b] = v;
            _shown[b] = Follow(_shown[b], v, dt, 0.02, 0.18);
            if (b < 5) bass += v / 5; else if (b >= BandCount - 8) high += v / 8;
        }
        _bass = Follow(_bass, bass, dt, 0.02, 0.2);
        _high = Follow(_high, high, dt, 0.02, 0.2);

        // Onset: how much the low end rose, on a log scale, so a rise counts as a ratio and the volume does not matter.
        int lowTo = Math.Min(Math.Max(2, (int)MathF.Ceiling(LowHz * _size / _rate)), half);
        float flux = 0;
        for (int i = 1; i < lowTo; i++)
        {
            float l = MathF.Log(1 + 1000 * _mag[i] / _levelPeak), rise = l - _logWas[i];
            if (rise > 0) flux += rise;
            _logWas[i] = l;
        }
        flux = _silentFor > 0 ? 0 : flux / (lowTo - 1);
        _odf[_odfAt++ % _odf.Length] = flux;
        if (_onsetAt % 24 == 0) Track();

        float mean = 0, sq = 0;
        foreach (float o in _onsets) { mean += o; sq += o * o; }
        mean /= Memory;
        float spread = MathF.Sqrt(Math.Max(0, sq / Memory - mean * mean));
        bool peak = _fluxWas > flux && _fluxWas >= _fluxWas2 && _fluxWas > mean + Sigma * spread;
        _onsets[_onsetAt++ % Memory] = flux;
        (_fluxWas2, _fluxWas) = (_fluxWas, flux);
        if (_silentFor > 0 || _onsetAt < Memory / 4) return;

        if (_period > 0)
        {
            // On the beat the tempo says, pulled a little towards a rise that comes just before or after it.
            if (peak && Math.Abs(_clock - dt - _next) < 0.07) _next += (_clock - dt - _next) * 0.5;
            if (_clock >= _next)
            {
                Fire(_next, peak || _fluxWas2 > mean + spread ? 1f : 0.75f);
                _next += _period;
                if (_next < _clock) _next = _clock + _period; // fell behind: no burst
            }
        }
        else if (_fluxWas2 > mean + 4 * spread && _fluxWas2 > LeastRise && peak && _clock - _lastBeat >= Gap)
            Fire(_clock - dt, 0.6f); // no tempo to follow: only hits that stand out clearly
    }

    void Fire(double at, float power)
    {
        if (at - _lastBeat < Gap) return;
        (_lastBeat, _power) = (at, power);
        _beats++;
    }

    /// <summary>
    /// The tempo: how far apart the rises of the last few seconds repeat best (autocorrelation, 60 to 190 beats
    /// a minute, with a slight preference for 120), and where in time they line up (a comb). Music without a
    /// steady beat, and noise, give no clear answer, and then no tempo is followed.
    /// </summary>
    void Track()
    {
        int n = Math.Min(_odfAt, _odf.Length);
        if (n < _odf.Length / 2) { _period = 0; return; }
        double dt = (double)_hop / _rate;
        var x = new float[n];
        float avg = 0;
        for (int i = 0; i < n; i++) { x[i] = _odf[(_odfAt - n + i) % _odf.Length]; avg += x[i]; }
        avg /= n;
        // How big the rises are that come again and again: the average of the top 5%. One loud start is not a beat.
        var top = (float[])x.Clone();
        Array.Sort(top);
        int many = Math.Max(1, n / 20);
        float rise = 0;
        for (int i = n - many; i < n; i++) rise += top[i];
        _rise = rise / many;
        for (int i = 0; i < n; i++) x[i] = Math.Max(0, x[i] - avg);
        int lo = (int)(60 / 190.0 / dt), hi = Math.Min(n / 2, (int)(60 / 60.0 / dt) + 1);
        var ac = new double[hi + 2];
        double sum = 0;
        for (int lag = lo; lag <= hi + 1; lag++)
        {
            double s = 0;
            for (int i = lag; i < n; i++) s += x[i] * x[i - lag];
            ac[lag] = s / (n - lag);
        }
        int best = 0;
        double bestScore = 0;
        for (int lag = lo; lag <= hi; lag++)
        {
            sum += ac[lag];
            double octave = Math.Log2(lag * dt / 0.5) / 0.8, score = ac[lag] * Math.Exp(-0.5 * octave * octave);
            if (score > bestScore) (bestScore, best) = (score, lag);
        }
        // Half the period repeating nearly as well means the real beat is that fast: at half its tempo, two sets of
        // kicks would fit the grid equally well and the beat would jump between them.
        if (best / 2 >= lo && Math.Max(ac[best / 2], ac[(best + 1) / 2]) > 0.75 * ac[best]) best = ac[best / 2] >= ac[(best + 1) / 2] ? best / 2 : (best + 1) / 2;
        double mean = sum / (hi - lo + 1);
        _confidence = mean > 0 ? (float)(ac[best] / mean) : 0;
        if (best == 0 || _confidence < Sure || _rise < LeastRise) { _period = 0; return; }
        // A fraction of a step from the neighbours, so a tempo between two steps does not drift.
        double a = ac[best - 1], b = ac[best], c = ac[best + 1], shift = a - 2 * b + c < 0 ? 0.5 * (a - c) / (a - 2 * b + c) : 0;
        double lagF = best + Math.Clamp(shift, -0.5, 0.5), period = lagF * dt;

        // Where the beats fall: the offset from now whose comb gathers the most rises.
        int steps = (int)Math.Ceiling(lagF);
        double bestPhase = 0, gather = -1;
        for (int ph = 0; ph < steps; ph++)
        {
            double g = 0;
            for (double k = n - 1 - ph; k >= 1; k -= lagF) { int i = (int)Math.Round(k); g += Math.Max(x[i], Math.Max(x[i - 1], i + 1 < n ? x[i + 1] : 0)); }
            if (g > gather) (gather, bestPhase) = (g, ph);
        }
        double lastOnGrid = _clock - bestPhase * dt, next = lastOnGrid + period;
        while (next - _lastBeat < period * 0.5) next += period;
        bool newTempo = _period == 0 || Math.Abs(period - _period) > _period * 0.04;
        // The grid point nearest to the beat already expected, to compare like with like.
        double near = next + Math.Round((_next - next) / period) * period;
        if (newTempo) { _next = next; _doubt = 0; }
        else if (Math.Abs(near - _next) < period * 0.25) { _next += (near - _next) * 0.3; _doubt = 0; } // the same: drift gently
        else if (++_doubt >= 2) { _next = next; _doubt = 0; } // another timing twice in a row: take it
        _period = period;
#if TESTS
        Trace?.Invoke($"{_clock:0.000} period {period:0.000} phase {bestPhase * dt:0.000} next {_next:0.000} last {_lastBeat:0.000}");
#endif
    }
#if TESTS
    internal static Action<string>? Trace;
#endif

    static float Follow(float was, float now, double dt, double rise, double fall) =>
        was + (now - was) * (float)(1 - Math.Exp(-dt / (now > was ? rise : fall)));

    /// <summary>The state now. <paramref name="later"/> is how long ago, in seconds, the last samples came in.</summary>
    public Pulse Now(double later = 0)
    {
        double since = _clock - _lastBeat + later;
        float kick = since < 0 ? 0 : _power * (float)Math.Exp(-since / 0.16);
        return new Pulse(_level, _bass, _high, kick, _beats, (float[])_shown.Clone(), since, _period);
    }

    /// <summary>In place, radix 2. The length is a power of two.</summary>
    internal static void Fft(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2 * Math.PI / len;
            float wr = (float)Math.Cos(ang), wi = (float)Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                float cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = a + len / 2;
                    float tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                    (re[b], im[b]) = (re[a] - tr, im[a] - ti);
                    re[a] += tr; im[a] += ti;
                    (cr, ci) = (cr * wr - ci * wi, cr * wi + ci * wr);
                }
            }
        }
    }
}

/// <summary>
/// Listens to what the speakers play (WASAPI loopback, the way recording programs do it) and hands it to
/// <see cref="Beat"/>. Runs only while asked to, follows a change of the default output, and starts again after
/// the device goes away. The sound itself never leaves memory and is thrown away as soon as it is measured.
/// </summary>
public sealed class Listener : IDisposable
{
    readonly Thread _thread;
    readonly AutoResetEvent _wake = new(false);
    readonly object _lock = new();
    volatile bool _want, _stop;
    Beat? _beat;
    long _lastData;
    public volatile string Trouble = "";

    /// <summary>
    /// How much later the flashes come than the sound leaves Windows. Bluetooth headphones and speakers, and some
    /// TVs, play it 100 to 300 ms after Windows hands it over, and it is heard then.
    /// </summary>
    public volatile int DelayMs;

    /// <summary>The output being listened to, as Windows names it, and whether it is a Bluetooth device.</summary>
    public (string Name, bool Bluetooth) Device { get; private set; } = ("", false);

    // What the music did in the last second and a half, a step every 10 ms, to be shown later by DelayMs.
    readonly (long At, Pulse P)[] _past = new (long, Pulse)[160];
    int _pastAt;
#if TESTS
    internal Action<float[], int, int>? Tap; // the music suite compares settings on the same sound; nothing is saved
#endif

    public Listener()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Cockpit music" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    /// <summary>Whether to listen. Off, the audio device is let go of.</summary>
    public bool Wanted
    {
        get => _want;
        set { if (_want == value) return; _want = value; if (value) _wake.Set(); }
    }

    public Pulse Now()
    {
        lock (_lock)
        {
            if (_beat == null || !_want) return Pulse.None;
            long now = Stopwatch.GetTimestamp();
            double late = (now - Volatile.Read(ref _lastData)) / (double)Stopwatch.Frequency;
            int delay = Math.Clamp(DelayMs, 0, 1000);
            return delay == 0 ? _beat.Now(Math.Clamp(late, 0, 5)) : Past(_past, _pastAt, now - delay * Stopwatch.Frequency / 1000) ?? Pulse.None;
        }
    }

    /// <summary>The music as it was at <paramref name="at"/>: the last step before it, with the kick faded on to that moment.</summary>
    internal static Pulse? Past((long At, Pulse P)[] past, int count, long at)
    {
        for (int k = 1; k <= Math.Min(count, past.Length); k++)
        {
            var (when, p) = past[(count - k) % past.Length];
            if (when == 0 || when > at) continue;
            double extra = (at - when) / (double)Stopwatch.Frequency;
            if (extra > 0.2) return null; // nothing was heard around then
            return p with { SinceBeat = p.SinceBeat + extra, Kick = p.Kick * (float)Math.Exp(-extra / 0.16) };
        }
        return null;
    }

    /// <summary>Where the sound goes now: the name Windows gives the output and whether it is Bluetooth. ("", false) when unknown.</summary>
#if TESTS
    internal static (string, bool)? Pretend; // a made-up output for the tests of the Settings pages, whatever this PC has
#endif
    public static (string Name, bool Bluetooth) Output()
    {
#if TESTS
        if (Pretend is { } pretend) return pretend;
#endif
        object? e = null;
        IMMDevice? d = null;
        try
        {
            var en = (IMMDeviceEnumerator)(e = new MMDeviceEnumerator());
            return en.GetDefaultAudioEndpoint(0, 0, out d) == 0 ? Describe(d) : ("", false);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { return ("", false); }
        finally { if (d != null) Marshal.ReleaseComObject(d); if (e != null) Marshal.ReleaseComObject(e); }
    }

    static readonly Guid DeviceProps = new("a45c254e-df1c-4efd-8020-67d146a850e0");

    /// <summary>The name of an audio device and whether Windows reaches it over Bluetooth.</summary>
    internal static (string Name, bool Bluetooth) Describe(IMMDevice d)
    {
        if (d.OpenPropertyStore(0 /* read */, out IntPtr raw) != 0 || raw == IntPtr.Zero) return ("", false);
        var store = (IPropertyStore)Marshal.GetObjectForIUnknown(raw);
        Marshal.Release(raw);
        try
        {
            string name = Text(store, 14);       // PKEY_Device_FriendlyName
            string bus = Text(store, 24);        // PKEY_Device_EnumeratorName: BTHENUM, BTHHFENUM, USB, HDAUDIO
            return (name, bus.StartsWith("BTH", StringComparison.OrdinalIgnoreCase));
        }
        finally { Marshal.ReleaseComObject(store); }

        static string Text(IPropertyStore s, int id)
        {
            var key = new PropertyKey { Fmt = DeviceProps, Pid = id };
            var v = new PropVariant();
            try { return s.GetValue(ref key, ref v) == 0 && v.Type == 31 /* LPWSTR */ ? Marshal.PtrToStringUni(v.Pointer) ?? "" : ""; }
            finally { PropVariantClear(ref v); }
        }
    }

    void Run()
    {
        while (!_stop)
        {
            if (!_want) { _wake.WaitOne(1000); continue; }
            try { Capture(); Trouble = ""; }
            catch (Exception ex) when (ex is COMException or InvalidCastException or ArgumentException or InvalidOperationException)
            {
                Trouble = ex.Message;
                Log.Write("music listener: " + ex.Message);
                _wake.WaitOne(3000);
            }
        }
    }

    void Capture()
    {
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice? device = null;
        IAudioClient? client = null;
        IAudioCaptureClient? capture = null;
        IntPtr format = IntPtr.Zero;
        try
        {
            Check(enumerator.GetDefaultAudioEndpoint(0 /* render */, 0 /* console */, out device));
            Check(device.GetId(out string id));
            Device = Describe(device);
            var iid = typeof(IAudioClient).GUID;
            Check(device.Activate(ref iid, 1 /* in process */, IntPtr.Zero, out object o));
            client = (IAudioClient)o;
            Check(client.GetMixFormat(out format));
            var (channels, rate, bits, isFloat) = Read(format);
            if (!isFloat && bits != 16 && bits != 24 && bits != 32) throw new InvalidOperationException($"audio format of {bits} bits is not read");
            const int Loopback = 0x00020000;
            Check(client.Initialize(0 /* shared */, Loopback, 2_000_000 /* 200 ms */, 0, format, IntPtr.Zero));
            var cid = typeof(IAudioCaptureClient).GUID;
            Check(client.GetService(ref cid, out object c));
            capture = (IAudioCaptureClient)c;
            lock (_lock) if (_beat == null || _beat.Rate != rate) _beat = new Beat(rate);
            Check(client.Start());
            Volatile.Write(ref _lastData, Stopwatch.GetTimestamp());
            var mono = new float[4096];
            long checkedAt = Environment.TickCount64;
            while (_want && !_stop)
            {
                Thread.Sleep(10);
                long now = Stopwatch.GetTimestamp();
                Check(capture.GetNextPacketSize(out uint packet));
                if (packet == 0)
                {
                    // Windows sends nothing while nothing plays: that is silence, not a stop.
                    double quiet = (now - Volatile.Read(ref _lastData)) / (double)Stopwatch.Frequency;
                    if (quiet > 0.1) { lock (_lock) _beat!.Silence(quiet); Volatile.Write(ref _lastData, now); }
                }
                while (packet > 0)
                {
                    Check(capture.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out _));
                    int n = (int)Math.Min(frames, (uint)mono.Length);
                    if ((flags & 2) != 0 || data == IntPtr.Zero) Array.Clear(mono, 0, n); // marked silent
                    else Mix(data, n, channels, bits, isFloat, mono);
                    Check(capture.ReleaseBuffer(frames));
                    lock (_lock) _beat!.Add(mono.AsSpan(0, n));
#if TESTS
                    Tap?.Invoke(mono, n, rate);
#endif
                    Volatile.Write(ref _lastData, Stopwatch.GetTimestamp());
                    Check(capture.GetNextPacketSize(out packet));
                }
                lock (_lock) _past[_pastAt++ % _past.Length] = (Stopwatch.GetTimestamp(), _beat!.Now());
                if (Environment.TickCount64 - checkedAt > 2000)
                {
                    // Another output chosen in Windows, such as headphones plugged in: listen to that one.
                    checkedAt = Environment.TickCount64;
                    if (enumerator.GetDefaultAudioEndpoint(0, 0, out IMMDevice now2) == 0)
                    {
                        now2.GetId(out string id2);
                        Marshal.ReleaseComObject(now2);
                        if (id2 != id) break;
                    }
                }
            }
            client.Stop();
        }
        finally
        {
            if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format);
            foreach (object? x in new object?[] { capture, client, device, enumerator }) if (x != null) Marshal.ReleaseComObject(x);
        }
    }

    internal static void Check(int hr)
    {
        // The device went away (unplugged, switched off, the driver restarted): the loop opens the new default one.
        if (hr < 0) throw new COMException($"audio error 0x{hr:X8}", hr);
    }

    internal static (int channels, int rate, int bits, bool isFloat) Read(IntPtr f)
    {
        ushort tag = (ushort)Marshal.ReadInt16(f, 0);
        int channels = Marshal.ReadInt16(f, 2), rate = Marshal.ReadInt32(f, 4), bits = Marshal.ReadInt16(f, 14);
        bool isFloat = tag == 3;
        if (tag == 0xFFFE) isFloat = Marshal.PtrToStructure<Guid>(f + 24) == new Guid("00000003-0000-0010-8000-00aa00389b71");
        return (Math.Max(1, channels), rate, bits, isFloat);
    }

    internal static unsafe void Mix(IntPtr data, int frames, int channels, int bits, bool isFloat, float[] mono)
    {
        float k = 1f / channels;
        for (int i = 0; i < frames; i++)
        {
            float s = 0;
            for (int c = 0; c < channels; c++)
            {
                int at = i * channels + c;
                s += isFloat ? ((float*)data)[at]
                    : bits == 16 ? ((short*)data)[at] / 32768f
                    : bits == 32 ? ((int*)data)[at] / 2147483648f
                    : (((byte*)data)[at * 3] | ((byte*)data)[at * 3 + 1] << 8 | ((sbyte*)data)[at * 3 + 2] << 16) / 8388608f;
            }
            mono[i] = s * k;
        }
    }

    public void Dispose()
    {
        _stop = true;
        _want = false;
        _wake.Set();
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] internal class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice device);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, ref PropVariant value);
    }

    [StructLayout(LayoutKind.Sequential)] internal struct PropertyKey { public Guid Fmt; public int Pid; }
    [StructLayout(LayoutKind.Explicit, Size = 24)] internal struct PropVariant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public IntPtr Pointer; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant v);

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object client);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, int flags, long bufferDuration, long periodicity, IntPtr format, IntPtr session);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint frames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closest);
        [PreserveSig] int GetMixFormat(out IntPtr format);
        [PreserveSig] int GetDevicePeriod(out long normal, out long least);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioRenderClient
    {
        [PreserveSig] int GetBuffer(uint frames, out IntPtr data);
        [PreserveSig] int ReleaseBuffer(uint frames, uint flags);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong position, out ulong counter);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }
}
