using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;

namespace NotchHUD;

/// <summary>What translating costs while a game runs: the notch and the Cockpit are fed with numbers that change every second.</summary>
static class WordCostMain
{
    [STAThread]
    internal static int Main(string[] a)
    {
        Config.ReadOnly = true;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        int seconds = a.Length > 0 ? int.Parse(a[0]) : 120, bad = 0;
        foreach (string code in new[] { "en", "tr", "de", "es" })
        {
            L.Use(code);
            var rnd = new Random(4);
            L.Searched = L.SearchTicks = 0;
            var w = Stopwatch.StartNew();
            Play(seconds, rnd);
            double ms = L.SearchTicks * 1000.0 / Stopwatch.Frequency;
            Console.WriteLine($"{code}: {L.Searched / (double)seconds,6:0.0} new texts a second, {ms / seconds,7:0.00} ms a second to translate them = {ms / seconds / 10:0.00} % of a core   (drawing and all {w.Elapsed.TotalMilliseconds / seconds:0.0} ms)");
            Open(code);
            if (code == "tr") Full();
            if (ms / seconds > 3) { Console.WriteLine($"FAIL {code}: translating takes too long"); bad++; }
        }
        L.Use("en");
        Console.WriteLine($"{4 - bad} passed, {bad} failed");
        return bad;
    }

    /// <summary>The Cockpit while a game runs. All numbers move the way they do in play.</summary>
    static void Play(int seconds, Random rnd)
    {
        using var view = new CockpitView();
        view.Setup(new Size(1920, 1080), "Aurora", true);
        using var bmp = new Bitmap(1920, 1080, PixelFormat.Format32bppPArgb);
        var d = CockpitPreview.Sample(true);
        view.Draw(bmp, d, true, true, 1);
        L.Searched = L.SearchTicks = 0;
        float Near(float v, float by) => v + (float)(rnd.NextDouble() - .5) * 2 * by;
        for (int i = 1; i <= seconds * 4; i++)
        {
            d.Fps = Near(84, 8);
            if (i % 4 == 0)
            {
                d.PlayedSec++; d.Avg = Near(81, 1); d.Low1 = Near(58, 3); d.Median = Near(11.9f, 1.5f); d.Jitter = Near(.07f, .02f);
                d.CpuLoad = Near(46, 20); d.GpuLoad = Near(95, 4); d.CpuTemp = Near(68, 4); d.GpuTemp = Near(77, 2); d.CpuPower = Near(88, 15); d.GpuPower = Near(118, 20); d.CpuClock = Near(5200, 100); d.GpuClock = Near(1200, 60);
                d.RamUsed = Near(17.4f, .3f); d.VramUsed = Near(3700, 150); d.Ping = Near(24, 5); d.Down = Near(14, 9); d.Up = Near(2, 1);
                d.Programs = d.Programs.Select(p => p with { Cpu = Math.Max(0, Near(p.Cpu, 1)), RamMB = Near(p.RamMB, 20) }).ToList();
            }
            view.Draw(bmp, d, false, i % 4 == 0, 2 + i / 4f);
        }
    }

    /// <summary>Opens the history with a thousand sessions, and translates their notes on its own.</summary>
    static void Open(string code)
    {
        var r = new Random(9);
        var all = Enumerable.Range(0, 1000).Select(k => WordsTestsMain.Record(r, k / 20, "racer", "Racer")).ToList();
        foreach (var x in all) (x.Kind, x.Note) = ("session", Advisor.Debrief(x, null));
        History.Remove(History.All().ToList());
        History.All().AddRange(all);
        var w = Stopwatch.StartNew();
        foreach (var x in all) L.T(x.Note);
        double notes = w.Elapsed.TotalMilliseconds;
        L.Use("en"); L.Use(code);
        w.Restart();
        using (var f = new HistoryForm { StartPosition = FormStartPosition.Manual, Location = new Point(-14000, -9000), ShowInTaskbar = false }) { f.Show(); Application.DoEvents(); w.Stop(); }
        Console.WriteLine($"    the notes of 1000 sessions take {notes:0} ms, the history opens in {w.ElapsedMilliseconds} ms");
    }

    /// <summary>Everything that goes through the whole history, with as many sessions as it keeps.</summary>
    static void Full()
    {
        var all = History.Snapshot();
        void Time(string what, Action act)
        {
            act();
            var w = Stopwatch.StartNew();
            for (int i = 0; i < 3; i++) act();
            Console.WriteLine($"      {what,-28} {w.Elapsed.TotalMilliseconds / 3,7:0.0} ms");
        }
        var rig = new Rig("NVIDIA GeForce RTX 3060", 8192, "Sample CPU", 16, 144, 2560, 1440);
        Time("a copy of the history", () => History.Snapshot());
        Time("learning", () => Learner.StudyNow(all));
        Time("what is known of a game", () => Learner.For("racer", "Racer"));
        Time("check before playing", () => Learner.Preflight("racer", "Racer"));
        Time("changes found", () => Changes.FoundIn(all));
        Time("upgrades", () => Upgrades.For(all, rig, _ => "Automatic"));
        Time("a week", () => Week.Of(all[^1].Start, all));
        Time("writing it to disk", () => System.Text.Json.JsonSerializer.Serialize(all));
        Time("report of a session", () => SessionReport.Explain(all[^1]));
    }
}
