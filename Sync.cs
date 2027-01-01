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

    public static SyncResult Measure(CancellationToken stop = default)
    {
        object? e = null;
        IMMDevice? speaker = null, mic = null;
        try
        {
            var en = (IMMDeviceEnumerator)(e = new MMDeviceEnumerator());
            Check(en.GetDefaultAudioEndpoint(0, 0, out speaker));
            var (micName, problem) = PickMic(en, out mic);
            if (mic == null) return new(0, false, problem, "");

            var loop = new Recorder(speaker, loopback: true);
            var heard = new Recorder(mic, loopback: false);
            long t0 = Recorder.Now100ns();
            loop.Start(t0); heard.Start(t0);
            Thread.Sleep(250);
            using (var wav = new MemoryStream(Wave(48000)))
            using (var player = new SoundPlayer(wav)) player.Play();
            var until = Stopwatch.StartNew();
            while (until.Elapsed.TotalSeconds < Seconds && !stop.IsCancellationRequested) { loop.Poll(); heard.Poll(); Thread.Sleep(4); }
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
    sealed class Recorder : IDisposable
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
}
