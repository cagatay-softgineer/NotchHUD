using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;

namespace NotchHUD;
// What NotchHUD's parts keep in memory, and how much low memory mode saves. Nothing is shown. Argument: seconds.
static class MemoryProbeMain
{
    const BindingFlags B = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static double WsPrivate()
    {
        using var c = new PerformanceCounter("Process", "Working Set - Private", Process.GetCurrentProcess().ProcessName, true);
        return c.RawValue / 1048576.0;
    }
    static void Say(string what)
    {
        using var me = Process.GetCurrentProcess();
        var gc = GC.GetGCMemoryInfo();
        Console.WriteLine($"{what,-44} in RAM {me.WorkingSet64 / 1048576.0,6:0.0}  own RAM {WsPrivate(),6:0.0}  private {me.PrivateMemorySize64 / 1048576.0,6:0.0}  managed {GC.GetTotalMemory(false) / 1048576.0,5:0.0} (committed {gc.TotalCommittedBytes / 1048576.0:0.0})  page faults {Faults():n0}  cpu {me.TotalProcessorTime.TotalSeconds:0.0} s");
    }
    [StructLayout(LayoutKind.Sequential)] struct Counters { public uint cb, Faults; public nuint a, b, c, d, e, f, g, h; }
    [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr p, out Counters c, uint cb);
    static uint Faults() => GetProcessMemoryInfo(Process.GetCurrentProcess().Handle, out var c, (uint)Marshal.SizeOf<Counters>()) ? c.Faults : 0;

    [STAThread]
    internal static int Main(string[] a)
    {
        int run = a.Length > 0 ? int.Parse(a[0]) : 12;
        Config.ReadOnly = true;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        Say("started");
        var win = (NotchWindow)typeof(NotchWindow).GetConstructor(B, new[] { typeof(bool) })!.Invoke(new object[] { true });
        object? G(string n) => typeof(NotchWindow).GetField(n, B)!.GetValue(win);
        _ = win.Handle;
        var c = (Config)G("_config")!;
        (c.Cockpit, c.CheckUpdates, c.EventWatch, c.Voice, c.Record) = (false, false, false, false, false);
        Say("window");
        void Go(double s) { var w = Stopwatch.StartNew(); while (w.Elapsed.TotalSeconds < s) { Application.DoEvents(); Thread.Sleep(10); } }
        var sensors = (Sensors)G("_sensors")!;
        sensors.Start(); Go(6);
        Say("sensors, 6 s");
        ((MediaWatch)G("_media")!).Start(); Go(3);
        Say("media, 3 s");
        Learner.StudySoon(); Go(2);
        Say("learned");
        var view = new CockpitView();
        view.Setup(new Size(2560, 1440), "Matrix", false);
        using var canvas = new Canvas();
        canvas.Ensure(2560, 1440);
        Say("Cockpit pictures 2560x1440");
        // The whole window at work, as chosen in Settings and then in low memory mode. The timer is ours, so every tick can be timed.
        var tick = typeof(NotchWindow).GetMethod("Tick", B)!;
        void Work(string what, int seconds)
        {
            using var me = Process.GetCurrentProcess();
            double worst = 0, cpu = me.TotalProcessorTime.TotalMilliseconds;
            var all = Stopwatch.StartNew();
            for (int n = 0; n < seconds * 4; n++)
            {
                var one = Stopwatch.StartNew();
                tick.Invoke(win, null);
                worst = Math.Max(worst, one.Elapsed.TotalMilliseconds);
                while (all.Elapsed.TotalSeconds < (n + 1) * 0.25) { Application.DoEvents(); Thread.Sleep(5); }
            }
            me.Refresh();
            Say(what);
            Console.WriteLine($"{"",-44} longest tick {worst:0.0} ms, processor {(me.TotalProcessorTime.TotalMilliseconds - cpu) / seconds:0.0} ms a second");
        }
        c.LowMemory = "Off";
        Work("settling", 6);
        Work("normal", run / 2);
        c.LowMemory = "Always";
        Work("low memory mode, first 4 s", 4);
        Work("low memory mode", run / 2);
        c.LowMemory = "Off";
        Work("normal again", run / 2);
        GC.KeepAlive(view);
        Environment.Exit(0);
        return 0;
    }
}
