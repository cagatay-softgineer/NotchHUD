using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using static NotchHUD.Listener;

namespace NotchHUD;

/// <summary>What a measurement of the delay found. <see cref="Ms"/> is only to be used when <see cref="Sure"/>.</summary>
public sealed record SyncResult(int Ms, bool Sure, string Problem, string Mic);

/// <summary>
/// Measures how much later the sound is heard than Windows sends it: plays eight clicks at uneven gaps, hears them
/// twice, once as they leave Windows (loopback) and once through a microphone, and finds the shift that lines the
/// two up best. Both recordings carry Windows' own time stamps, so the microphone's own delay is already left out.
/// The microphone is used only for these four seconds; only its loudness, a number per millisecond, is kept, and
/// only until the answer is worked out.
/// </summary>
public static class Sync
{
    const int Seconds = 4;
    internal static readonly double[] Clicks = { 0.40, 0.71, 1.15, 1.38, 1.87, 2.20, 2.66, 2.91 };

    /// <summary>
    /// Measures the delay of <paramref name="outputId"/> (the output in use when empty) with the microphone
    /// <paramref name="micId"/> (the best one there is when empty). The clicks play on that output.
    /// </summary>
    public static SyncResult Measure(string outputId = "", string micId = "", CancellationToken stop = default)
    {
        object? e = null;
        IMMDevice? speaker = null, mic = null;
        try
        {
            var en = (IMMDeviceEnumerator)(e = new MMDeviceEnumerator());
            Check(outputId.Length > 0 ? en.GetDevice(outputId, out speaker) : en.GetDefaultAudioEndpoint(0, 0, out speaker));
            string micName, problem = "";
            if (micId.Length > 0)
            {
                Check(en.GetDevice(micId, out mic));
                bool bt;
                (micName, bt) = Describe(mic);
                if (bt) return new(0, false, "That microphone is part of a Bluetooth headset. Using it switches the headset into its call mode, which plays sound differently. Choose another microphone.", micName);
            }
            else (micName, problem) = PickMic(en, out mic);
            if (mic == null) return new(0, false, problem, "");

            var loop = new Recorder(speaker, loopback: true);
            var heard = new Recorder(mic, loopback: false);
            long t0 = Recorder.Now100ns();
            loop.Start(t0); heard.Start(t0);
            Thread.Sleep(250);
            using var player = new Player(speaker, rate => { var w = Clicked(rate); return i => i < w.Length ? w[i] : 0; });
            player.Start();
            var until = Stopwatch.StartNew();
            while (until.Elapsed.TotalSeconds < Seconds && !stop.IsCancellationRequested) { player.Fill(); loop.Poll(); heard.Poll(); Thread.Sleep(4); }
            loop.Dispose(); heard.Dispose();
            if (stop.IsCancellationRequested) return new(0, false, "Stopped.", micName);
            if (heard.Silent) return new(0, false, "The microphone gave no sound at all. Windows may not let apps use it: Settings, Privacy and security, Microphone, Let desktop apps access your microphone.", micName);
            var (ms, sure) = Align(loop.Envelope, heard.Envelope);
            if (loop.Envelope.Max() <= 0) return new(0, false, "The clicks did not play. Check that the sound is not muted.", micName);
            return sure ? new(ms, true, "", micName) : new(0, false, "The microphone did not hear the clicks clearly. Hold the headphones or turn the speakers towards the microphone, turn the volume up and keep it quiet around you.", micName);
        }
        catch (COMException ex) when ((uint)ex.HResult == 0x80070005)
        {
            return new(0, false, "Windows does not let NotchHUD use the microphone: Settings, Privacy and security, Microphone, Let desktop apps access your microphone.", "");
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidOperationException)
        {
            Log.Write("sync: " + ex.Message);
            return new(0, false, "The sound devices could not be opened: " + ex.Message, "");
        }
        finally
        {
            foreach (object? x in new object?[] { mic, speaker, e }) if (x != null) Marshal.ReleaseComObject(x);
        }
    }

    /// <summary>The sound outputs (or microphones) Windows has switched on, with the one in use first.</summary>
    public static List<AudioDevice> Devices(bool microphones)
    {
#if TESTS
        if (Pretend is { } pretend)
            return microphones ? new() { new("pretend-mic", "Kalo M2", false), new("pretend-headset", "Sonix Z7 HF", true) }
                               : new() { new("pretend-out", pretend.Item1, pretend.Item2), new("pretend-wired", "Vexa S40", false) };
#endif
        var list = new List<AudioDevice>();
        object? e = null;
        try
        {
            var en = (IMMDeviceEnumerator)(e = new MMDeviceEnumerator());
            string first = "";
            if (en.GetDefaultAudioEndpoint(microphones ? 1 : 0, 0, out IMMDevice def) == 0)
            {
                try { if (def.GetId(out string id) == 0) first = id; } finally { Marshal.ReleaseComObject(def); }
            }
            if (en.EnumAudioEndpoints(microphones ? 1 : 0, 1 /* active */, out IMMDeviceCollection all) != 0) return list;
            try
            {
                all.GetCount(out uint n);
                for (uint i = 0; i < n; i++)
                {
                    if (all.Item(i, out IMMDevice d) != 0) continue;
                    try
                    {
                        if (d.GetId(out string id) != 0) continue;
                        var (name, bt) = Describe(d);
                        if (name.Length > 0) list.Add(new(id, name, bt));
                    }
                    finally { Marshal.ReleaseComObject(d); }
                }
            }
            finally { Marshal.ReleaseComObject(all); }
            list.Sort((a, b) => (b.Id == first).CompareTo(a.Id == first) is var c and not 0 ? c : string.Compare(a.Name, b.Name, StringComparison.CurrentCulture));
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException) { Log.Write("sync devices: " + ex.Message); }
        finally { if (e != null) Marshal.ReleaseComObject(e); }
        return list;
    }

    /// <summary>
    /// The microphone to use: the default one, unless it belongs to a Bluetooth headset. Using a headset's
    /// microphone puts Bluetooth into its call mode, which plays the sound differently than music plays.
    /// </summary>
    static (string name, string problem) PickMic(IMMDeviceEnumerator en, out IMMDevice? mic)
    {
        mic = null;
        if (en.GetDefaultAudioEndpoint(1 /* capture */, 0, out IMMDevice def) == 0)
        {
            var (name, bt) = Describe(def);
            if (!bt) { mic = def; return (name, ""); }
            Marshal.ReleaseComObject(def);
        }
        if (en.EnumAudioEndpoints(1, 1 /* active */, out IMMDeviceCollection all) == 0)
        {
            try
            {
                all.GetCount(out uint n);
                for (uint i = 0; i < n; i++)
                {
                    if (all.Item(i, out IMMDevice d) != 0) continue;
                    var (name, bt) = Describe(d);
                    if (!bt) { mic = d; return (name, ""); }
                    Marshal.ReleaseComObject(d);
                }
            }
            finally { Marshal.ReleaseComObject(all); }
        }
        return ("", "No microphone was found apart from the one in a Bluetooth headset, which would change how the headset plays. Plug in or switch on another microphone, such as the PC's, a webcam's or a phone headset's, and measure again.");
    }

    /// <summary>The clicks as samples from -1 to 1: 3.5 seconds, the clicks at <see cref="Clicks"/>.</summary>
    internal static float[] Clicked(int rate)
    {
        var w = new float[rate * 3 + rate / 2];
        foreach (double c in Clicks) Click(w, (int)(c * rate), rate, 0.8f);
        return w;
    }

    /// <summary>One click: 8 ms of 3 kHz that swells and fades, loud enough for any microphone.</summary>
    internal static void Click(float[] w, int at, int rate, float loud)
    {
        int len = rate / 125;
        for (int i = 0; i < len && at + i < w.Length; i++) w[at + i] = loud * (float)(Math.Sin(Math.Tau * 3000 * i / rate) * Math.Sin(Math.PI * i / len));
    }

    /// <summary>The clicks: short bursts of 3 kHz, loud enough for any microphone, at uneven gaps so only one shift fits.</summary>
    internal static byte[] Wave(int rate)
    {
        int n = rate * 3 + rate / 2;
        var pcm = new short[n];
        foreach (double c in Clicks)
        {
            int at = (int)(c * rate), len = rate / 125; // 8 ms
            for (int i = 0; i < len; i++)
                pcm[at + i] = (short)(26000 * Math.Sin(Math.Tau * 3000 * i / rate) * Math.Sin(Math.PI * i / len));
        }
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(n * 2);
        foreach (short s in pcm) w.Write(s);
        w.Flush();
        return ms.ToArray();
    }

    /// <summary>
    /// The shift, 0 to 800 ms, at which the heard loudness lines up best with the sent one, and whether that is
    /// clear: the best shift must fit much better than any other more than 20 ms away.
    /// </summary>
    internal static (int ms, bool sure) Align(float[] sent, float[] heard)
    {
        float[] Norm(float[] x)
        {
            var y = new float[x.Length];
            float mean = x.Average(), top = 0;
            for (int i = 0; i < x.Length; i++) { y[i] = Math.Max(0, x[i] - mean); top = Math.Max(top, y[i]); }
            if (top > 0) for (int i = 0; i < y.Length; i++) y[i] /= top;
            return y;
        }
        // Smoothed over 3 ms: a click and its echo in the room are one event.
        float[] Smooth(float[] x) { var y = new float[x.Length]; for (int i = 0; i < x.Length; i++) for (int k = -3; k <= 3; k++) if (i + k >= 0 && i + k < x.Length) y[i] = Math.Max(y[i], x[i + k]); return y; }
        var a = Smooth(Norm(sent)); var b = Smooth(Norm(heard));
        var score = new double[801];
        for (int lag = 0; lag <= 800; lag++)
        {
            double s = 0;
            for (int i = 0; i + lag < b.Length && i < a.Length; i++) s += a[i] * b[i + lag];
            score[lag] = s;
        }
        int best = Array.IndexOf(score, score.Max());
        double other = Enumerable.Range(0, 801).Where(l => Math.Abs(l - best) > 20).Select(l => score[l]).DefaultIfEmpty(0).Max();
        return (best, score[best] > 0 && score[best] > 1.6 * other);
    }

    /// <summary>One stream, loopback or microphone, turned into loudness per millisecond on Windows' own clock.</summary>
    internal sealed class Recorder : IDisposable
    {
        readonly IAudioClient _client;
        readonly IAudioCaptureClient _capture;
        readonly int _channels, _rate, _bits;
        readonly bool _float;
        readonly float[] _mono = new float[8192];
        long _t0;
        float _prev;
        public readonly float[] Envelope = new float[Seconds * 1000 + 500];
        public bool Silent = true;
        public Action<long>? Onset; // a click as it passed the device, in 100 ns on Windows' clock
        long _lastOnset;

        public Recorder(IMMDevice device, bool loopback)
        {
            var iid = typeof(IAudioClient).GUID;
            Check(device.Activate(ref iid, 1, IntPtr.Zero, out object o));
            _client = (IAudioClient)o;
            Check(_client.GetMixFormat(out IntPtr format));
            try
            {
                (_channels, _rate, _bits, _float) = Read(format);
                Check(_client.Initialize(0, loopback ? 0x00020000 : 0, 2_000_000, 0, format, IntPtr.Zero));
            }
            finally { Marshal.FreeCoTaskMem(format); }
            var cid = typeof(IAudioCaptureClient).GUID;
            Check(_client.GetService(ref cid, out object c));
            _capture = (IAudioCaptureClient)c;
        }

        public static long Now100ns() => (long)(Stopwatch.GetTimestamp() * (10_000_000.0 / Stopwatch.Frequency));

        public void Start(long t0) { _t0 = t0; Check(_client.Start()); }

        public void Poll()
        {
            Check(_capture.GetNextPacketSize(out uint packet));
            while (packet > 0)
            {
                Check(_capture.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out ulong qpc));
                int n = (int)Math.Min(frames, (uint)_mono.Length);
                if ((flags & 2) != 0 || data == IntPtr.Zero) Array.Clear(_mono, 0, n);
                else { Mix(data, n, _channels, _bits, _float, _mono); Silent &= _mono.AsSpan(0, n).IndexOfAnyExcept(0f) < 0; }
                // Each frame placed by Windows' stamp for the first one: the time it passed the device.
                bool stamped = (flags & 4) == 0 && qpc > 0; // 4: the stamp is not to be trusted
                long first = stamped ? (long)qpc : Now100ns() - (long)(frames * 10_000_000L / _rate);
                for (int i = 0; i < n; i++)
                {
                    float s = _mono[i], d = s - _prev; // the change, so a hum does not count
                    _prev = s;
                    long ms = (first - _t0) / 10_000 + (long)i * 1000 / _rate;
                    if (Onset != null && Math.Abs(d) > 0.08f)
                    {
                        long at = first + (long)i * 10_000_000L / _rate;
                        if (at - _lastOnset > 2_000_000) { _lastOnset = at; Onset(at); }
                    }
                    if (ms >= 0 && ms < Envelope.Length) Envelope[ms] += d * d;
                }
                Check(_capture.ReleaseBuffer(frames));
                Check(_capture.GetNextPacketSize(out packet));
            }
        }

        public void Dispose()
        {
            try { _client.Stop(); } catch (COMException) { }
            Marshal.ReleaseComObject(_capture);
            Marshal.ReleaseComObject(_client);
        }
    }

    /// <summary>
    /// Plays a sound on one output, whichever is in use: samples from a function of their number, the same on
    /// every channel. <see cref="Fill"/> is called often (every few ms) to keep a tenth of a second ahead.
    /// </summary>
    internal sealed class Player : IDisposable
    {
        readonly IAudioClient _client;
        readonly IAudioRenderClient _render;
        readonly int _channels, _bits;
        readonly bool _float;
        readonly uint _size;
        readonly Func<long, float> _wave;
        long _written;
        public readonly int Rate;

        public Player(IMMDevice device, Func<int, Func<long, float>> wave)
        {
            var iid = typeof(IAudioClient).GUID;
            Check(device.Activate(ref iid, 1, IntPtr.Zero, out object o));
            _client = (IAudioClient)o;
            Check(_client.GetMixFormat(out IntPtr format));
            try
            {
                (_channels, Rate, _bits, _float) = Read(format);
                if (!(_float && _bits == 32) && _bits != 16 && _bits != 32) throw new InvalidOperationException($"the output takes {_bits}-bit sound");
                Check(_client.Initialize(0, 0, 1_000_000, 0, format, IntPtr.Zero));
            }
            finally { Marshal.FreeCoTaskMem(format); }
            Check(_client.GetBufferSize(out _size));
            var rid = typeof(IAudioRenderClient).GUID;
            Check(_client.GetService(ref rid, out object r));
            _render = (IAudioRenderClient)r;
            _wave = wave(Rate);
        }

        public void Start() { Fill(); Check(_client.Start()); }

        public void Fill()
        {
            Check(_client.GetCurrentPadding(out uint pad));
            uint free = _size - pad;
            if (free == 0) return;
            Check(_render.GetBuffer(free, out IntPtr data));
            for (int f = 0; f < free; f++)
            {
                float v = Math.Clamp(_wave(_written + f), -1f, 1f);
                for (int c = 0; c < _channels; c++)
                {
                    int k = f * _channels + c;
                    if (_float) Marshal.WriteInt32(data, k * 4, BitConverter.SingleToInt32Bits(v));
                    else if (_bits == 16) Marshal.WriteInt16(data, k * 2, (short)(v * 32767));
                    else Marshal.WriteInt32(data, k * 4, (int)(v * int.MaxValue));
                }
            }
            Check(_render.ReleaseBuffer(free, 0));
            _written += free;
        }

        public void Dispose()
        {
            try { _client.Stop(); } catch (COMException) { }
            Marshal.ReleaseComObject(_render);
            Marshal.ReleaseComObject(_client);
        }
    }
}

/// <summary>A sound output or microphone as Windows lists it.</summary>
public sealed record AudioDevice(string Id, string Name, bool Bluetooth);

/// <summary>
/// A test beat for setting the delay by ear and eye: a click every 0.6 s on one output. Each click is also heard
/// as it leaves Windows, the same way the Cockpit hears music, so <see cref="Flash"/> is where a flash with a delay
/// would come. Only clicks are measured; the beat stops when it is disposed.
/// </summary>
public sealed class Metronome : IDisposable
{
    readonly Thread _thread;
    volatile bool _stop;
    long _last; // Stopwatch ticks when the last click left Windows
    public volatile string Trouble = "";

    public Metronome(string outputId)
    {
        _thread = new Thread(() => Run(outputId)) { IsBackground = true, Name = "Cockpit test beat" };
        _thread.SetApartmentState(ApartmentState.MTA);
        _thread.Start();
    }

    /// <summary>How strongly to light a flash now, 0 to 1, for a flash that comes <paramref name="delayMs"/> after each click.</summary>
    public float Flash(int delayMs)
    {
        long last = Interlocked.Read(ref _last);
        if (last == 0) return 0;
        double since = (Stopwatch.GetTimestamp() - last) / (double)Stopwatch.Frequency - delayMs / 1000.0;
        if (since < 0) since += 0.6; // the flash of the click before still to come
        return since is >= 0 and < 0.6 ? (float)Math.Exp(-since / 0.09) : 0;
    }

    void Run(string outputId)
    {
        object? e = null;
        IMMDevice? speaker = null;
        try
        {
            var en = (Listener.IMMDeviceEnumerator)(e = new Listener.MMDeviceEnumerator());
            Listener.Check(outputId.Length > 0 ? en.GetDevice(outputId, out speaker) : en.GetDefaultAudioEndpoint(0, 0, out speaker));
            using var rec = new Sync.Recorder(speaker, loopback: true);
            rec.Onset = at => Interlocked.Exchange(ref _last, (long)(at * (Stopwatch.Frequency / 10_000_000.0)));
            using var player = new Sync.Player(speaker, rate =>
            {
                var bar = new float[rate * 6 / 10];
                Sync.Click(bar, 0, rate, 0.5f);
                return i => bar[i % bar.Length];
            });
            rec.Start(Sync.Recorder.Now100ns());
            player.Start();
            while (!_stop) { player.Fill(); rec.Poll(); Thread.Sleep(3); }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidOperationException)
        {
            Trouble = "The test beat could not play: " + ex.Message;
            Log.Write("test beat: " + ex.Message);
        }
        finally
        {
            if (speaker != null) Marshal.ReleaseComObject(speaker);
            if (e != null) Marshal.ReleaseComObject(e);
        }
    }

    public void Dispose() { _stop = true; _thread.Join(500); }
}
