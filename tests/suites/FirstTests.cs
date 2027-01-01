using System.Diagnostics;

namespace NotchHUD;
// Games come first: who is measured when apps and games take turns in front. Real processes, made-up frames, no waiting.
static class FirstTestsMain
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
        NotchWindow.First();
        Console.WriteLine($"{ok} passed, {bad} failed");
        Environment.Exit(bad);
        return bad;
    }
}

sealed partial class NotchWindow
{
    public static void First()
    {
        var Is = FirstTestsMain.Is;
        var win = new NotchWindow(preview: true);
        _ = win.Handle;
        var c = win._config;
        c.Summary = c.CheckUpdates = c.Intro = c.Optimizer = c.Alerts = c.Record = c.Cockpit = false;
        c.Apps = c.AppBrowsers = c.FullscreenFix = true;
        c.Welcomed = true;

        var running = new List<Process>();
        Process Run(string folder, string name)
        {
            string dir = Path.Combine(Log.Folder, folder), exe = Path.Combine(dir, name + ".exe");
            Directory.CreateDirectory(dir);
            File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), exe, true);
            var p = Process.Start(new ProcessStartInfo(exe, "-n 300 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!;
            running.Add(p);
            // In its first millisecond a process may show ntdll.dll of Windows as its own file. A real one has a window by the time it is looked at.
            for (int i = 0; i < 200; i++)
            {
                try { if (exe.Equals(p.MainModule?.FileName, StringComparison.OrdinalIgnoreCase)) break; } catch { }
                Thread.Sleep(10);
            }
            return p;
        }
        Form Window(Rectangle r)
        {
            var f = new Form { FormBorderStyle = FormBorderStyle.None, StartPosition = FormStartPosition.Manual, Bounds = r };
            _ = f.Handle; // never shown
            return f;
        }
        var screen = Screen.PrimaryScreen!.Bounds;
        using var small = Window(new Rectangle(screen.X + 20, screen.Y + 20, 400, 300));
        using var maximised = Window(new Rectangle(screen.X, screen.Y, screen.Width, screen.Height * 95 / 100)); // the taskbar stays free
        using var full = Window(screen);

        double ts = 1000;
        void Play(Process p, Form wnd, int fps, double seconds = 3, bool runtime = true)
        {
            (Front, FrontPid) = (wnd.Handle, p.Id);
            for (int tick = 0; tick < seconds * 4; tick++)
            {
                for (int f = 0; f < fps / 4; f++) win._frames.Present(p.Id, ts += 1000.0 / fps, Environment.TickCount64, runtime);
                if (fps < 4) ts += 250;
                win.TickCore();
            }
        }
        bool Game(Process p) => win._session is { Casual: false } s && s.Pid == p.Id;
        bool App(Process p) => win._session is { Casual: true } s && s.Pid == p.Id;
        string Now() => win._session is { } s ? $"{s.Exe}{(s.Casual ? " as an app" : " as a game")}" : "nothing";
        void Empty() { if (win._session != null) win.EndSession(); }

        try
        {
            var chrome = Run("apps", "chrome");
            var editor = Run("apps", "SomeEditor");
            var game = Run(@"Games\Foggy Town", "Foggy-Win64-Shipping");
            var other = Run(@"Games\Other", "Other");
            var crash = Run(@"Games\Foggy Town\Engine", "CrashReportClient");
            var listed = Run("elsewhere", "eldenring");
            var unlisted = Run("elsewhere", "Homemade");

            foreach (bool always in new[] { false, true })
            {
                string how = always ? " (always on)" : "";
                c.AlwaysOn = always;
                Empty();
                Play(chrome, maximised, 60);
                Is(App(chrome), "an app is measured while nothing else is there" + how + ": " + Now());
                Play(game, full, 60);
                Is(Game(game), "a game takes over from the app opened before it" + how + ": " + Now());
                var s = win._session;
                Play(chrome, maximised, 60);
                Is(win._session == s, "a known app in front leaves the game its place" + how + ": " + Now());
                Play(editor, small, 60);
                Is(win._session == s, "so does an unknown one" + how + ": " + Now());
                Play(editor, maximised, 60);
                Is(win._session == s, "and one that is maximised" + how + ": " + Now());
                Play(crash, small, 60);
                Is(win._session == s, "the crash reporter in the game's folder is no game" + how + ": " + Now());
                Play(game, full, 60);
                Is(win._session == s && win._inGame, "back in the game it is the same session" + how + ": " + Now());
                Play(other, small, 60);
                Is(Game(other), "another game takes over" + how + ": " + Now());

                Empty();
                Play(crash, small, 60);
                Is(!Game(crash), "the crash reporter on its own" + how + ": " + Now());
                Empty();
                Play(listed, small, 60);
                Is(Game(listed), "a game from the list, in a window outside the usual folders" + how + ": " + Now());
                Empty();
                Play(unlisted, full, 60);
                Is(Game(unlisted), "an unknown program that covers the screen" + how + ": " + Now());
                Play(chrome, maximised, 60);
                Is(Game(unlisted), "and it keeps its place too" + how + ": " + Now());
            }

            // Always on: what loads slowly is taken for an app at first.
            Empty();
            Play(game, full, 10);
            Is(App(game), "a slow loading screen: " + Now());
            Play(game, full, 60);
            Is(Game(game), "becomes a game once it runs: " + Now());
            Empty();
            Play(unlisted, full, 10);
            Play(unlisted, full, 60);
            Is(Game(unlisted), "also an unknown one that covers the screen: " + Now());
            Empty();
            Play(editor, maximised, 10);
            Play(editor, maximised, 60);
            Is(App(editor), "a maximised editor stays an app: " + Now());

            // The window of a browser is left as it is; that of an OpenGL or Vulkan game gets its extra row.
            c.AlwaysOn = false;
            Empty();
            Play(chrome, full, 60, 8, runtime: false);
            Is(App(chrome) && full.Height == screen.Height, $"a browser in full screen keeps its size: {full.Height}, {Now()}");
            using var full2 = Window(screen);
            var vulkan = Run(@"Games\Vulkan", "Vulkan");
            Play(vulkan, full2, 60, 8, runtime: false);
            Is(Game(vulkan) && full2.Height == screen.Height + 1, $"a Vulkan game gets one row more: {full2.Height}, {Now()}");

            // Music players draw as fast as a game and are often maximised.
            Track Song(string app) => new("A song", "Somebody", app, true, 200, 10, DateTime.Now);
            var spotifast = Run("apps", "spotifast");
            var player = Run("apps", "HomePlayer");
            var web = Run("apps", "WebGame");
            var radio = Run(@"Games\Radio Town", "RadioTown");
            foreach (bool always in new[] { false, true })
            {
                string how = always ? " (always on)" : "";
                c.AlwaysOn = always;
                win._media.Now = Track.None;
                Empty();
                Play(spotifast, maximised, 60);
                Is(!Game(spotifast) && App(spotifast) == always, "a music player known by name is no game" + how + ": " + Now());
                Play(spotifast, full, 60);
                Is(!Game(spotifast), "not in full screen either" + how + ": " + Now());
                Empty();
                win._media.Now = Song("HomePlayer");
                Play(player, maximised, 60);
                Is(!Game(player) && App(player) == always, "nor is one without a known name while it plays" + how + ": " + Now());
                win._media.Now = Song("Chrome");
                Play(player, maximised, 60);
                Is(!Game(player), "nor once a browser plays instead" + how + ": " + Now());
                Empty();
                Play(unlisted, maximised, 60);
                Is(Game(unlisted), "another maximised program still counts while music plays elsewhere" + how + ": " + Now());
                win._media.Now = Song("WebGame");
                Play(web, full, 60);
                Is(Game(web), "a game with music that covers the screen stays a game" + how + ": " + Now());
                win._media.Now = Song("RadioTown");
                Play(radio, maximised, 60);
                Is(Game(radio), "so does one from a game's folder" + how + ": " + Now());
                Play(spotifast, maximised, 60);
                Is(Game(radio), "and a music player leaves it its place" + how + ": " + Now());
            }

            // A player that plays nothing yet is taken for a game, until it plays. That leaves nothing in the history.
            c.AlwaysOn = false;
            Empty();
            win._media.Now = Track.None;
            var late = Run("apps", "LatePlayer");
            int sessions = History.Snapshot().Count;
            Play(late, maximised, 60, 70);
            Is(Game(late), "before the first song it looks like a game: " + Now());
            win._media.Now = Song("LatePlayer");
            Play(late, maximised, 60);
            Is(win._session == null, "with the first song it is none any more: " + Now());
            Is(History.Snapshot().Count == sessions, $"no session in the history: {History.Snapshot().Count - sessions}");
            win._media.Now = Track.None;

            // The game closes: the app may have the place again.
            vulkan.Kill();
            vulkan.WaitForExit();
            Play(chrome, maximised, 60);
            Is(App(chrome), "the game closed, the app is measured again: " + Now());
            Empty();
        }
        finally
        {
            (Front, FrontPid) = (0, 0);
            foreach (var p in running) { try { p.Kill(); } catch { } p.Dispose(); }
        }
    }
}
