using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace SampleGame;

/// <summary>
/// SampleGame seconds fps truth.json [--disk | --busy | --story] [--window | --small]: shows pictures with Direct3D 11 at a steady rate. Now and
/// then, never at the same distance, it stops for a tenth of a second or more: to compile shaders with Direct3D 12, to read
/// from the disk (--disk), while another program, Indexer.exe, is busy in the background (--busy), or for no reason that anybody could see (--story). A story also has two loading screens, a cutscene
/// and a freeze. It notes the moment of every picture and writes down what a perfect measurement would say about the
/// gameplay. --window: in a window of its own size, for very many pictures a second. --small: a little window out of sight, to try it out.
/// </summary>
static unsafe class Program
{
    [DllImport("d3d11.dll")] static extern int D3D11CreateDeviceAndSwapChain(nint adapter, int type, nint software, uint flags, nint levels, uint n, uint sdk, byte* desc, out nint chain, out nint device, out int level, out nint context);
    [DllImport("d3d12.dll")] static extern int D3D12CreateDevice(nint adapter, int level, in Guid riid, out nint device);
    [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)] static extern int D3DCompile(byte[] code, nint size, string? name, nint defines, nint include, string entry, string target, uint flags1, uint flags2, out nint blob, out nint errors);
    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint window);

    static void* Slot(nint o, int i) => (*(void***)o)[i];
    static void Check(int r, string what) { if (r < 0) throw new InvalidOperationException($"{what}: 0x{r:x8}"); }

    [STAThread]
    static int Main(string[] a)
    {
        if (a[0] == "--work") return Work(int.Parse(a[1]));
        int seconds = int.Parse(a[0]), fps = int.Parse(a[1]);
        bool small = a.Contains("--small"), disk = a.Contains("--disk"), story = a.Contains("--story"), busy = a.Contains("--busy");
        // What is no gameplay: when it begins and ends, in seconds, and its frame rate. 0: no picture at all.
        var scenes = !story ? [] : new (string Kind, double From, double To, int Fps)[] { ("loading", 70, 77, 0), ("loading", 120, 130, 8), ("cutscene", 175, 200, 30), ("freeze", 250, 252.5, 0) };
        timeBeginPeriod(1);
        bool windowed = a.Contains("--window");
        var area = windowed ? new Rectangle(700, 420, 320, 180) : small ? new Rectangle(-3000, -3000, 320, 200) : Screen.PrimaryScreen!.Bounds;
        using var window = new Quiet(small) { Text = "Sample Game", FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = area, ShowInTaskbar = !small };
        window.Show();
        if (!small) { window.Activate(); SetForegroundWindow(window.Handle); }

        // a picture to show, on the graphics card or, where there is none, by the processor
        byte* d = stackalloc byte[72];
        new Span<byte>(d, 72).Clear();
        (*(int*)d, *(int*)(d + 4), *(int*)(d + 16)) = (windowed ? 320 : 480, windowed ? 180 : 270, 87); // size, colours. Windows stretches it: small, because a processor may have to paint it
        (*(int*)(d + 28), *(int*)(d + 36), *(int*)(d + 40)) = (1, 0x20, 3);          // no smoothing, to draw on, three pictures
        (*(nint*)(d + 48), *(int*)(d + 56), *(int*)(d + 60)) = (window.Handle, 1, 4); // in the window, handed over as it is
        // Many pictures a second: copied to the window like older games do it, as handing over waits for Windows without a graphics card.
        if (fps > 200) (*(int*)(d + 40), *(int*)(d + 60)) = (1, 0);
        nint chain = 0, device = 0, context = 0;
        int made = -1;
        foreach (int type in new[] { 1, 5 })
            if ((made = D3D11CreateDeviceAndSwapChain(0, type, 0, 0, 0, 0, 7, d, out chain, out device, out _, out context)) >= 0) break;
        Check(made, "Direct3D 11");
        Guid texture = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");
        nint buffer, view;
        Check(((delegate* unmanaged<nint, uint, Guid*, nint*, int>)Slot(chain, 9))(chain, 0, &texture, &buffer), "picture");
        Check(((delegate* unmanaged<nint, nint, void*, nint*, int>)Slot(device, 9))(device, buffer, null, &view), "view");
        bool twelve = D3D12CreateDevice(0, 0xb000, new Guid("189819f1-1db6-4b57-be54-1821339b85f7"), out nint compiler) >= 0;

        var random = new Random(11);
        var salt = new Random();
        // The same program under another name: works for eight to fifteen seconds now and then, not to a rhythm.
        var shifts = new List<(double From, double To)>();
        for (double t = 15_000 + new Random(4).Next(5000); busy && t < seconds * 1000;)
        {
            var dice = new Random((int)t);
            double end = t + 8000 + dice.Next(7000);
            shifts.Add((t, end));
            t = end + 12_000 + dice.Next(28_000);
        }
        using var work = new EventWaitHandle(false, EventResetMode.ManualReset, Signal);
        if (busy)
        {
            string other = Path.Combine(AppContext.BaseDirectory, "Indexer.exe");
            File.Copy(Environment.ProcessPath!, other, true);
            Process.Start(new ProcessStartInfo(other, "--work " + Environment.ProcessId) { UseShellExecute = false })!.Dispose();
        }
        string file = Path.Combine(AppContext.BaseDirectory, "level.dat");
        if (disk) File.WriteAllBytes(file, Enumerable.Range(0, 64 << 20).Select(i => (byte)(i * 31 >> 7)).ToArray());
        // past the memory of Windows, so that the disk has to work
        using var level = disk ? new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 0, (FileOptions)0x20000000) : null;
        byte* room = (byte*)NativeMemory.AlignedAlloc(1 << 20, 4096);
        var frames = new List<double>(seconds * fps + 1000);
        var times = new List<double>(seconds * fps + 1000); // of gameplay only
        var stutters = new List<double>();
        bool skip = false;
        double step = 1000.0 / fps, next = 0, stutterAt = 25_000;
        var clock = Stopwatch.StartNew();
        var began = DateTime.UtcNow;
        float* colour = stackalloc float[4];
        while (clock.Elapsed.TotalSeconds < seconds && !window.IsDisposed)
        {
            Application.DoEvents();
            double now = clock.Elapsed.TotalMilliseconds;
            var shift = shifts.Find(s => now > s.From && now < s.To);
            bool working = shift.To > 0;
            if (busy) { if (working) work.Set(); else work.Reset(); }
            int at = Array.FindIndex(scenes, s => now >= s.From * 1000 && now < s.To * 1000);
            if (at >= 0 && scenes[at].Fps == 0)
            {
                while (clock.Elapsed.TotalSeconds < scenes[at].To) { Application.DoEvents(); Thread.Sleep(5); }
                next = now = clock.Elapsed.TotalMilliseconds;
                skip = true;
            }
            else if (at >= 0) skip = true;
            double pace = at >= 0 && scenes[at].Fps > 0 ? 1000.0 / scenes[at].Fps : step;
            // Stutters keep away from where a scene begins or ends: which side they belong to would be a matter of opinion.
            if (now >= stutterAt && (!busy || working && now > shift.From + 1500) && now < seconds * 1000 - 5000 && !scenes.Any(s => now > s.From * 1000 - 4000 && now < s.To * 1000 + 4000))
            {
                double from = now, atLeast = 110 + random.Next(120);
                if (level != null)
                    while (clock.Elapsed.TotalMilliseconds - from < atLeast)
                        if (level.Read(new Span<byte>(room, 1 << 20)) < 1 << 20) level.Position = 0;
                if (!story && !busy && level == null)
                    do { if (twelve) Compile(compiler, salt); } while (twelve && clock.Elapsed.TotalMilliseconds - from < atLeast);
                while (clock.Elapsed.TotalMilliseconds - from < atLeast) Thread.Sleep(1);
                stutters.Add(clock.Elapsed.TotalMilliseconds - from);
                stutterAt = clock.Elapsed.TotalMilliseconds + (busy ? 1200 + random.Next(2500) : 4000 + random.Next(9000));
                next = clock.Elapsed.TotalMilliseconds;
            }
            // to the moment of the next picture: asleep for most of it, then awake
            next += pace;
            double left = next - clock.Elapsed.TotalMilliseconds;
            if (left < -pace) next = clock.Elapsed.TotalMilliseconds;
            if (left > 2.5) Thread.Sleep((int)(left - 2));
            while (clock.Elapsed.TotalMilliseconds < next) Thread.SpinWait(20);
            (colour[0], colour[1], colour[2], colour[3]) = (.05f, .1f + .1f * (float)Math.Sin(next / 700), .2f, 1);
            ((delegate* unmanaged<nint, nint, float*, void>)Slot(context, 50))(context, view, colour);
            double shown = clock.Elapsed.TotalMilliseconds;
            if (frames.Count > 0 && !skip) times.Add(shown - frames[^1]);
            skip = false;
            frames.Add(shown);
            Check(((delegate* unmanaged<nint, uint, uint, int>)Slot(chain, 8))(chain, 0, 0), "show");
        }

        var worst = times.OrderDescending().ToList();
        double Low(double share) { int n = Math.Max(1, (int)Math.Ceiling(times.Count * share)); return 1000 / worst.Take(n).Average(); }
        // every picture: when it was shown, and how long the one before had stayed
        File.WriteAllLines(Path.ChangeExtension(a[2], ".csv"), frames.Skip(1).Select((t, i) => string.Create(CultureInfo.InvariantCulture, $"{(began - DateTime.UnixEpoch).TotalMilliseconds + t:0.00},{t - frames[i]:0.000}")));
        double Lasted(string kind) => scenes.Where(s => s.Kind == kind).Sum(s => s.To - s.From);
        File.WriteAllText(a[2], string.Create(CultureInfo.InvariantCulture, $$"""{ "seconds": {{frames[^1] / 1000:0.0}}, "frames": {{frames.Count}}, "avg": {{1000 / times.Average():0.00}}, "low1": {{Low(.01):0.00}}, "low01": {{Low(.001):0.00}}, "stops": {{stutters.Count}}, "stutters": {{Stutters(times)}}, "longest": {{worst[0]:0.0}}, "cause": "{{(story ? "" : busy ? "Indexer being busy" : disk ? "reading from the disk" : twelve ? "compiling shaders" : "?")}}", "loads": {{scenes.Count(s => s.Kind == "loading")}}, "loading": {{Lasted("loading")}}, "cutscenes": {{scenes.Count(s => s.Kind == "cutscene")}}, "cutscene": {{Lasted("cutscene")}}, "freezes": {{scenes.Count(s => s.Kind == "freeze")}} }"""));
        return 0;
    }

    const string Signal = "NotchHUD.SampleGame.Work";

    /// <summary>The other program: two threads that calculate as long as the game says so, until the game ends.</summary>
    static int Work(int game)
    {
        using var work = new EventWaitHandle(false, EventResetMode.ManualReset, Signal);
        using var parent = Process.GetProcessById(game);
        for (int i = 0; i < 2; i++)
            new Thread(() => { while (true) { work.WaitOne(); for (int k = 0; k < 1000; k++) Thread.SpinWait(100); } }) { IsBackground = true }.Start();
        parent.WaitForExit();
        return 0;
    }

    /// <summary>Pictures that took far longer than usual, the usual being the middle of the hundred around them.</summary>
    static int Stutters(List<double> times)
    {
        int found = 0;
        for (int i = 0; i < times.Count; i++)
        {
            if (times[i] < 12) continue;
            double usual = times.Skip(Math.Max(0, i - 50)).Take(100).Order().ElementAt(Math.Min(50, times.Count / 2));
            if (times[i] > usual * 2.5 && times[i] > usual + 12) found++;
        }
        return found;
    }

    /// <summary>One pipeline that nobody has made before, so that no store of finished ones can answer.</summary>
    static void Compile(nint device, Random salt)
    {
        var body = new StringBuilder("RWStructuredBuffer<float> o : register(u0); [RootSignature(\"UAV(u0)\")] [numthreads(8,8,1)] void m(uint3 i : SV_DispatchThreadID) { float x = i.x, y = i.y;");
        for (int k = 0; k < 60; k++) body.Append(CultureInfo.InvariantCulture, $"[branch] if (x > {salt.NextDouble():0.0000}) x = sin(x * {salt.NextDouble():0.0000}) + cos(y + {salt.NextDouble():0.0000}); y = sqrt(abs(x * y)) + {salt.NextDouble():0.0000};");
        byte[] code = Encoding.ASCII.GetBytes(body.Append("o[i.x] = x + y; }").ToString());
        Check(D3DCompile(code, code.Length, null, 0, 0, "m", "cs_5_1", 0, 0, out nint blob, out _), "shader");
        nint* desc = stackalloc nint[7];
        new Span<nint>(desc, 7).Clear();
        desc[1] = (nint)((delegate* unmanaged<nint, void*>)Slot(blob, 3))(blob);
        desc[2] = ((delegate* unmanaged<nint, nint>)Slot(blob, 4))(blob);
        nint pipeline;
        Guid iid = new("765a30f3-f624-4c6f-a828-ace948622445");
        int r = ((delegate* unmanaged<nint, void*, Guid*, nint*, int>)Slot(device, 11))(device, desc, &iid, &pipeline);
        if (r >= 0) Marshal.Release(pipeline);
        Marshal.Release(blob);
    }

    sealed class Quiet(bool small) : Form { protected override bool ShowWithoutActivation => small; }
}
