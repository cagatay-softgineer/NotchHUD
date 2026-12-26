using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace NotchHUD;

/// <summary>One run of the benchmark. 1000 in every part is the PC NotchHUD was written on.</summary>
public sealed class BenchResult
{
    public DateTime At { get; set; }
    public string App { get; set; } = "";
    public string Cpu { get; set; } = "";
    public string Gpu { get; set; } = "";
    public int RamGB { get; set; }
    public int Single { get; set; }
    public int Multi { get; set; }
    public int Memory { get; set; }
    public int Graphics { get; set; }
    public int Drive { get; set; }
    public int Total { get; set; }
    // What was measured, for those who like units.
    public float CopyGBs { get; set; }
    public float LatencyNs { get; set; }
    public float ReadMBs { get; set; }
    public float RandomMBs { get; set; }
    public string Remark { get; set; } = "";

    public static readonly (string Name, string About, Func<BenchResult, int> Get)[] Parts =
    {
        ("Graphics card", "Calculations and memory of the graphics card", r => r.Graphics), ("One core", "What most games wait for", r => r.Single), ("All cores", "Large worlds, streaming, recording", r => r.Multi),
        ("Memory", "Copying and finding things in memory", r => r.Memory), ("Drive", "Loading times", r => r.Drive),
    };

    /// <summary>One number for games: the graphics card counts the most. A part that could not be measured is left out.</summary>
    public void Sum()
    {
        double sum = 0, weight = 0;
        foreach (var (v, w) in new[] { (Graphics, 0.45), (Single, 0.22), (Multi, 0.15), (Memory, 0.12), (Drive, 0.06) }) if (v > 0) { sum += Math.Log(v) * w; weight += w; }
        Total = weight > 0 ? (int)Math.Round(Math.Exp(sum / weight)) : 0;
    }
}

/// <summary>
/// NotchHUD's own benchmark, the same work on every PC, in about half a minute. It measures the parts, not a
/// game, and is meant for comparing PCs with each other and one PC with itself after a change.
/// </summary>
static class Bench
{
    // What the PC NotchHUD was written on reaches (Ryzen 7 9800X3D, Radeon RX 570, 32 GB, NVMe SSD): 1000 points.
    internal static double RefSingle = 5.2, RefMulti = 52, RefCopy = 59, RefLatency = 75, RefMath = 39.25, RefFetch = 0.345, RefRead = 3700, RefRandom = 72.5;

    static string FilePath => Path.Combine(Log.Folder, "bench.json");
    static readonly object Gate = new();
    static List<BenchResult>? _all;
    public static List<BenchResult> All() { lock (Gate) return (_all ??= (SafeFile.Read<List<BenchResult>>(FilePath) ?? new()).Where(r => r != null).ToList()).ToList(); }

    public static void Keep(BenchResult r)
    {
        lock (Gate)
        {
            All();
            _all!.Add(r);
            if (_all.Count > 100) _all.RemoveAt(0);
            if (Config.ReadOnly) return;
            try { SafeFile.Write(FilePath, JsonSerializer.Serialize(_all, new JsonSerializerOptions { WriteIndented = true })); }
            catch (Exception ex) { History.SaveFailed("the benchmark", ex); }
        }
    }

    /// <param name="say">Told what is measured and how far it is, 0 to 1.</param>
    /// <param name="quick">A tenth of the time, for the tests.</param>
    public static BenchResult Run(string cpu, string gpu, float ramGB, Action<string, float> say, CancellationToken stop, bool quick = false)
    {
        double k = quick ? 0.1 : 1;
        var r = new BenchResult { At = DateTime.Now, App = Updater.CurrentText, Cpu = cpu, Gpu = gpu, RamGB = (int)Math.Round(ramGB) };
        var old = Process.GetCurrentProcess().PriorityClass;
        var remarks = new List<string>();
        try
        {
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
            say("One core", 0.02f);
            Work(0, 0.4 * k, stop); // up to speed first
            double single = Best(3, () => Work(0, 1.2 * k, stop));
            r.Single = Points(single, RefSingle);
            stop.ThrowIfCancellationRequested();

            say("All cores", 0.18f);
            int n = Environment.ProcessorCount;
            double multi = Best(2, () =>
            {
                var sum = new double[n];
                var threads = Enumerable.Range(0, n).Select(i => new Thread(() => sum[i] = Work(i, 2 * k, stop)) { IsBackground = true }).ToList();
                threads.ForEach(t => t.Start());
                threads.ForEach(t => t.Join());
                return sum.Sum();
            });
            r.Multi = Points(multi, RefMulti);
            stop.ThrowIfCancellationRequested();

            say("Memory", 0.40f);
            double copy = Copy(1.5 * k, stop), wait = Latency(1.2 * k, stop);
            (r.CopyGBs, r.LatencyNs) = ((float)copy, (float)wait);
            r.Memory = (int)Math.Round(Math.Sqrt((double)Points(copy, RefCopy) * Points(1 / wait, 1 / RefLatency)));
            stop.ThrowIfCancellationRequested();

            say("Graphics card", 0.55f);
            try
            {
                using var card = new GpuBench();
                double math = card.Math(3.5 * k, stop), fetch = card.Fetch(2.5 * k, stop);
                r.Graphics = (int)Math.Round(Math.Sqrt((double)Points(math, RefMath) * Points(fetch, RefFetch)));
                if (card.Name.Length > 0 && gpu.Length == 0) r.Gpu = card.Name;
                (_lastMath, _lastFetch) = (math, fetch);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { Log.Write("graphics benchmark: " + ex.Message); remarks.Add("The graphics card could not be measured"); }
            stop.ThrowIfCancellationRequested();

            say("Drive", 0.82f);
            try
            {
                var (read, random) = Drive(quick ? 32 : 256, 1.5 * k, stop);
                (r.ReadMBs, r.RandomMBs) = ((float)read, (float)random);
                r.Drive = (int)Math.Round(Math.Sqrt((double)Points(read, RefRead) * Points(random, RefRandom)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Log.Write("drive benchmark: " + ex.Message); remarks.Add("The drive could not be measured"); }
            _raw = $"single {single:0.000} multi {multi:0.000} copy {copy:0.00} wait {wait:0.0} math {_lastMath:0.000} fetch {_lastFetch:0.000} read {r.ReadMBs:0} random {r.RandomMBs:0.0}";
        }
        finally { try { Process.GetCurrentProcess().PriorityClass = old; } catch { } }
        if (SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline) remarks.Add("Measured on battery");
        r.Remark = string.Join(". ", remarks);
        r.Sum();
        say("", 1);
        return r;
    }

    static double _lastMath, _lastFetch;
    internal static string _raw = "";

    static int Points(double v, double reference) => (int)Math.Clamp(Math.Round(v / reference * 1000), 1, 1_000_000);
    static double Best(int times, Func<double> run) => Enumerable.Range(0, times).Max(_ => run());

    // ------------------------------------------------------------ processor

    /// <summary>Rounds a second of a mix of what games do: sorting, decisions, geometry and packing.</summary>
    static double Work(int seed, double seconds, CancellationToken stop)
    {
        var keys = new int[4096]; var pack = new byte[16384]; var hash = new int[4096];
        var a = new float[48 * 48]; var b = new float[48 * 48]; var c = new float[48 * 48];
        uint x = 2463534242u + (uint)seed * 77;
        uint Next() { x ^= x << 13; x ^= x >> 17; x ^= x << 5; return x; }
        for (int i = 0; i < a.Length; i++) (a[i], b[i]) = (Next() % 100 / 50f, Next() % 100 / 50f);
        for (int i = 0; i < pack.Length; i++) pack[i] = (byte)(Next() % 100 < 70 ? pack[Math.Max(0, i - 64)] : Next());
        long rounds = 0;
        double sink = 0;
        var t = Stopwatch.StartNew();
        while (t.Elapsed.TotalSeconds < seconds && !stop.IsCancellationRequested)
        {
            for (int i = 0; i < keys.Length; i++) keys[i] = (int)Next();
            Array.Sort(keys);
            // Rows times columns, as for moving and lighting models.
            for (int i = 0; i < 48; i++)
                for (int k = 0; k < 48; k++)
                {
                    float f = a[i * 48 + k];
                    for (int j = 0; j < 48; j++) c[i * 48 + j] += f * b[k * 48 + j];
                }
            // Finding repeats, as when unpacking and comparing data.
            int found = 0;
            Array.Clear(hash);
            for (int i = 0; i + 4 < pack.Length; i++)
            {
                uint h = (uint)(pack[i] | pack[i + 1] << 8 | pack[i + 2] << 16) * 2654435761u >> 20;
                int at = hash[h];
                if (at > 0 && pack[at] == pack[i] && pack[at + 1] == pack[i + 1]) found++;
                hash[h] = i;
            }
            // A path with a decision at every step.
            double y = 0.5;
            for (int i = 0; i < 9000; i++) y = (keys[i & 4095] & 3) != 0 ? 3.7 * y * (1 - y) : Math.Sqrt(y);
            sink += c[5] + found + y;
            Array.Clear(c);
            rounds++;
        }
        if (sink == 42.4242) Debug.WriteLine(sink);
        return rounds / t.Elapsed.TotalSeconds / 1000;
    }

    // ------------------------------------------------------------ memory

    static double Copy(double seconds, CancellationToken stop)
    {
        int threads = Math.Clamp(Environment.ProcessorCount / 2, 1, 8);
        const int Size = 48 * 1024 * 1024;
        var sum = new double[threads];
        var ready = new Barrier(threads);
        var list = Enumerable.Range(0, threads).Select(i => new Thread(() =>
        {
            byte[] a = GC.AllocateUninitializedArray<byte>(Size), b = GC.AllocateUninitializedArray<byte>(Size);
            a.AsSpan().Fill(1); b.AsSpan().Fill(2);
            ready.SignalAndWait();
            var t = Stopwatch.StartNew();
            long done = 0;
            while (t.Elapsed.TotalSeconds < seconds && !stop.IsCancellationRequested) { Buffer.BlockCopy(a, 0, b, 0, Size); done += 2L * Size; }
            sum[i] = done / t.Elapsed.TotalSeconds / 1e9;
        }) { IsBackground = true }).ToList();
        list.ForEach(t => t.Start());
        list.ForEach(t => t.Join());
        return sum.Sum();
    }

    /// <summary>Nanoseconds to find something that no cache holds.</summary>
    static double Latency(double seconds, CancellationToken stop)
    {
        const int N = 192 * 1024 * 1024 / 64; // one jump per 64 bytes, twice the size of the largest caches
        var next = GC.AllocateUninitializedArray<int>(N * 16);
        var order = Enumerable.Range(0, N).ToArray();
        new Random(5).Shuffle(order);
        for (int i = 0; i < N; i++) next[order[i] * 16] = order[(i + 1) % N] * 16;
        int at = 0;
        long jumps = 0;
        var t = Stopwatch.StartNew();
        while (t.Elapsed.TotalSeconds < seconds && !stop.IsCancellationRequested) { for (int i = 0; i < 100_000; i++) at = next[at]; jumps += 100_000; }
        return t.Elapsed.TotalNanoseconds / jumps + (at == -1 ? 1 : 0);
    }

    // ------------------------------------------------------------ drive

    /// <summary>Reads a file of its own past Windows' cache: in one go, and small pieces from all over it.</summary>
    static (double read, double random) Drive(int megabytes, double seconds, CancellationToken stop)
    {
        string file = Path.Combine(Log.Folder, "bench.tmp");
        const int Piece = 1 << 20;
        IntPtr raw = Marshal.AllocHGlobal(Piece + 4096);
        try
        {
            if (new DriveInfo(Path.GetPathRoot(file)!).AvailableFreeSpace < (megabytes + 512L) << 20) throw new IOException("the drive is nearly full");
            var data = new byte[Piece];
            new Random(1).NextBytes(data);
            using (var f = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            {
                for (int i = 0; i < megabytes; i++) { stop.ThrowIfCancellationRequested(); data[i & 4095]++; f.Write(data); }
                f.Flush(flushToDisk: true);
            }
            var past = (FileOptions)0x20000000; // no buffering
            using var h = File.OpenHandle(file, FileMode.Open, FileAccess.Read, FileShare.Read, past | FileOptions.RandomAccess);
            unsafe
            {
                byte* at = (byte*)((raw + 4095) & ~(nint)4095);
                var t = Stopwatch.StartNew();
                long done = 0;
                while (t.Elapsed.TotalSeconds < seconds && !stop.IsCancellationRequested)
                    for (int i = 0; i < megabytes && t.Elapsed.TotalSeconds < seconds; i++) done += RandomAccess.Read(h, new Span<byte>(at, Piece), (long)i << 20);
                double read = done / t.Elapsed.TotalSeconds / 1e6;
                var rnd = new Random(2);
                long pieces = 0;
                t.Restart();
                while (t.Elapsed.TotalSeconds < seconds && !stop.IsCancellationRequested) { RandomAccess.Read(h, new Span<byte>(at, 4096), (long)rnd.Next(megabytes * 256) * 4096); pieces++; }
                return (read, pieces * 4096 / t.Elapsed.TotalSeconds / 1e6);
            }
        }
        finally { Marshal.FreeHGlobal(raw); try { File.Delete(file); } catch { } }
    }
}

/// <summary>
/// Gives the graphics card work through Direct3D 11 and times it. Nothing is shown. The pieces start small and
/// grow, so a slow card is never busy long enough for Windows to think it hangs.
/// </summary>
sealed class GpuBench : IDisposable
{
    IntPtr _device, _context, _math, _fetch, _buffer, _view, _constants, _query;
    const int Megabytes = 256;
    public string Name { get; } = "";

    const string Code = """
        cbuffer C : register(b0) { uint Steps; uint Seed; uint Mask; uint Pad; };
        RWStructuredBuffer<uint> Data : register(u0);
        [numthreads(16, 16, 1)]
        void Math(uint3 id : SV_DispatchThreadID)
        {
            float4 p = float4(id.xy * 0.0017 + 0.1, Seed * 0.001 + 0.2, 0.3), q = 0;
            for (uint i = 0; i < Steps; i++)
            {
                float d = dot(p, p) + 0.0001;
                p = abs(p.yzwx) / d - float4(0.63, 0.51, 0.72, 0.44);
                q += sin(p * 1.7) * exp(-d * 0.1);
                p += q.wxyz * 0.013;
            }
            if (q.x > 1e20) Data[id.x & Mask] = asuint(q.y);
        }
        [numthreads(16, 16, 1)]
        void Fetch(uint3 id : SV_DispatchThreadID)
        {
            uint at = (id.x * 1973 + id.y * 9277 + Seed * 26699) * 64, sum = 0;
            for (uint i = 0; i < Steps; i++)
            {
                uint o = at & Mask;
                sum += Data[o] + Data[(o + 16) & Mask] + Data[(o + 32) & Mask] + Data[(o + 48) & Mask];
                at = at * 5 + 4097 * 64 + (sum & 1) * 64;
            }
            if (sum == 0x12345678) Data[id.x & Mask] = sum;
        }
        """;

    public unsafe GpuBench()
    {
        try
        {
            IntPtr adapter = Adapter(out string name);
            Name = name;
            int level = 0xB000;
            Check(D3D11CreateDevice(adapter, adapter == IntPtr.Zero ? 1 : 0, IntPtr.Zero, 0, ref level, 1, 7, out _device, out _, out _context));
            if (adapter != IntPtr.Zero) Marshal.Release(adapter);
            _math = Shader("Math");
            _fetch = Shader("Fetch");
            // The buffer the second part reads all over: width, usage, bind (unordered access), cpu, misc (structured), stride.
            int* desc = stackalloc int[6] { Megabytes << 20, 0, 0x80, 0, 0x40, 4 };
            IntPtr p;
            Check(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)Slot(_device, 3))(_device, desc, null, &p)); _buffer = p;
            Check(((delegate* unmanaged<IntPtr, IntPtr, void*, IntPtr*, int>)Slot(_device, 8))(_device, _buffer, null, &p)); _view = p;
            int* small = stackalloc int[6] { 16, 0, 4, 0, 0, 0 };
            Check(((delegate* unmanaged<IntPtr, void*, void*, IntPtr*, int>)Slot(_device, 3))(_device, small, null, &p)); _constants = p;
            int* query = stackalloc int[2] { 0, 0 }; // "is it done?"
            Check(((delegate* unmanaged<IntPtr, void*, IntPtr*, int>)Slot(_device, 24))(_device, query, &p)); _query = p;
        }
        catch { Dispose(); throw; }
    }

    static unsafe void* Slot(IntPtr o, int i) => (*(void***)o)[i];

    /// <summary>The card with the most memory of its own: on a laptop not the one inside the processor.</summary>
    static unsafe IntPtr Adapter(out string name)
    {
        name = "";
        var id = new Guid("770aae78-f26f-4dba-a829-253c83d1b387");
        if (CreateDXGIFactory1(ref id, out IntPtr factory) < 0) return IntPtr.Zero;
        IntPtr best = IntPtr.Zero;
        ulong most = 0;
        byte* desc = stackalloc byte[320];
        for (uint i = 0; i < 16; i++)
        {
            IntPtr a;
            if (((delegate* unmanaged<IntPtr, uint, IntPtr*, int>)Slot(factory, 12))(factory, i, &a) < 0) break;
            // Name (128 letters), four numbers, dedicated memory; the flags at the end say whether it is made of software.
            bool ok = ((delegate* unmanaged<IntPtr, void*, int>)Slot(a, 10))(a, desc) >= 0;
            ulong memory = ok ? *(ulong*)(desc + 272) : 0;
            bool software = ok && (*(uint*)(desc + 304) & 2) != 0;
            if (ok && !software && (best == IntPtr.Zero || memory > most))
            {
                if (best != IntPtr.Zero) Marshal.Release(best);
                (best, most, name) = (a, memory, new string((char*)desc).Trim());
            }
            else Marshal.Release(a);
        }
        Marshal.Release(factory);
        return best;
    }

    unsafe IntPtr Shader(string entry)
    {
        byte[] code = Encoding.ASCII.GetBytes(Code);
        int r = D3DCompile(code, code.Length, null, IntPtr.Zero, IntPtr.Zero, entry, "cs_5_0", 0x8000, 0, out IntPtr blob, out IntPtr errors);
        if (errors != IntPtr.Zero)
        {
            if (r < 0) { string text = Marshal.PtrToStringAnsi((IntPtr)((delegate* unmanaged<IntPtr, void*>)Slot(errors, 3))(errors)) ?? ""; Marshal.Release(errors); throw new InvalidOperationException(text); }
            Marshal.Release(errors);
        }
        Check(r);
        void* at = ((delegate* unmanaged<IntPtr, void*>)Slot(blob, 3))(blob);
        nint size = ((delegate* unmanaged<IntPtr, nint>)Slot(blob, 4))(blob);
        IntPtr shader;
        int made = ((delegate* unmanaged<IntPtr, void*, nint, IntPtr, IntPtr*, int>)Slot(_device, 18))(_device, at, size, IntPtr.Zero, &shader);
        Marshal.Release(blob);
        Check(made);
        return shader;
    }

    public double Math(double seconds, CancellationToken stop) => Time(_math, 64, seconds, stop);
    public double Fetch(double seconds, CancellationToken stop) => Time(_fetch, 24, seconds, stop);

    /// <summary>Billions of steps a second.</summary>
    unsafe double Time(IntPtr shader, uint steps, double seconds, CancellationToken stop)
    {
        IntPtr view = _view, constants = _constants;
        ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, uint*, void>)Slot(_context, 68))(_context, 0, 1, &view, null);
        ((delegate* unmanaged<IntPtr, IntPtr, void*, uint, void>)Slot(_context, 69))(_context, shader, null, 0);
        ((delegate* unmanaged<IntPtr, uint, uint, IntPtr*, void>)Slot(_context, 71))(_context, 0, 1, &constants);
        uint groups = 8;
        double best = 0;
        var all = Stopwatch.StartNew();
        uint* c = stackalloc uint[4];
        for (uint round = 1; all.Elapsed.TotalSeconds < seconds && !stop.IsCancellationRequested; round++)
        {
            (c[0], c[1], c[2], c[3]) = (steps, round, (Megabytes << 18) - 1, 0);
            ((delegate* unmanaged<IntPtr, IntPtr, uint, void*, void*, uint, uint, void>)Slot(_context, 48))(_context, _constants, 0, null, c, 0, 0);
            var t = Stopwatch.StartNew();
            ((delegate* unmanaged<IntPtr, uint, uint, uint, void>)Slot(_context, 41))(_context, groups, groups, 1);
            ((delegate* unmanaged<IntPtr, IntPtr, void>)Slot(_context, 28))(_context, _query);
            int done = 0, r;
            while ((r = ((delegate* unmanaged<IntPtr, IntPtr, void*, uint, uint, int>)Slot(_context, 29))(_context, _query, &done, 4, 0)) == 1)
            {
                if (t.Elapsed.TotalSeconds > 3) throw new TimeoutException("the graphics card did not answer");
                Thread.SpinWait(200);
            }
            Check(r);
            double ms = t.Elapsed.TotalMilliseconds;
            if (ms >= 15) best = System.Math.Max(best, groups * (double)groups * 256 * steps / ms / 1e6);
            // Pieces of 30 to 60 thousandths of a second: long enough to time, short enough to stay polite.
            if (ms < 30 && groups < 1024) groups = System.Math.Min(1024, (uint)(groups * System.Math.Clamp(System.Math.Sqrt(45 / System.Math.Max(0.5, ms)), 1.1, 3)));
            else if (ms > 90 && groups > 2) groups = (uint)System.Math.Max(2, groups * 0.7);
            else if (ms < 30 && steps < 4096) steps *= 2;
        }
        if (best <= 0 && !stop.IsCancellationRequested) throw new InvalidOperationException("too slow to measure");
        return best;
    }

    static void Check(int r) { if (r < 0) Marshal.ThrowExceptionForHR(r); }

    public void Dispose()
    {
        foreach (IntPtr p in new[] { _query, _constants, _view, _buffer, _fetch, _math, _context, _device }) if (p != IntPtr.Zero) Marshal.Release(p);
        _query = _constants = _view = _buffer = _fetch = _math = _context = _device = IntPtr.Zero;
    }

    [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr software, uint flags, ref int level, uint levels, uint sdk, out IntPtr device, out int got, out IntPtr context);
    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid id, out IntPtr factory);
    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)] static extern int D3DCompile(byte[] code, nint size, string? name, IntPtr defines, IntPtr include, string entry, string target, uint flags1, uint flags2, out IntPtr blob, out IntPtr errors);
}
