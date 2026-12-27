namespace NotchHUD;
using System.Reflection;

// The real window with the real sensors, Cockpit and notch moved far off the screen.
static class LiveTryMain
{
    static int ok, bad;
    static void Is(bool c, string w)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            Console.WriteLine("FAIL " + w);
        }
    }

    const BindingFlags B = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    static void Wait(int ms)
    {
        long e = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < e)
        {
            Application.DoEvents();
            Thread.Sleep(10);
        }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        var T = typeof(NotchWindow);
        var win = (NotchWindow)T.GetConstructor(B, new[] { typeof(bool) })!.Invoke(new object[] { true });
        object? G(string n) => T.GetField(n, B)!.GetValue(win);
        object? Call(string n, params object? [] x) => T.GetMethod(n, B)!.Invoke(win, x);
        _ = win.Handle;
        var c = (Config)G("_config")!;
        c.Cockpit = false;
        c.CheckUpdates = false;
        c.EventWatch = false;
        c.Voice = false;
        c.Animate = true;
        c.Motion = true;
        var sensors = (Sensors)G("_sensors")!;
        Console.WriteLine("screens: " + string.Join(", ", Screen.AllScreens.Select(s => s.DeviceName + " " + s.Bounds)));
        var second = Screen.AllScreens.FirstOrDefault(s => !s.Primary) ?? Screen.PrimaryScreen!;
        c.CockpitScreen = second.DeviceName;
        c.Monitor = second.DeviceName;
        try
        {
            sensors.Start();
        }
        catch (Exception ex)
        {
            Console.WriteLine("sensors " + ex.Message);
        }

        void Ticks(int n)
        {
            for (int i = 0; i < n; i++)
            {
                Call("Trends");
                Call("FeedCockpit", true);
                T.GetField("_tick", B)!.SetValue(win, (int)Convert.ChangeType(G("_tick")!, typeof(int)) + 1);
                Wait(60);
            }
        }

        win.ToggleCockpit();
        Is(win.CockpitOpen && c.Cockpit, "opens");
        var f = (CockpitForm)G("_cockpit")!;
        Is(f.ScreenName == second.DeviceName, "on the second screen");
        Wait(1500);
        Ticks(60);
        long t0 = Environment.TickCount64;
        while (((System.Collections.ICollection)G("_gameLines")!).Count == 0 && Environment.TickCount64 - t0 < 20000)
            Wait(200);
        Ticks(20);
        var d = (CockpitData)Call("Gather")!;
        Console.WriteLine($"cpu '{d.CpuName}' {d.CpuLoad:0}% gpu '{d.GpuName}' {d.GpuLoad:0}% vram {d.VramUsed:0}/{d.VramTotal:0} ram {d.RamUsed:0.0}/{d.RamTotal:0.0} programs {d.Programs.Count} parts {d.Parts.Count} sessions {d.Sessions.Count} insights {d.Insights.Count}");
        Is(d.Programs.Count > 5, "busiest programs");
        Is(d.RamTotal > 4, "memory");
        Is(d.Games.Count > 0, "games listed: " + d.Games.Count);
        foreach (var g in d.Games)
            Console.WriteLine($"  [{g.Level}] {g.Name}: {g.Text}");
        using (var bmp = new Bitmap(f.Width, f.Height))
        {
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(a[0] + "/live.png");
        }

        var p = System.Diagnostics.Process.GetCurrentProcess();
        p.Refresh();
        var cpu0 = p.TotalProcessorTime;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Wait(5000);
        p.Refresh();
        Console.WriteLine($"standing still with {c.Accent}: {(p.TotalProcessorTime - cpu0).TotalMilliseconds / sw.Elapsed.TotalSeconds:0} ms a second");
        // covered: the alert goes to the Cockpit, and an old one is dropped
        T.GetField("_covered", B)!.SetValue(win, true);
        Call("ShowCard", new SessionRecord { Kind = "benchmark", Game = "Sample", Avg = 80, Low1 = 50, Smoothness = 70 }, new SessionRecord { Avg = 100 }, 300);
        var al = (Alert? )G("_alert");
        Is(al?.Detail.Contains("−20%") == true, "result in the Cockpit: " + al?.Detail);
        Is(((CockpitData)Call("Gather")!).Alert != null, "alert passed on");
        Wait(400);
        Is(((CockpitData)Call("Gather")!).Alert == null, "old alert gone");
        T.GetField("_covered", B)!.SetValue(win, false);
        T.GetField("_preview", B)!.SetValue(win, false);
        if (Screen.AllScreens.Length > 1)
        {
            c.CockpitScreen = "\\\\.\\DISPLAY99";
            Call("WatchCockpit");
            Is(((CockpitForm)G("_cockpit")!).ScreenName == second.DeviceName, "unknown screen: the usual one");
            c.CockpitScreen = Screen.PrimaryScreen!.DeviceName;
            Call("WatchCockpit");
            Is(((CockpitForm)G("_cockpit")!).ScreenName == Screen.PrimaryScreen.DeviceName, "moves to the chosen screen");
            c.CockpitScreen = "";
        }
        else
        {
            Console.WriteLine("one screen: the parts about a second one are left out");
            var k0 = c.CockpitScreen;
            c.CockpitScreen = "";
            Call("WatchCockpit");
            Is(!win.CockpitOpen, "no second screen: closed");
            c.CockpitScreen = k0;
            Call("WatchCockpit");
            Is(win.CockpitOpen, "and open again");
        }

        win.ToggleCockpit();
        Is(!win.CockpitOpen && !c.Cockpit && G("_cockpit") == null, "closes");
        win.ToggleCockpit();
        Call("CockpitClick", "close");
        Is(!win.CockpitOpen, "X closes");
        for (int i = 0; i < 15; i++)
        {
            win.ToggleCockpit();
            Wait(20);
        }

        if (win.CockpitOpen)
            win.ToggleCockpit();
        p.Refresh();
        int h0 = p.HandleCount;
        for (int i = 0; i < 30; i++)
        {
            win.ToggleCockpit();
            Wait(15);
        }

        p.Refresh();
        Is(p.HandleCount - h0 < 60, "nothing left behind: " + h0 + " -> " + p.HandleCount);
        Console.WriteLine($"{ok} passed, {bad} failed");
        Environment.Exit(bad);
        return bad;
    }
}
