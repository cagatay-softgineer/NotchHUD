using System.Diagnostics;

namespace NotchHUD;
// Low memory mode: when it starts and ends, what it holds back, what it leaves alone, and that it really gives memory back.
static class LowTestsMain
{
    internal static int ok, bad;
    internal static void Is(bool c, string w)
    {
        if (c) ok++;
        else { bad++; Console.WriteLine("FAIL " + w); }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Rules();
        GivesBack();
        NotchWindow.Low(); // ends with the mode on
        Console.WriteLine($"{ok} passed, {bad} failed");
        Environment.Exit(bad);
        return bad;
    }

    static void Rules()
    {
        Is(LowMemory.Line(4) == 1 && LowMemory.Line(8) == 1 && Math.Abs(LowMemory.Line(16) - 1.6f) < 0.01 && LowMemory.Line(32) == 2 && LowMemory.Line(128) == 2, "where short begins: 1, 1, 1.6, 2, 2 GB");

        // How many seconds until it changes, at most 200.
        int Until(LowMemory m, float total, float free, float commit, string choice = "Automatic")
        {
            for (int s = 1; s <= 200; s++) if (m.Look(choice, total, free, commit)) return s;
            return -1;
        }
        foreach (var (total, low, room) in new[] { (4f, 0.9f, 1.7f), (8f, 0.9f, 1.7f), (16f, 1.5f, 2.7f), (32f, 1.9f, 3.3f), (64f, 1.9f, 3.3f) })
        {
            var m = new LowMemory();
            Is(Until(m, total, room, 20) == -1 && !m.On, $"{total} GB with {room} free: off");
            Is(Until(m, total, low, 20) == LowMemory.ShortFor && m.On, $"{total} GB with {low} free: on after {LowMemory.ShortFor} s");
            Is(Until(m, total, (low + room) / 2, 20) == -1 && m.On, $"{total} GB, a little more room: stays on");
            Is(Until(m, total, room, 20) == LowMemory.RoomyFor && !m.On, $"{total} GB with {room} free again: off after {LowMemory.RoomyFor} s");
        }

        var x = new LowMemory();
        bool changed = false;
        for (int i = 0; i < 300; i++) changed |= x.Look("Automatic", 16, i % 5 == 4 ? 3 : 0.5f, 20);
        Is(!changed, "short for 4 s at a time: never on");
        for (int i = 0; i < 5; i++) x.Look("Automatic", 16, 0.5f, 20);
        Is(x.On, "on");
        changed = false;
        for (int i = 0; i < 600; i++) changed |= x.Look("Automatic", 16, i % 59 == 58 ? 1 : 8, 20);
        Is(!changed && x.On, "room for 58 s at a time: does not flicker");

        x = new();
        Is(Until(x, 32, 12, 0.8f) == LowMemory.ShortFor, "plenty of free memory, but Windows can hand out no more: on");
        Is(Until(x, 32, 12, 1.5f) == -1 && Until(x, 32, 12, 4) == LowMemory.RoomyFor, "off once it can");

        x = new();
        Is(Until(x, 0, 0, float.MaxValue) == -1, "nothing known yet: off");
        Is(Until(x, 32, 20, 20, "Always") == 1 && Until(x, 32, 20, 20, "Always") == -1 && x.On, "Always: on at once, and stays");
        Is(Until(x, 32, 20, 20) == LowMemory.RoomyFor, "back to Automatic with room: off after a minute");
        Is(Until(x, 32, 0.2f, 0.2f, "Off") == -1, "Off: never on");
        Until(x, 32, 0.5f, 20);
        Is(x.On && Until(x, 32, 0.5f, 20, "Off") == 1 && !x.On, "Off ends it at once");

        foreach (var (text, want) in new[] { ("{}", "Automatic"), ("{\"LowMemory\":\"Always\"}", "Always"), ("{\"LowMemory\":\"Off\"}", "Off"), ("{\"LowMemory\":\"nonsense\"}", "Automatic"), ("{\"LowMemory\":null}", "Automatic") })
        {
            var c = System.Text.Json.JsonSerializer.Deserialize<Config>(text)!;
            c.Upgrade();
            Is(c.LowMemory == want, $"settings {text}: {c.LowMemory}");
        }
    }

    /// <summary>With real memory: 200 MB that were used once and are needed no more.</summary>
    static unsafe void GivesBack()
    {
        const int MB = 200;
        IntPtr block = System.Runtime.InteropServices.Marshal.AllocHGlobal(MB << 20);
        new Span<byte>((void*)block, MB << 20).Fill(7);
        float before = LowMemory.Size();
        uint start = LowMemory.Priority(); // GitHub starts its programs with a low one, as Windows does with those that start with it
        LowMemory.SetPriority(5);
        var m = new LowMemory();
        m.Look("Always", 0, 0, 0);
        m.Apply(Environment.TickCount64);
        float after = before;
        for (int i = 0; i < 100 && after > before - MB * 0.9f; i++) { Thread.Sleep(50); after = LowMemory.Size(); }
        Is(after < before - MB * 0.9f, $"gives back what is not in use: {before:0} MB, then {after:0}");
        Is(LowMemory.Priority() == 2, $"Windows may take it first: priority {LowMemory.Priority()}");
        Is(new Span<byte>((void*)block, MB << 20).IndexOfAnyExcept((byte)7) < 0, "and nothing in it is lost");
        m.Look("Off", 0, 0, 0);
        m.Apply(Environment.TickCount64);
        Is(LowMemory.Priority() == 5, $"back to normal: {LowMemory.Priority()}");
        foreach (uint usual in new uint[] { 1, 2, 4 })
        {
            LowMemory.SetPriority(usual);
            m.Look("Always", 0, 0, 0);
            m.Apply(Environment.TickCount64);
            uint during = LowMemory.Priority();
            m.Look("Off", 0, 0, 0);
            m.Apply(Environment.TickCount64);
            Is(during == Math.Min(usual, 2) && LowMemory.Priority() == usual, $"started with {usual}: {during} while memory is short, then {LowMemory.Priority()}");
        }
        LowMemory.SetPriority(start);
        System.Runtime.InteropServices.Marshal.FreeHGlobal(block);
    }
}

sealed partial class NotchWindow
{
    public static void Low()
    {
        var Is = LowTestsMain.Is;
        var win = new NotchWindow(preview: true);
        _ = win.Handle;
        var (c, m) = (win._config, win._sensors);
        c.Summary = c.CheckUpdates = c.Intro = c.Optimizer = c.Record = c.Cockpit = c.FullscreenFix = false;
        c.Welcomed = c.Animate = c.Motion = c.Alerts = true;
        c.UseSpeed("Smooth");
        (c.LowMemory, m.RamTotalGB, m.RamUsedGB, m.CommitFreeGB) = ("Automatic", 16, 8, 20);
        string Numbers() => $"{c.Speed} {c.UpdateRate} {c.SensorSec} {c.AnimFps} {c.MotionFps} {c.CockpitFps} {c.CockpitGameRate} {c.Motion} {c.Animate}";
        string asked = Numbers();

        using var game = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "ping.exe"), "-n 300 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        double ts = 1000;
        try
        {
            win._session = new GameSession { Pid = game.Id, Name = "Game", Exe = "Game", Start = DateTime.Now, StartTick = Environment.TickCount64, Sure = true };
            win._frames.BeginSession(game.Id);
            FrontPid = game.Id;
            // Seconds of a game at 100 FPS with a slow frame each second; what was measured comes back.
            string Play(int seconds)
            {
                for (int t = 0; t < seconds * 4; t++)
                {
                    for (int f = 0; f < 25; f++) win._frames.Present(game.Id, ts += f == 0 && t % 4 == 0 ? 50 : 10, Environment.TickCount64, true);
                    win.TickCore();
                }
                return $"{win._stats.Current:0} FPS, average {win._stats.Average:0.0}, 1% {win._stats.Low1:0.0}, 0.1% {win._stats.Low01:0.0}, median {win._stats.MedianMs:0.0} ms";
            }

            string with = Play(30);
            Is(!win.Sparing && win.Moving && win.ReadingsRate == 4 && win.CockpitRate == 4 && win.SensorEvery == 1 && win.AnimRate == 60 && win.LyricsRate == 144, "with room everything is as chosen");
            win._alert = null;
            m.RamUsedGB = 15;
            string without = Play(30);
            Is(win.Sparing && !win.Moving && win.ReadingsRate == 2 && win.CockpitRate == 1 && win.SensorEvery == 2 && m.Every == 2 && win.AnimRate == 30 && win.LyricsRate == 30, "short of memory: nothing moves for show, less is read and drawn");
            Is(!win.Ambient, "the theme rests");
            Is(with == without, $"what is measured stays the same: {with} | {without}");
            Is(Numbers() == asked, "the settings are left alone: " + Numbers());
            Is(win._memoryTold > 0, "it was said");
            c.UpdateRate = 1;
            Is(win.ReadingsRate == 1, "less than that, when chosen, stays less");
            c.UpdateRate = 4;
            m.RamUsedGB = 8;
            Play(70);
            Is(!win.Sparing && win.Moving && m.Every == 1 && win.CockpitRate == 4, "room again: back to what was chosen");
            win._alert = null;
            long told = win._memoryTold;
            m.RamUsedGB = 15;
            Play(8);
            Is(win.Sparing && win._memoryTold == told, "a second time within the hour it says nothing");
            c.LowMemory = "Off";
            Play(2);
            Is(!win.Sparing && m.Every == 1, "switched off in Settings");
            c.LowMemory = "Always";
            m.RamUsedGB = 4;
            Play(2);
            Is(win.Sparing && win._memoryTold == told, "always on, without a word");
        }
        finally
        {
            FrontPid = 0;
            win._session = null;
            try { game.Kill(); } catch { }
        }
    }
}
