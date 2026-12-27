using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;

namespace NotchHUD;
static class PerfMain
{
    [STAThread]
    internal static void Main(string[] a)
    {
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        Directory.CreateDirectory(Log.Folder);
        int sec = a.Length > 0 ? int.Parse(a[0]) : 12;
        if (a.Length > 1) L.Use(a[1]); // perf 12 tr
        NotchWindow.Calibrate();
        foreach (var sc in new[]
        {
            "wide-desktop",
            "small-desktop",
            "aurora-desktop",
            "wide-game",
            "small-game"
        }

        )
            NotchWindow.PerfRun(sc, sec);
    }
}

sealed partial class NotchWindow
{
    [DllImport("user32.dll")]
    static extern uint GetGuiResources(IntPtr p, uint f);
    [DllImport("kernel32.dll")]
    static extern bool QueryProcessCycleTime(IntPtr process, out ulong cycles);
    static double s_perMs;
    /// <summary>Processor time in ms. Windows' own count goes in steps of 15.6 ms, too coarse for so little work.</summary>
    static double Worked()
    {
        QueryProcessCycleTime(GetCurrentProcess(), out ulong c);
        return c / s_perMs;
    }
    [DllImport("kernel32.dll")]
    static extern IntPtr GetCurrentProcess();
    internal static void Calibrate()
    {
        var w = Stopwatch.StartNew();
        QueryProcessCycleTime(GetCurrentProcess(), out ulong a);
        while (w.ElapsedMilliseconds < 300) { }
        QueryProcessCycleTime(GetCurrentProcess(), out ulong b);
        s_perMs = (b - a) / w.Elapsed.TotalMilliseconds;
    }
    public static void PerfRun(string sc, int sec)
    {
        Config.ReadOnly = true;
        var win = new NotchWindow(preview: true);
        var c = win._config;
        c.Scale = 1;
        c.Opacity = 70;
        c.Alerts = false;
        c.Optimizer = false;
        c.Intro = false;
        c.Summary = false;
        c.FullscreenFix = false;
        c.AlwaysOn = false;
        c.CheckUpdates = false;
        c.NowPlaying = true;
        c.Animate = true;
        c.Motion = true;
        c.Accent = sc.StartsWith("aurora") ? "Aurora" : "Cyberpunk";
        c.Wide = sc.StartsWith("wide");
        c.Layout = new LayoutSet();
        foreach (Surface s in Enum.GetValues<Surface>())
            foreach (var x in c.Layout.Get(s))
                x.On = true;
        _ = win.Handle;
        win._shown = true;
        win._bootStart = Environment.TickCount64 - 60000;
        bool game = sc.EndsWith("game");
        var rnd = new Random(5);
        var m = win._sensors;
        bool stop = false;
        void Sens()
        {
            m.CpuTemp = 45 + rnd.Next(3);
            m.GpuTemp = 50 + rnd.Next(4);
            m.CpuLoad = 4 + rnd.Next(12);
            m.CpuMaxThread = 40;
            m.GpuLoad = game ? 90 + rnd.Next(10) : 3 + rnd.Next(10);
            m.CpuClockMHz = 5425;
            m.GpuClockMHz = 588;
            m.CpuPowerW = 40 + rnd.Next(8);
            m.GpuPowerW = 27 + rnd.Next(4);
            m.VramUsedMB = 2900 + rnd.Next(80);
            m.VramTotalMB = 16384;
            m.RamUsedGB = 17.2f + rnd.Next(4) * .1f;
            m.RamTotalGB = 32;
            win._net.LastMs = 18 + rnd.Next(6);
            win._net.Net.Add(20);
        }

        Sens();
        var st = new System.Threading.Timer(_ => Sens(), null, 1000, 1000);
        Thread? feed = null;
        IntPtr fg = Front = RealForeground();
        GetWindowThreadProcessId(fg, out uint pid);
        if (game)
        {
            feed = new Thread(() =>
            {
                var sw = Stopwatch.StartNew();
                double ts = 0;
                int i = 0;
                while (!stop)
                {
                    double now = sw.Elapsed.TotalMilliseconds;
                    while (ts < now)
                    {
                        ts += 6.0 + rnd.NextDouble() * .8 + (++i % 400 == 0 ? 25 : 0);
                        win._frames.Present((int)pid, ts, Environment.TickCount64, true);
                    }

                    Thread.Sleep(50);
                }
            })
            {
                IsBackground = true
            };
            feed.Start();
            Thread.Sleep(300);
            win.StartSession((int)pid, fg, false);
        }

        win.Tick();
        win._dataTimer.Start();
        var warm = new System.Windows.Forms.Timer
        {
            Interval = 3000
        };
        var end = new System.Windows.Forms.Timer
        {
            Interval = sec * 1000
        };
        double cpu0 = 0;
        long al0 = 0, t0 = 0;
        int g0 = 0;
        using var me = Process.GetCurrentProcess();
        warm.Tick += (_, _) =>
        {
            warm.Stop();
            me.Refresh();
            cpu0 = Worked();
            al0 = GC.GetTotalAllocatedBytes();
            t0 = Environment.TickCount64;
            NotchWindow.Pushed = 0;
            g0 = win._inGame ? 1 : 0;
            end.Start();
        };
        end.Tick += (_, _) =>
        {
            end.Stop();
            me.Refresh();
            double s = (Environment.TickCount64 - t0) / 1000.0;
            double ms = Worked() - cpu0;
            Console.WriteLine($"{sc, -15} cpu {ms / s, 6:0.0} ms/s  frames {NotchWindow.Pushed / s, 5:0.0}/s  alloc {(GC.GetTotalAllocatedBytes() - al0) / s / 1024, 7:0} KB/s  gdi {GetGuiResources(me.Handle, 0)}  ingame {g0}->{(win._inGame ? 1 : 0)}  size {win._w:0}x{win._h:0}");
            Application.ExitThread();
        };
        warm.Start();
        Application.Run();
        stop = true;
        feed?.Join();
        st.Dispose();
        win._dataTimer.Stop();
        win._animTimer.Stop();
    }
}
