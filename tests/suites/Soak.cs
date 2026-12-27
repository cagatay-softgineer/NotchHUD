using System.Diagnostics;
using System.Reflection;

namespace NotchHUD;

/// <summary>
/// Looks for memory that is never given back: each part that works all the time is run many times as often as in use,
/// then what is left after tidying up is compared. Arguments: seconds for each part, then for the whole app standing still.
/// </summary>
static class SoakMain
{
    const BindingFlags B = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static readonly Process Me = Process.GetCurrentProcess();

    static (double managed, double priv) Left()
    {
        for (int i = 0; i < 3; i++) { GC.Collect(2, GCCollectionMode.Aggressive, true, true); GC.WaitForPendingFinalizers(); }
        Me.Refresh();
        return (GC.GetTotalMemory(true) / 1048576.0, Me.PrivateMemorySize64 / 1048576.0);
    }

    static void Part(string name, double seconds, Action once, int perHour)
    {
        for (int i = 0; i < 5; i++) once();
        var (m0, p0) = Left();
        int n = 0, h0 = Me.HandleCount;
        var w = Stopwatch.StartNew();
        long a0 = GC.GetTotalAllocatedBytes();
        while (w.Elapsed.TotalSeconds < seconds) { once(); n++; if ((n & 15) == 0) Application.DoEvents(); }
        double alloc = (GC.GetTotalAllocatedBytes() - a0) / 1048576.0 / n;
        var (m1, p1) = Left();
        double hours = n / (double)perHour;
        Console.WriteLine($"{name,-22} {n,6} times = {hours,5:0.0} h   left: managed {m1 - m0,6:0.0} MB, private {p1 - p0,6:0.0} MB, handles {Me.HandleCount - h0,4}   allocates {alloc * perHour,7:0} MB an hour");
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        double each = a.Length > 0 ? double.Parse(a[0]) : 8;
        int still = a.Length > 1 ? int.Parse(a[1]) : 60;
        Config.ReadOnly = true;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        var type = typeof(NotchWindow);
        var win = (NotchWindow)type.GetConstructor(B, new[] { typeof(bool) })!.Invoke(new object[] { true });
        object? G(string n) => type.GetField(n, B)!.GetValue(win);
        object? Call(string n, params object?[] x) => type.GetMethod(n, B)!.Invoke(win, x);
        _ = win.Handle;
        var c = (Config)G("_config")!;
        (c.Cockpit, c.CheckUpdates, c.EventWatch, c.Voice, c.Animate, c.Motion) = (false, false, false, false, true, true);
        var sensors = (Sensors)G("_sensors")!;
        sensors.Start();
        Thread.Sleep(4000);
        typeof(Sensors).GetField("_timer", B)!.GetValue(sensors)!.GetType().GetMethod("Change", new[] { typeof(int), typeof(int) })!.Invoke(typeof(Sensors).GetField("_timer", B)!.GetValue(sensors), new object[] { -1, -1 });
        Thread.Sleep(1500);
        var poll = typeof(Sensors).GetMethod("Poll", B)!;
        Part("sensors", each, () => poll.Invoke(sensors, null), 3600);
        var computer = typeof(Sensors).GetFields(B).Select(f => f.GetValue(sensors)).OfType<LibreHardwareMonitor.Hardware.Computer>().First();
        var kept = computer.Hardware.SelectMany(h => h.Sensors.Concat(h.SubHardware.SelectMany(s => s.Sensors))).ToList();
        Console.WriteLine($"  {kept.Count} sensors keep {kept.Sum(s => s.Values.Count())} old values, window {kept.FirstOrDefault()?.ValuesTimeWindow}");
        Part("all programs", each, () => Processes.All(), 3600);
        Part("notch", each, () => Call("Tick"), 4 * 3600);
        win.ToggleCockpit();
        Application.DoEvents();
        var form = (CockpitForm)G("_cockpit")!;
        Part("cockpit", each, () => { Call("Trends"); Call("FeedCockpit", true); Application.DoEvents(); }, 3600);
        using (var bmp = new Bitmap(form.Width, form.Height)) Part("cockpit drawn", each, () => form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height)), 3600);
        Part("learning", 1, () => { Learner.StudySoon(); Thread.Sleep(100); }, 2);
        // Garbage may pile up to this much before .NET tidies up.
        long most = 0;
        for (int i = 0; i < 400_000; i++) { GC.KeepAlive(new byte[1000]); if (i % 1000 == 0) most = Math.Max(most, GC.GetTotalMemory(false)); }
        Console.WriteLine($"garbage piles up to {(most - Left().managed * 1048576) / 1048576:0} MB");

        // The whole app as it stands on the desktop.
        typeof(Sensors).GetField("_timer", B)!.SetValue(sensors, new System.Threading.Timer(_ => poll.Invoke(sensors, null), null, 0, 1000));
        ((System.Windows.Forms.Timer)G("_dataTimer")!).Start();
        var (m0, p0) = Left();
        var until = Stopwatch.StartNew();
        double next = 0;
        while (until.Elapsed.TotalSeconds < still)
        {
            Application.DoEvents();
            Thread.Sleep(5);
            if (until.Elapsed.TotalSeconds < next) continue;
            next += still / 6.0;
            Me.Refresh();
            Console.WriteLine($"  {until.Elapsed.TotalSeconds,4:0} s: private {Me.PrivateMemorySize64 / 1048576.0:0.0} MB, managed {GC.GetTotalMemory(false) / 1048576.0:0.0} MB, committed {GC.GetGCMemoryInfo().TotalCommittedBytes / 1048576.0:0.0} MB, collections {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}");
        }
        var (m1, p1) = Left();
        Console.WriteLine($"standing still {still} s   left: managed {m1 - m0:0.0} MB, private {p1 - p0:0.0} MB");
        Environment.Exit(0);
        return 0;
    }
}
