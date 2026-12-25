using System.Diagnostics;
using System.Text.Json;

namespace NotchHUD;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // Developer aid: render every theme to PNG files and exit (no sensors, no overlay).
        if (args.Length >= 2 && args[0] == "--preview")
        {
            ApplicationConfiguration.Initialize();
            Config.ReadOnly = true;
            NotchWindow.RenderPreviews(args[1]);
            return;
        }

        // Sanity check without the overlay: NotchHUD.exe --sanity <report.html|report.txt> [--offline]
        if (args.Length >= 2 && args[0] == "--sanity")
        {
            ApplicationConfiguration.Initialize();
            var report = SanityCheck.Run(null, online: !args.Contains("--offline"), null);
            string path = Path.GetFullPath(args[1]);
            File.WriteAllText(path, path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? report.ToText() : report.ToHtml(),
                new System.Text.UTF8Encoding(false));
            return;
        }

        using var mutex = new Mutex(false, "NotchHUD.SingleInstance");
        bool owned;
        try { owned = mutex.WaitOne(3000); } catch (AbandonedMutexException) { owned = true; }
        if (!owned) return;

        Log.Start();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Unhandled: " + e.ExceptionObject);
        Application.ThreadException += (_, e) => Log.Write("UI exception: " + e.Exception);

        // Never compete with the game for CPU time.
        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }

        ApplicationConfiguration.Initialize();
        Application.Run(new NotchWindow());
    }
}

static class Log
{
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NotchHUD");
    static readonly string File = Path.Combine(Dir, "log.txt");
    static readonly object Gate = new();

    public static string Folder => Dir;

    public static void Start()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            KeepOld(); // what led to a crash or restart is in the previous run's log
            System.IO.File.WriteAllText(File, $"{DateTime.Now:u} NotchHUD started{Environment.NewLine}");
        }
        catch { }
    }

    public static void Write(string line)
    {
        try
        {
            lock (Gate)
            {
                string text = $"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}";
                System.IO.File.AppendAllText(File, text);
                if ((_written += text.Length) > MaxChars) { _written = 0; KeepOld(); }
            }
        }
        catch { }
    }

    const long MaxChars = 2_000_000;
    static long _written;

    static void KeepOld()
    {
        if (System.IO.File.Exists(File)) System.IO.File.Move(File, Path.Combine(Dir, "log.old.txt"), overwrite: true);
    }
}

/// <summary>Saves and loads files so that a crash or power cut half-way through a save never loses them.</summary>
static class SafeFile
{
    /// <summary>Writes a new file next to the old one, then swaps them. The old one stays as ".bak".</summary>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write))
        {
            f.Write(System.Text.Encoding.UTF8.GetBytes(text));
            f.Flush(flushToDisk: true);
        }
        if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", ignoreMetadataErrors: true);
        else File.Move(tmp, path);
    }

    /// <summary>Reads JSON; if the file is damaged, keeps it as ".damaged" and falls back to the ".bak" copy.</summary>
    public static T? Read<T>(string path) where T : class
    {
        foreach (string p in new[] { path, path + ".bak" })
        {
            if (!File.Exists(p)) continue;
            string text;
            try { text = File.ReadAllText(p); }
            catch (Exception ex) { Log.Write($"cannot read {Path.GetFileName(p)}: {ex.Message}"); continue; }
            try { if (JsonSerializer.Deserialize<T>(text) is { } value) return value; }
            catch (JsonException ex)
            {
                Log.Write($"{Path.GetFileName(p)} is damaged: {ex.Message}");
                if (!Config.ReadOnly) try { File.Copy(p, path + ".damaged", overwrite: true); } catch { }
            }
        }
        return null;
    }
}

sealed class Config
{
    public string Position { get; set; } = "Center"; // Left, Center, Right
    public double Scale { get; set; } = 1.0;
    public int Opacity { get; set; } = 94;           // background opacity, percent
    public string Accent { get; set; } = "Ice";
    public bool ShowGraph { get; set; } = true;
    public bool Alerts { get; set; } = true;
    public bool Intro { get; set; } = true;
    public bool Summary { get; set; } = true;
    public bool Optimizer { get; set; } = true;      // game priority up, background apps in efficiency mode
    public bool Animate { get; set; } = true;        // boot animation and counting numbers
    public bool Motion { get; set; } = true;         // living theme effects: aurora, shimmer, scanlines, stars
    public bool Voice { get; set; } = false;         // speak alerts
    public bool NowPlaying { get; set; } = true;     // show the Spotify track
    public bool HealthWatch { get; set; } = true;    // alert on throttling and failing hardware, in and out of games
    public bool NetWatch { get; set; } = true;       // alert on lag spikes and packet loss, and say whether it is the router or the internet
    public bool Wide { get; set; } = false;          // full-width detail bar across the top of the screen
    public bool FullscreenFix { get; set; } = true;  // keep the notch visible over OpenGL/Vulkan exclusive fullscreen (Minecraft)
    public bool AlwaysOn { get; set; } = false;      // measure FPS for any app drawing frames, not just games
    public bool CheckUpdates { get; set; } = true;   // look for a newer release on GitHub every few hours
    public bool Learn { get; set; } = true;          // use earlier sessions: normal FPS range per game, fewer false alarms
    public bool EventWatch { get; set; } = true;    // alert on important Windows errors (WHEA, blue screens, disk, driver, crashes)

    // Placement
    public int OffsetX { get; set; }                 // nudge left or right from the chosen position, in pixels
    public string Monitor { get; set; } = "";        // device name of the screen to show on; empty = primary

    // Layout and profiles
    public LayoutSet Layout { get; set; } = null!;   // metrics and their order on each surface (of the profile in use)
    public List<Profile> Profiles { get; set; } = new();
    public string ActiveProfile { get; set; } = "Default";
    public List<GameProfile> GameProfiles { get; set; } = new();

    // Thresholds for colouring readings
    public int CpuWarn { get; set; } = 75;
    public int CpuHot { get; set; } = 88;
    public int GpuWarn { get; set; } = 75;
    public int GpuHot { get; set; } = 85;
    public int PingWarn { get; set; } = 60;
    public int PingHot { get; set; } = 120;

    public int AlertTime { get; set; } = 100;        // how long alerts stay up, percent of normal
    public int MotionFps { get; set; } = 20;         // redraw rate of living themes once the notch has settled
    public Dictionary<string, string> Hotkeys { get; set; } = new(); // command id -> keys, only the ones changed; "" = none

    // Parts seen at the last start, to notice a new processor or graphics card.
    public string LastCpu { get; set; } = "";
    public string LastGpu { get; set; } = "";

    static string FilePath => Path.Combine(Log.Folder, "config.json");

    public static Config Load()
    {
        var c = SafeFile.Read<Config>(FilePath) ?? new Config();
        c.Upgrade();
        return c;
    }

    /// <summary>Fills in layouts and profiles for configs saved by older versions, and repairs bad values.</summary>
    internal void Upgrade()
    {
        if (Layout == null)
        {
            Layout = new LayoutSet();
            if (!ShowGraph)
                foreach (var slot in Layout.Game.Concat(Layout.WideGame).Where(x => x.Id == "graph")) slot.On = false;
            if (!NowPlaying)
                foreach (var slot in Layout.Idle.Where(x => x.Id == "music")) slot.On = false;
        }
        Layout = Layout.Normalized();
        Hotkeys ??= new();
        Profiles.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Name));
        foreach (var p in Profiles) p.Layout = (p.Layout ?? new LayoutSet()).Normalized();
        if (Profiles.Count == 0) Profiles.Add(Profile.From(this, "Default"));
        if (FindProfile(ActiveProfile) == null) ActiveProfile = Profiles[0].Name;
        GameProfiles.RemoveAll(g => g == null || g.Key.Length == 0 || FindProfile(g.Profile) == null);
        AlertTime = Math.Clamp(AlertTime, 50, 300);
        MotionFps = Math.Clamp(MotionFps, 5, 60);
    }

    public Profile? FindProfile(string name) =>
        Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Set by the preview tool so it never writes the real config.</summary>
    public static bool ReadOnly;

    bool _unsaved;

    /// <summary>
    /// Marks the settings as changed. <see cref="Flush"/> writes them within a
    /// second, so dragging a slider saves once instead of at every step.
    /// </summary>
    public void Save() => _unsaved = true;

    public void Flush()
    {
        if (!_unsaved || ReadOnly) return;
        _unsaved = false;
        try { SafeFile.Write(FilePath, JsonSerializer.Serialize(this)); }
        catch (Exception ex) { Log.Write("Settings save failed: " + ex.Message); }
    }
}

/// <summary>Start-with-Windows through a scheduled task, so it launches elevated without a prompt.</summary>
static class Autostart
{
    const string TaskName = "NotchHUD";

    public static bool IsEnabled() => Run($"/Query /TN \"{TaskName}\"") == 0;

    public static void Set(bool on)
    {
        if (on)
            Run($"/Create /TN \"{TaskName}\" /TR \"\\\"{Environment.ProcessPath}\\\"\" /SC ONLOGON /RL HIGHEST /F");
        else
            Run($"/Delete /TN \"{TaskName}\" /F");
    }

    static int Run(string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
            });
            if (p == null) return -1;
            p.WaitForExit(5000);
            return p.ExitCode;
        }
        catch { return -1; }
    }
}
