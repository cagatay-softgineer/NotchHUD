using System.Diagnostics;
using System.Reflection;

namespace NotchHUD;
// A minute and a half of made-up play through the real session code, much faster than real time.
static class PlayTestMain
{
    static int ok, bad;
    public static void Is(bool c, string w)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            Console.WriteLine("FAIL " + w);
        }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = false;
        foreach (var f in Directory.GetFiles(Log.Folder, "*.json*"))
            File.Delete(f);
        if (Directory.Exists(Path.Combine(Log.Folder, "replays")))
            Directory.Delete(Path.Combine(Log.Folder, "replays"), true);
        NotchWindow.Play();
        Console.WriteLine($"{ok} passed, {bad} failed");
        Environment.Exit(bad);
        return bad;
    }
}

sealed partial class NotchWindow
{
    public static void Play()
    {
        var Is = (Action<bool, string>)PlayTestMain.Is;
        var win = new NotchWindow(preview: true);
        _ = win.Handle;
        var c = win._config;
        c.Summary = false;
        c.CheckUpdates = false;
        c.Intro = false;
        c.Optimizer = false;
        c.GameModeOn = true;
        c.Mode = new ModeSet
        {
            Theme = "Matrix"
        };
        var game = Process.Start(new ProcessStartInfo("ping", "-n 60 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            var m = win._sensors;
            m.CpuTemp = 60;
            m.GpuTemp = 65;
            m.GpuLoad = 97;
            m.CpuLoad = 40;
            m.CpuMaxThread = 70;
            m.VramTotalMB = 4096;
            m.VramUsedMB = 3000;
            m.RamTotalGB = 32;
            m.RamUsedGB = 15;
            win.StartSession(game.Id, IntPtr.Zero, casual: false);
            var s = win._session!;
            Is(win._box.Tape != null, "recording begins");
            Is(win._modeTheme == "Matrix", "game mode's theme");
            double ts = 1000;
            var rnd = new Random(2);
            int second = 0;
            for (; second < 95; second++)
            {
                for (int f = 0; f < 100; f++)
                {
                    bool hitch = second % 9 == 5 && f == 50;
                    ts += hitch ? 95 : 9.5 + rnd.NextDouble();
                    win._frames.Present(game.Id, ts, Environment.TickCount64, true);
                }

                win._frames.TryGet(game.Id, win._scratch, true, out win._stats);
                s.LastHist = win._frames.GetSession(game.Id);
                if (second == 40)
                    foreach (var p in Process.GetProcessesByName("nothing"))
                        p.Dispose();
                win._advisor.Update(win._stats, m, 60_000 + second * 1000, s.LastHist);
                s.Acc.Add(m, "GPU-BOUND");
                // The recorder skips a second while it is still at work on the last one, which here comes at once.
                Thread.Sleep(1);
                int had = win._box.Tape!.Count;
                win.Tape(s, s.StartTick + second * 1000);
                for (int w = 0; w < 200 && win._box.Tape!.Count <= had; w++)
                    Thread.Sleep(2);
            }

            Is(win._box.Tape!.Count >= 90, "a row for each second: " + win._box.Tape.Count);
            var live = win._box.Copy()!;
            Is(live.Count >= 90 && Replay.Moments(live).Count is >= 8 and <= 12, "stutters found while it runs: " + Replay.Moments(live).Count);
            Is(Replay.Moments(live).All(x => x.Worst is> 80 and < 120), "their length: " + string.Join(",", Replay.Moments(live).Select(x => x.Worst)));
            var start = s.Start;
            win.EndSession();
            Is(win._modeTheme == "", "game mode over");
            for (int w = 0; w < 300 && !Recording.Has(start); w++)
                Thread.Sleep(10);
            Is(Recording.Has(start), "recording on disk");
            var rec = History.All().LastOrDefault();
            Is(rec != null && Math.Abs((rec.Start - start).TotalSeconds) < .001 && Recording.Has(rec.Start), "found from its session");
            var back = Recording.Load(rec!.Start)!;
            Is(back.Count >= 90 && Math.Abs(Replay.Moments(back).Sum(x => x.Stutters) - rec.Stutters) <= 1, $"same stutters in both: {Replay.Moments(back).Sum(x => x.Stutters)} and {rec.Stutters}");
            Console.WriteLine(Replay.Summary(back, Replay.Moments(back)));
            // too short a session leaves nothing behind
            win.StartSession(game.Id, IntPtr.Zero, casual: false);
            var st2 = win._session!.Start;
            win.EndSession();
            Thread.Sleep(200);
            Is(!Recording.Has(st2) && History.All().Count == 1, "a short visit is not kept");
            c.Record = false;
            win.StartSession(game.Id, IntPtr.Zero, false);
            Is(win._box.Tape == null, "recording switched off");
            win.EndSession();
            c.Record = true;
            // every new window opens from the menu code
            foreach (var open in new (string n, Action a)[]
            {
                ("replay", () => win.OpenReplay()),
                ("upgrade", win.OpenUpgrade),
                ("week", () => win.OpenWeek()),
                ("benchmark", win.OpenBench),
                ("games", win.OpenGames),
                ("changes", win.OpenChanges)
            }

            )
                foreach (string lang in new[]
                {
                    "tr",
                    "en"
                }

                )
                {
                    L.Use(lang);
                    int n0 = Application.OpenForms.Count;
                    try
                    {
                        open.a();
                        var f = Application.OpenForms[Application.OpenForms.Count - 1]!;
                        f.Location = new Point(-4000, -4000);
                        Application.DoEvents();
                        Is(Application.OpenForms.Count > n0, open.n + " opens");
                        f.Close();
                        Application.DoEvents();
                    }
                    catch (Exception ex)
                    {
                        Is(false, open.n + " " + lang + ": " + ex);
                    }
                }

            L.Use("en");
            // the menu in another language, and back
            win.BuildMenu();
            string t1 = win._tray.ContextMenuStrip!.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().First().Text!;
            c.Language = "tr";
            L.Use("tr");
            win.Changed();
            string t2 = win._tray.ContextMenuStrip!.Items.OfType<System.Windows.Forms.ToolStripMenuItem>().First().Text!;
            Is(t1.StartsWith("Show notch") && t2.StartsWith("Çentiği"), "menu: " + t1 + " / " + t2);
            var seen = win._tray.ContextMenuStrip.Items.Cast<ToolStripItem>().Where(i => i is not ToolStripSeparator).Select(i => i.Text).ToList();
            Console.WriteLine("menu: " + string.Join(" | ", seen));
            L.Use("en");
            c.Language = "";
            win.Changed();
        }
        finally
        {
            try
            {
                game.Kill();
            }
            catch
            {
            }
        }

        win._tray.Visible = false;
        win.Dispose();
    }
}
