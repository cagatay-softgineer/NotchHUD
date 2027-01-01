using System.Diagnostics;
using System.Text.Json;

namespace NotchHUD;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        // Developer aid: render every theme to PNG files and exit (no sensors, no overlay). --preview <folder> [language]
        if (args.Length >= 2 && args[0] == "--preview")
        {
            ApplicationConfiguration.Initialize();
            // End with an error, not with a dialog somebody has to close. Before the colours: setting those can already make a window.
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetColorMode(SystemColorMode.Dark);
            Config.ReadOnly = true;
            L.Use(args.Length > 2 ? args[2] : "en");
            NotchWindow.RenderPreviews(args[1]);
            return;
        }

        // Pictures and theme names for the installer: NotchHUD.exe --setup-art <folder> <icon.png>
        if (args.Length >= 3 && args[0] == "--setup-art")
        {
            ApplicationConfiguration.Initialize();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            Application.SetColorMode(SystemColorMode.Dark);
            Config.ReadOnly = true;
            L.Use("en");
            NotchWindow.RenderSetupArt(args[1], args[2]);
            return;
        }

        // Sanity check without the overlay: NotchHUD.exe --sanity <report.html|report.txt> [--offline]
        if (args.Length >= 2 && args[0] == "--sanity")
        {
            ApplicationConfiguration.Initialize();
            Application.SetColorMode(SystemColorMode.Dark);
            var report = SanityCheck.Run(null, online: !args.Contains("--offline"), null);
            string path = Path.GetFullPath(args[1]);
            File.WriteAllText(path, path.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? report.ToText() : report.ToHtml(),
                new System.Text.UTF8Encoding(false));
            return;
        }

        // The guide as a document: NotchHUD.exe --guide docs/TROUBLESHOOTING.md
        if (args.Length >= 2 && args[0] == "--guide")
        {
            File.WriteAllText(args[1], Guide.ToMarkdown(), new System.Text.UTF8Encoding(false));
            return;
        }

        using var mutex = new Mutex(false, "NotchHUD.SingleInstance");
        bool owned;
        try { owned = mutex.WaitOne(3000); } catch (AbandonedMutexException) { owned = true; }
        if (!owned)
        {
            // Started a second time, most likely because the notch is not in sight: have the first one show itself.
            try { File.WriteAllText(Path.Combine(Log.Folder, "command.txt"), "here"); } catch { }
            return;
        }

        Log.Start();
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Unhandled: " + e.ExceptionObject);
        Application.ThreadException += (_, e) => OwnError("UI exception", e.Exception);

        // Never compete with the game for CPU time.
        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }

        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        Application.Run(new NotchWindow());
    }

    /// <summary>A mistake in NotchHUD that it survived.</summary>
    internal static void OwnError(string where, Exception ex)
    {
        Log.Write($"{where}: {ex}");
        Problems.Happened("own-crash", $"NotchHUD met an error and carried on ({ex.GetType().Name})", 1);
    }
}

static class Log
{
#if TESTS
    static readonly string Dir = TestRunner.Folder;
#else
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NotchHUD");
#endif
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
        // What could not be read at the start may be whole: it is put aside, never written over.
        bool aside;
        lock (Unread) aside = Unread.Contains(path);
        if (aside)
        {
            if (File.Exists(path)) File.Move(path, $"{path}.unread-{DateTime.Now:yyyyMMdd-HHmmss}");
            lock (Unread) Unread.Remove(path);
        }
        string tmp = path + ".tmp";
        using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write))
        {
            f.Write(System.Text.Encoding.UTF8.GetBytes(text));
            f.Flush(flushToDisk: true);
        }
        if (File.Exists(path)) File.Replace(tmp, path, path + ".bak", ignoreMetadataErrors: true);
        else File.Move(tmp, path);
    }

    static readonly HashSet<string> Unread = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Reads JSON; if the file is damaged, keeps it as ".damaged" and falls back to the ".bak" copy.</summary>
    public static T? Read<T>(string path) where T : class
    {
        string name = Path.GetFileName(path), trouble = "", why = "";
        foreach (string p in new[] { path, path + ".bak" })
        {
            if (!File.Exists(p)) continue;
            string? text = null;
            // A virus scanner or a backup can hold a file for a moment.
            for (int i = 0; text == null; i++)
            {
                try { text = File.ReadAllText(p); }
                catch (IOException) when (i < 5) { Thread.Sleep(100); }
                catch (Exception ex)
                {
                    Log.Write($"cannot read {Path.GetFileName(p)}: {ex.Message}");
                    (trouble, why) = ("could not be read", Explain.File(ex).Why + " It was put aside, not deleted.");
                    if (p == path) lock (Unread) Unread.Add(path);
                    break;
                }
            }
            if (text == null) continue;
            string bad = "";
            try
            {
                if (JsonSerializer.Deserialize<T>(text) is { } value)
                {
                    if (trouble.Length > 0) Tell("the copy from the save before is in use");
                    return value;
                }
                bad = "it holds nothing";
            }
            catch (JsonException ex) { bad = ex.Message; }
            Log.Write($"{Path.GetFileName(p)} is damaged: {bad}");
            if (trouble.Length == 0) trouble = "was damaged";
            if (!Config.ReadOnly) try { File.Copy(p, p + ".damaged", overwrite: true); } catch { }
        }
        if (trouble.Length > 0) Tell(name == "config.json" ? "the settings start from the defaults" : "it starts empty");
        return null;

        void Tell(string result) => Problems.Happened("own-damaged", $"{name} {trouble}: {result}", result.StartsWith("the copy") ? 1 : 2, why, same: name);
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
    public bool Lyrics { get; set; } = false;        // three lines of timed lyrics in the Cockpit, from lrclib.net (sends the song's title and artist there)
    public bool HealthWatch { get; set; } = true;    // alert on throttling and failing hardware, in and out of games
    public bool NetWatch { get; set; } = true;       // alert on lag spikes and packet loss, and say whether it is the router or the internet
    public bool Wide { get; set; } = false;          // full-width detail bar across the top of the screen
    public bool FullscreenFix { get; set; } = true;  // keep the notch visible over OpenGL/Vulkan exclusive fullscreen (Minecraft)
    public bool AlwaysOn { get; set; } = false;      // measure FPS for any app drawing frames, not just games
    public bool Apps { get; set; } = true;           // recognise apps such as Blender and OBS Studio, and show what matters for them
    public bool AppBrowsers { get; set; } = true;    // browsers, video players and calls count as such apps too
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

    // How hard NotchHUD itself works. FPS is measured the same whatever is chosen here.
    public string Speed { get; set; } = "Balanced";  // Light, Balanced, Smooth, or Custom when the numbers below are set one by one
    public int UpdateRate { get; set; } = 4;         // the notch drawn with new readings 1, 2 or 4 times a second
    public int SensorSec { get; set; } = 1;          // temperatures, clocks and loads read every 1, 2 or 5 seconds
    public int AnimFps { get; set; } = 60;           // top frame rate of the notch opening, closing and counting
    public int CockpitFps { get; set; } = 60;        // top frame rate of the Cockpit's moving lyrics, in a game too; at most the screen's
    public string LyricWord { get; set; } = "Inflate"; // how the word sung now moves on the Cockpit's main card: Inflate or Grow
    public string CockpitBeat { get; set; } = "Lively"; // the Cockpit moving with the music: Lively, Soft or Off
    public Dictionary<string, int> MusicDelay { get; set; } = new(); // output device's name -> ms the flashes wait, for Bluetooth and the like

    /// <summary>How long the flashes wait for this output: its own setting, or a start for Bluetooth, which plays late.</summary>
    public int MusicDelayFor(string device, bool bluetooth) => device.Length > 0 && MusicDelay.TryGetValue(device, out int ms) ? ms : bluetooth ? BluetoothStart : 0;
    public const int BluetoothStart = 200;
    public string LowMemory { get; set; } = "Automatic"; // NotchHUD makes itself smaller: Automatic (while the PC is short of memory), Always or Off
    public int CockpitGameRate { get; set; } = 4;    // the Cockpit drawn with new readings 1, 2 or 4 times a second while a game runs

    /// <summary>The choices of the Performance page, each a whole set of the numbers above.</summary>
    public static readonly (string Name, int Update, int Sensor, int Anim, int Motion, int Cockpit, int Game)[] Speeds =
    {
        ("Light", 2, 2, 30, 10, 30, 1),
        ("Balanced", 4, 1, 60, 20, 60, 4),
        ("Smooth", 4, 1, 60, 40, 144, 4),
    };

    /// <summary>Sets every number to those of a choice; "Custom" leaves them.</summary>
    public void UseSpeed(string name)
    {
        var s = Speeds.FirstOrDefault(x => x.Name == name);
        if (s.Name == null) { Speed = "Custom"; return; }
        (Speed, UpdateRate, SensorSec, AnimFps, MotionFps, CockpitFps, CockpitGameRate) = (s.Name, s.Update, s.Sensor, s.Anim, s.Motion, s.Cockpit, s.Game);
    }

    /// <summary>The choice the numbers now make up, or "Custom".</summary>
    public string SpeedOf() =>
        Speeds.FirstOrDefault(x => (x.Update, x.Sensor, x.Anim, x.Motion, x.Cockpit, x.Game) == (UpdateRate, SensorSec, AnimFps, MotionFps, CockpitFps, CockpitGameRate)).Name ?? "Custom";
    public Dictionary<string, string> Hotkeys { get; set; } = new(); // command id -> keys, only the ones changed; "" = none

    // Parts seen at the last start, to notice a new processor or graphics card.
    public bool Welcomed { get; set; }               // has been told once where everything is
    public string LastCpu { get; set; } = "";
    public string LastGpu { get; set; } = "";

    // The Cockpit and the advice on game settings
    public bool Cockpit { get; set; }                // the second screen filled with details
    public string CockpitScreen { get; set; } = "";  // device name; empty = the first screen that is not the main one
    public string CockpitTheme { get; set; } = "";   // empty = the theme of the notch
    public bool Record { get; set; } = true;         // keep each session second by second, for the stutter replay
    public string Goal { get; set; } = "Automatic";  // Automatic, Looks, Balanced or FPS
    public Dictionary<string, string> GameGoals { get; set; } = new(); // game -> its own goal

    public Dictionary<string, string> CockpitPlans { get; set; } = new(); // kind of screen, or kind|game -> the player's own arrangement

    // Connections: other programs on this PC, and a Twitch chat. Keys are kept readable for this Windows user only.
    public bool TeamSpeak { get; set; }
    public string TeamSpeakKey { get; set; } = "";
    public bool Discord { get; set; }
    public string DiscordId { get; set; } = "";
    public string DiscordSecret { get; set; } = "";
    public string DiscordToken { get; set; } = "";
    public bool Obs { get; set; }
    public int ObsPort { get; set; } = 4455;
    public string ObsPassword { get; set; } = "";
    public string Twitch { get; set; } = "";         // channel whose chat is shown
    public bool Phone { get; set; }                  // the Cockpit for phones and tablets on the home network
    public int PhonePort { get; set; } = 8787;
    public string PhoneKey { get; set; } = "";       // part of the address, so only who has it gets in

    // Comparing with others
    public string CommunityUrl { get; set; } = "";   // "" = the address in the game list
    public bool ShareGames { get; set; } = true;     // average FPS of known games along with the benchmark, when the button is pressed
    public bool ShareList { get; set; } = true;      // whether the website may show this PC in its list, sent with the results
    public string ShareId { get; set; } = "";        // random number the results are kept under; needed to delete them

    // Reports for the developer: only after a yes to the question, which is asked once
    public bool Improve { get; set; }
    public bool ImproveAsked { get; set; }
    public bool ImproveNames { get; set; }           // also name games and apps NotchHUD does not know, when a store or a publisher named them
    public string ImproveId { get; set; } = "";      // random number the reports are kept under, not the one of shared results
    public DateTime ImproveSent { get; set; }
    public string ImproveMark { get; set; } = "";    // what the last one said, so that the same is not sent again

    // Automatic game mode, the weekly report and the language
    public bool GameModeOn { get; set; }
    public ModeSet Mode { get; set; } = new();       // for every game
    public Dictionary<string, ModeSet> GameModes { get; set; } = new(); // game -> its own
    public bool WeekReport { get; set; } = true;     // a pop-up on the first day of a new week
    public string WeekTold { get; set; } = "";       // the Monday it was last shown for
    public string Language { get; set; } = "";       // "" = the language of Windows

    public Dictionary<string, DateTime> Told { get; set; } = new(); // problems of NotchHUD itself -> when they last popped up

    static string FilePath => Path.Combine(Log.Folder, "config.json");

    public static Config Load()
    {
        var c = SafeFile.Read<Config>(FilePath) ?? new Config();
        if (!ReadOnly && c.FromSetup(SetupPath)) c.Save();
        c.Upgrade();
        return c;
    }

    /// <summary>What was chosen in the installer. It is written there and read once, at the next start.</summary>
    static string SetupPath => Path.Combine(Log.Folder, "setup.json");

    /// <summary>
    /// Takes over the choices made in the installer and deletes the file. Only the settings the installer
    /// asks about are read; a name that is not one of them is left out. True when there was something.
    /// </summary>
    internal bool FromSetup(string path)
    {
        if (!File.Exists(path)) return false;
        try
        {
            var o = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))?.AsObject();
            if (o == null) return false;
            bool? Flag(string key) => o[key] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue(out bool b) ? b : null;
            string? Word(string key) => o[key] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue(out string? s) ? s : null;
            if (Word("Accent") is { } accent && Theme.AccentNames.Contains(accent)) Accent = accent;
            if (Word("Position") is "Left" or "Center" or "Right") Position = Word("Position")!;
            if (Word("Language") is { } language && L.Languages.Any(l => l.Code == language)) Language = language;
            foreach (var (key, set) in new (string, Action<bool>)[]
            {
                ("Optimizer", v => Optimizer = v), ("Record", v => Record = v), ("Learn", v => Learn = v), ("Apps", v => Apps = v),
                ("HealthWatch", v => HealthWatch = v), ("EventWatch", v => EventWatch = v), ("NetWatch", v => NetWatch = v),
                ("WeekReport", v => WeekReport = v), ("Lyrics", v => Lyrics = v), ("CheckUpdates", v => CheckUpdates = v),
            })
                if (Flag(key) is { } v) set(v);
            if (Flag("Improve") is { } improve)
                (Improve, ImproveNames, ImproveAsked) = (improve, improve && Flag("ImproveNames") == true, true);
            Log.Write("Took over the choices made in the installer");
            return true;
        }
        catch (Exception ex) { Log.Write("Could not read the installer's choices: " + ex.Message); return false; }
        finally { try { File.Delete(path); } catch { } }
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
        Told ??= new();
        GameGoals ??= new();
        Mode ??= new();
        GameModes ??= new();
        CockpitPlans ??= new();
        MusicDelay = (MusicDelay ?? new()).Where(p => p.Key.Length > 0).ToDictionary(p => p.Key, p => Math.Clamp(p.Value, 0, 500));
        (CommunityUrl, ShareId, ImproveId, ImproveMark) = (CommunityUrl ?? "", ShareId ?? "", ImproveId ?? "", ImproveMark ?? "");
        (TeamSpeakKey, DiscordId, DiscordSecret, DiscordToken, ObsPassword, Twitch, PhoneKey) = (TeamSpeakKey ?? "", DiscordId ?? "", DiscordSecret ?? "", DiscordToken ?? "", ObsPassword ?? "", Twitch ?? "", PhoneKey ?? "");
        if (ObsPort is < 1 or > 65535) ObsPort = 4455;
        if (PhonePort is < 1024 or > 65535) PhonePort = 8787;
        foreach (string key in GameModes.Where(g => g.Value == null).Select(g => g.Key).ToList()) GameModes.Remove(key);
        foreach (var m in GameModes.Values.Append(Mode)) if (m.Theme is not { Length: > 0 } || Theme.Get(m.Theme).Name != m.Theme) m.Theme = "";
        WeekTold ??= "";
        Language = Language != null && L.Languages.Any(l => l.Code == Language) ? Language : "";
        CockpitScreen ??= "";
        CockpitTheme = CockpitTheme is { Length: > 0 } ? Theme.Get(CockpitTheme).Name : "";
        if (!GameAdvisor.Goals.Contains(Goal)) Goal = "Automatic";
        Profiles.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Name));
        foreach (var p in Profiles) p.Layout = (p.Layout ?? new LayoutSet()).Normalized();
        if (Profiles.Count == 0) Profiles.Add(Profile.From(this, "Default"));
        if (FindProfile(ActiveProfile) == null) ActiveProfile = Profiles[0].Name;
        GameProfiles.RemoveAll(g => g == null || g.Key.Length == 0 || FindProfile(g.Profile) == null);
        AlertTime = Math.Clamp(AlertTime, 50, 300);
        MotionFps = Math.Clamp(MotionFps, 5, 60);
        if (UpdateRate is not (1 or 2 or 4)) UpdateRate = 4;
        if (SensorSec is not (1 or 2 or 5)) SensorSec = 1;
        if (CockpitGameRate is not (1 or 2 or 4)) CockpitGameRate = 4;
        if (CockpitBeat is not ("Lively" or "Soft" or "Off")) CockpitBeat = "Lively";
        if (LowMemory is not ("Automatic" or "Always" or "Off")) LowMemory = "Automatic";
        AnimFps = Math.Clamp(AnimFps, 15, 60);
        // Before 3.10 the lyrics of each choice ran at half these rates, and in a game at half again.
        if (Speeds.FirstOrDefault(x => x.Name == Speed) is { Name: not null } was && (was.Update, was.Sensor, was.Anim, was.Motion, was.Game) == (UpdateRate, SensorSec, AnimFps, MotionFps, CockpitGameRate)
            && CockpitFps == (Speed switch { "Light" => 15, "Balanced" => 30, _ => 60 })) CockpitFps = was.Cockpit;
        CockpitFps = Math.Clamp(CockpitFps, 10, 144);
        if (LyricWord is not ("Inflate" or "Grow")) LyricWord = "Inflate";
        Speed = SpeedOf();
    }

    public Profile? FindProfile(string name) =>
        Profiles.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Set by the preview tool so it never writes the real config.</summary>
    public static bool ReadOnly;

    bool _unsaved;
    long _retryAt;

    /// <summary>
    /// Marks the settings as changed. <see cref="Flush"/> writes them within a
    /// second, so dragging a slider saves once instead of at every step.
    /// </summary>
    public void Save() => _unsaved = true;

    public void Flush()
    {
        if (!_unsaved || ReadOnly || Environment.TickCount64 < _retryAt) return;
        try
        {
            SafeFile.Write(FilePath, JsonSerializer.Serialize(this));
            _unsaved = false;
            Problems.Over("own-save", "the settings");
        }
        catch (Exception ex)
        {
            _retryAt = Environment.TickCount64 + 30_000;
            History.SaveFailed("the settings", ex);
        }
    }
}

/// <summary>Start-with-Windows through a scheduled task, so it launches elevated without a prompt.</summary>
static class Autostart
{
    const string TaskName = "NotchHUD";

    public static bool IsEnabled() => Run($"/Query /TN \"{TaskName}\"").code == 0;

    /// <summary>Turns it on or off. "" when that worked, else what Windows said.</summary>
    public static string Set(bool on)
    {
        var (code, _, error) = on
            ? Run($"/Create /TN \"{TaskName}\" /TR \"\\\"{Environment.ProcessPath}\\\"\" /SC ONLOGON /RL HIGHEST /F")
            : Run($"/Delete /TN \"{TaskName}\" /F");
        if (code != 0) return error.Length > 0 ? error : $"schtasks ended with code {code}";
        if (on) Check();
        return "";
    }

    /// <summary>
    /// Looks the task over. Windows gives new tasks settings that suit short jobs: they do not start on
    /// battery, are stopped when the charger is unplugged, and are ended after three days. Those three are
    /// corrected; everything else in the task stays as it is.
    /// </summary>
    public static void Check()
    {
        var (code, xml, _) = Run($"/Query /TN \"{TaskName}\" /XML");
        if (code != 0) { Problems.Over("own-autostart"); return; } // not set to start with Windows
        try
        {
            string command = CommandOf(xml);
            if (command.Length > 0 && !File.Exists(command))
            {
                Problems.Going("own-autostart", $"NotchHUD will not start with Windows: {command} does not exist", 1,
                    "The scheduled task that starts NotchHUD points to a file that is no longer there. NotchHUD was moved, renamed or removed from that place.", tell: true);
                return;
            }
            // Only the task of this copy; a build tried out from another folder leaves it alone.
            if (string.Equals(command, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase) && Corrected(xml) is { } better)
            {
                string file = Path.Combine(Log.Folder, "task.xml");
                File.WriteAllText(file, better, System.Text.Encoding.Unicode);
                var (done, _, error) = Run($"/Create /TN \"{TaskName}\" /XML \"{file}\" /F");
                File.Delete(file);
                Log.Write(done == 0 ? "autostart: now also starts on battery and has no time limit" : "autostart: could not correct the task: " + error);
                if (done != 0)
                {
                    Problems.Going("own-autostart", "NotchHUD does not start on battery, and Windows ends it after three days", 1,
                        $"The scheduled task that starts NotchHUD has settings meant for short jobs, and they could not be changed ({error}).");
                    return;
                }
            }
            Problems.Over("own-autostart");
        }
        catch (Exception ex) { Log.Write("autostart: " + ex.Message); }
    }

    static readonly System.Xml.Linq.XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    /// <summary>The program a task starts.</summary>
    internal static string CommandOf(string xml) =>
        Environment.ExpandEnvironmentVariables(System.Xml.Linq.XDocument.Parse(xml.Trim()).Descendants(Ns + "Command").FirstOrDefault()?.Value.Trim().Trim('"') ?? "");

    /// <summary>The task with the three settings corrected, or null when they are right already.</summary>
    internal static string? Corrected(string xml)
    {
        var doc = System.Xml.Linq.XDocument.Parse(xml.Trim());
        var settings = doc.Root?.Element(Ns + "Settings");
        if (settings == null) return null;
        bool changed = false;
        foreach (var (name, value) in new[] { ("DisallowStartIfOnBatteries", "false"), ("StopIfGoingOnBatteries", "false"), ("ExecutionTimeLimit", "PT0S") })
        {
            var e = settings.Element(Ns + name);
            if (e?.Value.Trim() == value) continue;
            // Left out means the setting Windows picks: true, true and three days.
            if (e == null) settings.Add(e = new System.Xml.Linq.XElement(Ns + name));
            e.Value = value;
            changed = true;
        }
        return changed ? "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" + doc.Root : null;
    }

    static (int code, string output, string error) Run(string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args)
            {
                CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            });
            if (p == null) return (-1, "", "schtasks did not start");
            var output = p.StandardOutput.ReadToEndAsync();
            var error = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(8000)) { p.Kill(); return (-1, "", "the Windows task scheduler did not answer"); }
            return (p.ExitCode, output.Result, error.Result.Replace("ERROR:", "").Trim().TrimEnd('.'));
        }
        catch (Exception ex) { return (-1, "", ex.Message); }
    }
}
