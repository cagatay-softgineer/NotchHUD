using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>
/// Reports for the developer, from PCs whose owner said yes: parts, sensors that give nothing, scores, and a summary
/// for each known game. Off until then. A new report takes the place of the last one, so the server has no record of
/// when somebody played. It goes under a random number of its own, which has nothing to do with shared results.
/// With a second yes it also names games and apps NotchHUD does not know yet, but only those a store or a publisher put a
/// name on (see Origins.cs).
/// </summary>
static class Improve
{
    static readonly (string Name, Func<Sensors, float> Read)[] Sources =
    {
        ("cpu temperature", m => m.CpuTemp), ("cpu clock", m => m.CpuClockMHz), ("cpu power", m => m.CpuPowerW),
        ("gpu temperature", m => m.GpuTemp), ("gpu load", m => m.GpuLoad), ("gpu memory", m => m.VramUsedMB), ("gpu clock", m => m.GpuClockMHz), ("gpu power", m => m.GpuPowerW),
    };

    static readonly HashSet<string> Seen = new();
    static int _looks;

    /// <summary>Notes which sensors give something. Call now and then.</summary>
    public static void Look(Sensors m)
    {
        lock (Seen)
        {
            _looks++;
            foreach (var (name, read) in Sources) if (read(m) > 0) Seen.Add(name);
        }
    }

    /// <summary>Sensors that never gave anything, as far as the parts are the reason.</summary>
    static List<string> Missing()
    {
        // Without its driver no processor gives these: that says nothing about the part.
        bool driver;
        try { driver = LibreHardwareMonitor.PawnIo.PawnIo.IsInstalled && Environment.IsPrivilegedProcess; } catch { driver = false; }
        lock (Seen) return _looks < 6 ? new() : Sources.Select(s => s.Name).Where(n => !Seen.Contains(n) && (driver || !n.StartsWith("cpu"))).ToList();
    }

    public static JsonObject Message(string id, Sensors m, bool names) => Message(id, m.Cpu, m.Gpu, m.RamTotalGB, m.VramTotalMB, Missing(), Hardware.DriverOf(m.Gpu?.Name ?? ""), Bench.All().LastOrDefault(b => b.Cpu == m.Cpu?.Name && b.Gpu == m.Gpu?.Name), History.Snapshot(), names);

    /// <summary>Exactly what is sent.</summary>
    internal static JsonObject Message(string id, Part? cpu, Part? gpu, float ramGB, float vramMB, List<string> missing, string driver, BenchResult? bench, List<SessionRecord> history, bool names = false, Func<string, Origin?>? lookup = null)
    {
        // Only limits the part reports itself: the others come from NotchHUD's own list.
        static int Limit(Part? p) => p is { LimitSource: "from the processor" or "from the driver" } ? (int)p.Limit : 0;
        string cpuName = cpu?.Name ?? "", gpuName = gpu?.Name ?? "";
        var o = new JsonObject
        {
            ["id"] = id, ["app"] = Updater.CurrentText, ["windows"] = Environment.OSVersion.Version.Build, ["cpu"] = Community.Name(cpuName), ["gpu"] = Community.Name(gpuName),
            ["ram"] = (int)In(ramGB, 0, 4096, 0), ["vram"] = In(vramMB / 1024, 0, 1024, 1), ["driver"] = Regex.IsMatch(driver, @"^[\d.]{1,30}$") ? driver : "",
            ["cpulimit"] = Limit(cpu), ["gpulimit"] = Limit(gpu), ["missing"] = new JsonArray(missing.Select(s => (JsonNode)s).ToArray()),
        };
        if (bench != null) o["bench"] = Community.Scores(bench);

        var mine = history.Where(r => r.Kind == "session" && History.SameParts(r, cpuName, gpuName)).OrderBy(r => r.Start).ToList();
        var games = new JsonArray();
        var fresh = new JsonArray();
        foreach (var g in mine.Where(r => r.Seconds >= 300 && r.Avg >= 1 && r.Avg <= 2000).GroupBy(r => r.Exe.ToLowerInvariant()).OrderByDescending(g => g.Sum(r => r.Seconds)))
        {
            // Only games from the list: the name of anything else could say more than was meant. Unless a store or a
            // publisher named it and the owner said yes to that too.
            if (GameList.Current.ByExe(g.First().Exe) is not { } info)
            {
                if (names && fresh.Count < 30 && Fresh(g.ToList(), lookup ?? Origins.InLibraries) is { } n) fresh.Add(n);
                continue;
            }
            if (games.Count >= 60) break;
            games.Add(Game(info, g.TakeLast(8).ToList()));
        }
        if (games.Count > 0) o["games"] = games;
        if (fresh.Count > 0) o["new"] = fresh;

        // How often warnings came true. Their names are NotchHUD's own.
        var alerts = new JsonObject();
        foreach (var a in mine.TakeLast(200).SelectMany(r => r.Forecasts ?? new()).Where(f => f.Value is { Length: 2 } && Regex.IsMatch(f.Key, "^[a-z]{2,20}$")).GroupBy(f => f.Key).Take(20))
            alerts[a.Key] = new JsonArray(a.Sum(f => Math.Max(0, f.Value[0])), a.Sum(f => Math.Max(0, f.Value[1])));
        if (alerts.Count > 0) o["alerts"] = alerts;
        return o;
    }

    /// <summary>A program NotchHUD does not know, as a store or its publisher calls it, or null when nobody put a name on it.</summary>
    static JsonObject? Fresh(List<SessionRecord> all, Func<string, Origin?> lookup)
    {
        string exe = all[^1].Exe;
        // Java games and the like have names of their own making, and the exe must be one a file can have.
        if (exe.Contains(':') || !Regex.IsMatch(exe, @"^[\w .+\-()]{1,60}$")) return null;
        var origin = all.LastOrDefault(r => r.Origin != null)?.Origin ?? lookup(exe);
        if (origin is null || origin.Store is not ("steam" or "epic" or "signed") || Community.Name(origin.Name) is not { Length: >= 2 } name) return null;
        string by = origin.Store == "signed" ? Community.Name(origin.By) : "";
        if (origin.Store == "signed" && by.Length == 0 || origin.Store == "steam" && origin.Steam <= 0) return null;
        var last = all.TakeLast(8).ToList();
        double time = last.Sum(r => (double)r.Seconds);
        double Mean(Func<SessionRecord, float> f) => last.Sum(r => (double)f(r) * r.Seconds) / time;
        string held = last.GroupBy(r => r.Limit is "GPU" or "CPU" or "Cap" ? r.Limit : "").MaxBy(x => x.Sum(r => (double)r.Seconds))!.Key;
        var o = new JsonObject
        {
            ["kind"] = origin.Store == "signed" ? "app" : "game", ["store"] = origin.Store, ["name"] = name, ["exe"] = exe, ["sessions"] = Math.Min(1000, all.Count),
            ["hours"] = In(all.Sum(r => (double)r.Seconds) / 3600, 0, 100_000, 1), ["fps"] = In(Mean(r => r.Avg), 0, 2000, 1), ["low"] = In(Mean(r => r.Low1), 0, 2000, 1), ["limit"] = held,
        };
        if (origin.Store == "steam") o["steam"] = origin.Steam;
        if (by.Length > 0) o["by"] = by;
        return o;
    }

    static double In(double v, double lo, double hi, int digits) => double.IsFinite(v) ? Math.Round(Math.Clamp(v, lo, hi), digits) : lo;

    /// <summary>The last sessions of a game that ran the way the newest did, as one line of numbers.</summary>
    static JsonObject Game(GameInfo info, List<SessionRecord> last)
    {
        var now = Setup(last[^1], info);
        var s = last.Where(r => Setup(r, info) is var x && (x.w, x.h) == (now.w, now.h) && Math.Abs(x.quality - now.quality) <= 10).ToList();
        double time = s.Sum(r => (double)r.Seconds);
        double Mean(Func<SessionRecord, float> f) => s.Sum(r => (double)f(r) * r.Seconds) / time;
        double Middle(Func<SessionRecord, float> f) { var v = s.Select(f).Where(x => x > 0).Order().ToList(); return v.Count == 0 ? 0 : v[v.Count / 2]; }
        string Most(Func<SessionRecord, string> f) => s.GroupBy(f).MaxBy(g => g.Sum(r => (double)r.Seconds))!.Key;
        return new JsonObject
        {
            ["game"] = Community.Name(info.Name), ["w"] = now.w, ["h"] = now.h, ["quality"] = now.quality, ["sessions"] = s.Count, ["hours"] = Math.Max(1, (int)Math.Round(time / 3600)),
            ["fps"] = In(Mean(r => r.Avg), 1, 2000, 1), ["low"] = In(Mean(r => r.Low1), 0, 2000, 1), ["low01"] = In(Mean(r => r.Low01), 0, 2000, 1), ["stutters"] = In(s.Sum(r => (double)r.Stutters) / (time / 60), 0, 6000, 2),
            ["limit"] = Most(r => r.Limit is "GPU" or "CPU" or "Cap" ? r.Limit : ""), ["cause"] = Most(r => Detective.Plain(r.StutterCause)), ["load"] = In(Mean(r => r.AvgGpuLoad), 0, 100, 0),
            ["cputemp"] = In(Middle(r => r.MaxCpuTemp), 0, 150, 0), ["gputemp"] = In(Middle(r => r.MaxGpuTemp), 0, 150, 0), ["clock"] = In(Middle(r => r.MaxCpuClockMHz), 0, 10_000, 0), ["vram"] = In(Middle(r => r.PeakVramMB) / 1024, 0, 1024, 1),
            ["throttle"] = In(s.Sum(r => (double)r.ThrottleSeconds) / time * 100, 0, 100, 0), ["heat"] = Most(r => r.ThrottleWhat is "CPU heat" or "GPU heat" or "GPU power limit" ? r.ThrottleWhat : ""), ["lowmem"] = In(s.Sum(r => (double)r.LowMemorySeconds) / time * 100, 0, 100, 0),
        };
    }

    /// <summary>Resolution, and how high the settings are from 0 to 100. 0×0 and -1 when that is not known.</summary>
    internal static (int w, int h, int quality) Setup(SessionRecord r, GameInfo info)
    {
        var size = (w: r.Width, h: r.Height);
        if (r.Settings == null || !GameList.Current.Profiles.TryGetValue(info.Profile, out var profile)) return (Tame(size.w), Tame(size.h), -1);
        var items = profile.Settings.Where(d => r.Settings.ContainsKey(d.Key)).Select(d => (Def: d, Raw: r.Settings[d.Key])).ToList();
        if (size.w <= 0 || size.h <= 0) size = new GameSettings(items, new(), default).Resolution();
        // What costs more counts for more. Settings of size and speed are not about quality.
        var steps = items.Where(i => i.Def.Gpu > 0 && i.Def.Steps.Length > 1 && i.Def.Role is "" or "texture" or "rt").Select(i => (weight: i.Def.Gpu, at: i.Def.IndexOf(i.Raw), top: i.Def.Steps.Length - 1)).Where(x => x.at >= 0).ToList();
        return (Tame(size.w), Tame(size.h), steps.Count < 3 ? -1 : (int)Math.Round(steps.Sum(x => 100f * x.weight * x.at / x.top) / steps.Sum(x => x.weight)));

        static int Tame(int v) => v is > 0 and <= 16384 ? v : 0;
    }

    // ------------------------------------------------ sending

    // Sending and deleting never overlap, or a report under way could arrive after the deletion.
    static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>Whether something new, or a sign of life after a month, is due.</summary>
    internal static bool Due(Config c, DateTime now) => c.Improve && (c.ImproveSent > now || now - c.ImproveSent >= TimeSpan.FromDays(1));

    /// <summary>Everything in a report but its number, as a short mark: the same again is not sent.</summary>
    internal static string Mark(JsonObject message)
    {
        var o = (JsonObject)message.DeepClone();
        o.Remove("id");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(o.ToJsonString())))[..16];
    }

    /// <summary>Sends the report when it says something new. "" when there is nothing to complain about. Call on the window's thread.</summary>
    public static async Task<string> Send(Config c, Func<string, JsonObject> message)
    {
        await Gate.WaitAsync();
        try
        {
            string url = Community.Url(c);
            if (!c.Improve || url.Length == 0) return "";
            string id = c.ImproveId.Length > 0 ? c.ImproveId : PhoneServer.NewKey() + PhoneServer.NewKey();
            var m = await Task.Run(() => message(id));
            if (!c.Improve || m["cpu"]!.ToString().Length == 0 || m["gpu"]!.ToString().Length == 0) return "";
            string mark = Mark(m);
            if (mark == c.ImproveMark && DateTime.Now - c.ImproveSent < TimeSpan.FromDays(30)) return "";
            // Kept before sending: if the answer is lost on the way, the number is still there to delete with.
            c.ImproveId = id;
            c.Save();
            string trouble = await Community.Send(url, m, "/v1/reports");
            if (trouble.Length == 0) { (c.ImproveSent, c.ImproveMark) = (DateTime.Now, mark); c.Save(); }
            return trouble;
        }
        finally { Gate.Release(); }
    }

    /// <summary>Switches it off and deletes what was sent. "" when it worked.</summary>
    public static async Task<string> Delete(Config c)
    {
        c.Improve = false;
        c.Save();
        await Gate.WaitAsync();
        try
        {
            if (c.ImproveId.Length == 0) return "";
            string url = Community.Url(c);
            string trouble = url.Length == 0 ? Community.Unreachable : await Community.Forget(url, c.ImproveId, "/v1/reports");
            if (trouble.Length == 0) { (c.ImproveId, c.ImproveMark, c.ImproveSent) = ("", "", default); c.Save(); }
            return trouble;
        }
        finally { Gate.Release(); }
    }

    /// <summary>False while a film, a presentation or anything else fills the screen.</summary>
    public static bool Quiet() => SHQueryUserNotificationState(out int state) != 0 || state == 5;

    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
}

/// <summary>Asks once whether this PC may send reports. It takes no keys away from what is in front, and closing it means no.</summary>
sealed class ImproveForm : Form
{
    readonly Config _config;
    bool _later;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            // On top by its style: the TopMost property would bring it to the front with the keys.
            const int WS_EX_TOPMOST = 0x8;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOPMOST;
            return cp;
        }
    }

    public ImproveForm(Config config, Func<string, JsonObject> message)
    {
        _config = config;
        Dark.Apply(this, "Help improve NotchHUD?", new Size(560, 400));
        TopMost = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        int y = 18;
        void Text(string text, bool head = false, bool dim = false)
        {
            var l = new Label { Text = text, Left = 22, Top = y, Width = 516, ForeColor = dim ? Dark.Dim : Dark.Text, Font = head ? new Font("Segoe UI Semibold", 11.5f) : new Font("Segoe UI", 9.5f) };
            float k = DeviceDpi / 96f; // measured on this screen, noted down as if it had no scaling
            l.Height = (int)Math.Ceiling(TextRenderer.MeasureText(L.T(text), l.Font, new Size((int)(l.Width * k), 9999), TextFormatFlags.WordBreak).Height / k) + 2;
            Controls.Add(l);
            y += l.Height + 12;
        }
        Text("May this PC send measurements to NotchHUD's developer?", head: true);
        Text("Sent, once a day at most: your processor and graphics card with their limits and silent sensors, memory size, graphics driver, versions of Windows and NotchHUD, benchmark scores, how often warnings were right, and for games in NotchHUD's list a summary with FPS, hours, stutters, temperatures, clock, resolution, quality and what the limit was.");
        Text("Never sent: your name, files, other programs, or when you played. It is kept under a random number, without your internet address.");
        var names = new CheckBox { Left = 22, Top = y, Width = 516, Height = 24, ForeColor = Dark.Text, Font = new Font("Segoe UI", 9.5f), Text = "Also name games and apps NotchHUD doesn't know yet" };
        Controls.Add(names);
        y += 26;
        Text("Only games from Steam or Epic, by their store name, and apps signed by their publisher, by product and publisher. Programs without either are never named. So that support for them can be added.", dim: true);
        Text("What it is for: parts and sensors NotchHUD does not know yet, better advice on settings, and fewer false warnings.");
        Text("You can change this, or delete everything that was sent, in Settings, Privacy and data.", dim: true);
        Button Push(string text, int x, int w, Action click)
        {
            var b = new Button { Text = text, Left = x, Top = y + 10, Width = w, Height = 36, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (_, _) => click();
            Controls.Add(b);
            return b;
        }
        ClientSize = new Size(560, y + 66);
        Dress.Primary(Push("Yes, help", 22, 150, () => Answer(true, names.Checked)));
        Push("No, thanks", 182, 150, () => Answer(false, false));
        Push("What is sent?", 388, 150, () => Community.Show(this, message(config.ImproveId)));
        FormClosing += (_, e) => { if (!_later && e.CloseReason == CloseReason.UserClosing && !_config.ImproveAsked) { _config.ImproveAsked = true; _config.Save(); } };
    }

    void Answer(bool yes, bool names)
    {
        (_config.Improve, _config.ImproveAsked, _config.ImproveNames) = (yes, true, names);
        _config.Save();
        Close();
    }

    /// <summary>Goes away without an answer, because a game starts. It is asked another time.</summary>
    public void Later() { _later = true; Close(); }
}

sealed partial class NotchWindow
{
    ImproveForm? _improveForm;
    long _improveNext;
    bool _improveAskedNow;

    public JsonObject ImproveMessage(string id) => Improve.Message(id, _sensors, _config.ImproveNames);

    /// <summary>Once a second: asks once in a quiet moment, and sends the report of those who said yes.</summary>
    async void HelpImprove(long now)
    {
        if (_tick % 40 == 0) Improve.Look(_sensors);
        if (_improveForm is { IsDisposed: false } open) { if (_inGame) open.Later(); return; }
        if (_inGame || _session is { Casual: false } || Config.ReadOnly || _tick < 480 || _sensors.Cpu == null || Community.Url(_config).Length == 0) return;
        if (!_config.ImproveAsked)
        {
            if (_improveAskedNow || _alert != null || _panel || !Improve.Quiet()) return;
            _improveAskedNow = true;
            _improveForm = new ImproveForm(_config, ImproveMessage);
            _improveForm.Show();
            return;
        }
        if (now < _improveNext || !Improve.Due(_config, DateTime.Now)) return;
        _improveNext = now + 3600_000;
        try
        {
            string trouble = await Improve.Send(_config, ImproveMessage);
            if (trouble.Length > 0) Log.Write("report for the developer: " + trouble);
        }
        catch (Exception ex) { Log.Write("report for the developer: " + ex.Message); }
    }
}
