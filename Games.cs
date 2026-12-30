using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace NotchHUD;

/// <summary>How strong a graphics card is in games, roughly. See "about" in games.json.</summary>
sealed class PowerEntry
{
    public string Match { get; set; } = "";
    public float Power { get; set; }
    public string Name { get; set; } = "";
    public bool Recent { get; set; }    // of the last generations: worth naming as an upgrade
    public bool BuiltIn { get; set; }   // part of a processor: looked up for this PC only, never in a publisher's text

    Regex? _regex;
    public Match Find(string text)
    {
        try { return (_regex ??= new Regex(Match, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50))).Match(text); }
        catch { return System.Text.RegularExpressions.Match.Empty; }
    }
}

/// <summary>One setting of a game: where it is, what its values mean and what it costs.</summary>
sealed class SettingDef
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Values { get; set; } = "";   // "0=Low;1=High" or just words, from the cheapest to the most demanding
    public int Gpu { get; set; }               // 0 nothing to 3 a lot
    public int Cpu { get; set; }
    public int Vram { get; set; }
    public string Role { get; set; } = "";     // texture, scale, upscaler, rt, vsync, blur, cap, width, height, size, on
    public string Note { get; set; } = "";
    public int Most { get; set; }              // the highest step worth recommending, 0 = the last one

    (string raw, string name)[]? _steps;
    public (string raw, string name)[] Steps => _steps ??= Values.Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(v => v.IndexOf('=') is >= 0 and var i ? (v[..i], v[(i + 1)..]) : (v, v)).ToArray();

    public int Best => Most > 0 ? Math.Min(Most, Steps.Length - 1) : Steps.Length - 1;

    /// <summary>Position of a value from the file: exact, or the nearest number. -1 when it is none of them.</summary>
    public int IndexOf(string raw)
    {
        int i = Array.FindIndex(Steps, s => string.Equals(s.raw, raw, StringComparison.OrdinalIgnoreCase));
        if (i >= 0) return i;
        if (!Num(raw, out double v)) return -1;
        double best = double.MaxValue, span = 0, last = double.NaN;
        for (int k = 0; k < Steps.Length; k++)
        {
            if (!Num(Steps[k].raw, out double s)) return -1;
            if (!double.IsNaN(last)) span = Math.Max(span, Math.Abs(s - last));
            last = s;
            if (Math.Abs(s - v) < best) (best, i) = (Math.Abs(s - v), k);
        }
        // Only numbers on a scale may lie between two steps; an unknown code is unknown.
        bool scale = Role is "scale" || Steps.Any(s => s.raw.Contains('.')) || Key.EndsWith("Distance") || Key.EndsWith("Density");
        return best < 1e-6 || scale && best <= span * 4 ? i : -1;
    }

    public string NameOf(string raw)
    {
        int i = IndexOf(raw);
        if (i >= 0 && (Steps[i].raw.Equals(raw, StringComparison.OrdinalIgnoreCase) || Num(raw, out double a) && Num(Steps[i].raw, out double b) && Math.Abs(a - b) < 1e-6)) return Steps[i].name;
        if (i >= 0 && Num(raw, out double v) && Num(Steps[i].raw, out double st) && st != 0 && Steps[i].name.StartsWith(Steps[i].raw)) return v.ToString("0.##", CultureInfo.InvariantCulture) + Steps[i].name[Steps[i].raw.Length..];
        return Num(raw, out double n) ? n.ToString("0.##", CultureInfo.InvariantCulture) : raw;
    }

    static bool Num(string s, out double v) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
}

sealed class SettingsProfile
{
    public string Format { get; set; } = "";
    public List<string> Files { get; set; } = new();  // every one is read; "a|b" means the newest of these
    public List<SettingDef> Settings { get; set; } = new();
}

/// <summary>What the publisher says a game needs.</summary>
sealed class Needs
{
    public string Gpu { get; set; } = "";
    public string Cpu { get; set; } = "";
    public string Ram { get; set; } = "";
}

sealed class GameInfo
{
    public string Name { get; set; } = "";
    public int Steam { get; set; }
    public List<string> Exe { get; set; } = new();
    public string Profile { get; set; } = "";
    public string Project { get; set; } = "";    // folder name of an Unreal Engine game
    public string DocFolder { get; set; } = "";
    public bool Light { get; set; }              // easy for any graphics card of the last ten years
    public bool Protected { get; set; }          // has anti-cheat: its files are never written
    public string Goal { get; set; } = "";       // "fps" for games where speed matters more than looks
    public Needs? Min { get; set; }
    public Needs? Rec { get; set; }
}

/// <summary>A program that is not a game but works the graphics card or the processor hard: Blender, OBS Studio, a browser.</summary>
sealed class AppInfo
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";           // 3d, video, stream, encode, photo, engine, cad, ai, browser, player, call
    public List<string> Exe { get; set; } = new();   // process names; "Godot*" stands for every name that starts so
    public List<string> Show { get; set; } = new();  // readings for the notch: gpu, vram, cpu, ram, enc, dec, fps
    public List<string>? Installed { get; set; }     // how it starts in the list of installed programs, when not as Name
    public string Read { get; set; } = "";           // its settings NotchHUD reads: "obs"
    public List<string> Tips { get; set; } = new();  // where in the app to make it faster

    public bool Runs(string process) => Exe.Any(e => e.EndsWith('*')
        ? e.Length > 1 && process.StartsWith(e[..^1], StringComparison.OrdinalIgnoreCase)
        : string.Equals(e, process, StringComparison.OrdinalIgnoreCase));
}

/// <summary>The list of games, shipped in the exe and refreshed from GitHub like the hardware list.</summary>
sealed class GameList
{
    public string Updated { get; set; } = "";
    public string Community { get; set; } = "";   // address of the server for shared results, "" while there is none
    public List<PowerEntry> Power { get; set; } = new();
    public Dictionary<string, SettingsProfile> Profiles { get; set; } = new();
    public List<GameInfo> Games { get; set; } = new();
    public List<AppInfo> Apps { get; set; } = new();   // not in lists from before 3.8.0

    static string FilePath => Path.Combine(Log.Folder, "games.json");
    static GameList? _current;
    public static GameList Current => _current ??= Load();

    static GameList Load()
    {
        GameList shipped = new();
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("games.json");
            if (s != null) shipped = Parse(new StreamReader(s).ReadToEnd()) ?? shipped;
        }
        catch (Exception ex) { Log.Write("game list: " + ex.Message); }
        try
        {
            if (File.Exists(FilePath) && Parse(File.ReadAllText(FilePath)) is { } saved && string.CompareOrdinal(saved.Updated, shipped.Updated) > 0) return saved;
        }
        catch (Exception ex) { Log.Write("saved game list: " + ex.Message); }
        return shipped;
    }

    /// <summary>
    /// Null unless the text is a complete list. The list says which files are read, so a path may only start
    /// at one of the known places and never climb out of it.
    /// </summary>
    internal static GameList? Parse(string json)
    {
        if (json.Length > 1024 * 1024) return null;
        GameList? l;
        try { l = JsonSerializer.Deserialize<GameList>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
        catch (JsonException) { return null; }
        if (l?.Games == null || l.Power == null || l.Profiles == null || l.Games.Count == 0 || l.Power.Count == 0 || !Regex.IsMatch(l.Updated ?? "", @"^\d{4}-\d\d-\d\d$")) return null;
        if (l.Games.Any(g => g?.Name == null || g.Exe == null || g.Profile == null || g.Project == null || g.DocFolder == null || Climbs(g.Project) || Climbs(g.DocFolder))) return null;
        l.Apps ??= new();
        l.Apps.RemoveAll(a => a?.Name is not { Length: > 0 } || a.Exe == null || a.Exe.Count == 0 || a.Exe.Any(e => e is not { Length: > 0 } || e == "*"));
        foreach (var a in l.Apps) { a.Kind ??= ""; a.Show ??= new(); a.Read ??= ""; a.Tips ??= new(); a.Tips.RemoveAll(t => t == null); }
        foreach (var p in l.Profiles.Values)
        {
            if (p?.Files == null || p.Settings == null || p.Settings.Any(s => s?.Key == null || s.Values == null)) return null;
            if (p.Files.SelectMany(f => f.Split('|')).Any(f => f.Contains("..") || !Regex.IsMatch(f, @"^\{(docs|local|roaming|steam|game|instance)\}/"))) return null;
        }
        return l;

        static bool Climbs(string s) => s.Contains("..") || s.IndexOfAny(new[] { '/', '\\', ':' }) >= 0;
    }

    public static bool Accept(string json)
    {
        if (Parse(json) is not { } l || string.CompareOrdinal(l.Updated, Current.Updated) <= 0) return false;
        _current = l;
        SafeFile.Write(FilePath, json);
        return true;
    }

    public GameInfo? BySteam(int id) => id > 0 ? Games.FirstOrDefault(g => g.Steam == id) : null;
    public GameInfo? ByExe(string exe) => Games.FirstOrDefault(g => g.Exe.Any(e => string.Equals(e, exe, StringComparison.OrdinalIgnoreCase)));
    public AppInfo? AppOf(string process) => process.Length == 0 ? null : Apps.FirstOrDefault(a => a.Runs(process));

    static string Tidy(string s) => Regex.Replace(s.Replace("(R)", "", StringComparison.OrdinalIgnoreCase).Replace("(TM)", "", StringComparison.OrdinalIgnoreCase).Replace("®", "").Replace("™", "").Replace('-', ' '), @"\s+", " ");

    /// <summary>Strength of the card in this PC, 0 when it is not in the list.</summary>
    public float PowerOf(string card)
    {
        string text = Tidy(card);
        foreach (var p in Power)
            if (p.Find(p.BuiltIn ? card : text).Success)
                // The laptop version of a card runs at a fraction of the power.
                return !p.BuiltIn && Regex.IsMatch(card, @"Laptop|Mobile|Max-Q|\d{3,4}[MS]\b", RegexOptions.IgnoreCase) ? p.Power * 0.8f : p.Power;
        return 0;
    }

    /// <summary>Strength a publisher's text asks for: the average of the cards it names, 0 when it names none that is known.</summary>
    public float PowerNeeded(string text)
    {
        string t = Tidy(text);
        // "GTX 970 / 1060", "GTX 960 or 1050": a bare number right after a card belongs to the same maker.
        var found = new List<float>();
        foreach (var p in Power.Where(p => !p.BuiltIn))
            if (p.Find(t).Success) found.Add(p.Power);
        return found.Count == 0 ? 0 : found.Average();
    }
}

/// <summary>A game on this PC: installed, or seen running before.</summary>
sealed class FoundGame
{
    public string Name = "", Key = "";         // key as in the history: the exe's name, or "Minecraft"
    public GameInfo? Info;
    public string Folder = "";                 // install folder, or the Minecraft instance
    public string Project = "";                // of an Unreal Engine game
    public bool Installed;
    public string Build = "";                  // Steam's number for the installed version, or the mods of a Minecraft pack
    public string Store = "";                  // "steam" or "epic" when a store installed it
    public int SteamId;
    public string StoreName = "";              // the store's own name for it

    public SettingsProfile? Profile
    {
        get
        {
            string id = Info?.Profile is { Length: > 0 } p ? p : Project.Length > 0 ? "unreal" : "";
            return id.Length > 0 ? GameList.Current.Profiles.GetValueOrDefault(id) : null;
        }
    }
}

/// <summary>Finds the games on this PC and reads their settings. Writing them is up to <see cref="GameWriter"/>.</summary>
static class GameLibrary
{
    // ------------------------------------------------------------ where games are

    static List<FoundGame>? _all;
    static long _at;
    static readonly object Gate = new();

    /// <summary>Every game found, by name. Looks at the disks: call from a worker thread. Kept for ten minutes.</summary>
    public static List<FoundGame> All(bool fresh = false)
    {
        lock (Gate)
        {
            if (_all != null && !fresh && Environment.TickCount64 - _at < 600_000) return _all;
            var list = new List<FoundGame>();
            void Try(string what, Action a) { try { a(); } catch (Exception ex) { Log.Write($"games from {what}: {ex.Message}"); } }
            Try("Steam", () => Steam(list));
            Try("Epic", () => Epic(list));
            Try("Minecraft", () => Minecraft(list));
            Try("Riot", () => Riot(list));
            Try("earlier sessions", () => Seen(list));
            _at = Environment.TickCount64;
            return _all = list.OrderBy(g => g.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    static string? _steam;
    static string SteamFolder => _steam ??= (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string
        ?? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string ?? "").Replace('/', '\\');

    static string Vdf(string text, string key) => Regex.Match(text, "\"" + key + "\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase).Groups[1].Value.Replace(@"\\", @"\");

    static readonly HashSet<int> NotGames = new() { 228980, 250820, 1070560, 1391110, 1493710, 1628350, 431960, 365670, 1905180 }; // Steamworks, SteamVR, Proton, Wallpaper Engine, Blender, OBS

    static void Steam(List<FoundGame> list)
    {
        string root = SteamFolder, libs = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        if (root.Length == 0 || !File.Exists(libs)) return;
        foreach (Match m in Regex.Matches(File.ReadAllText(libs), "\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\""))
        {
            string apps = Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (string file in Directory.GetFiles(apps, "appmanifest_*.acf"))
            {
                string t = File.ReadAllText(file);
                string folder = Path.Combine(apps, "common", Vdf(t, "installdir")), name = Vdf(t, "name");
                if (!int.TryParse(Vdf(t, "appid"), out int id) || NotGames.Contains(id) || name.Length == 0 || name.Contains("Dedicated Server") || !Directory.Exists(folder)) continue;
                var info = GameList.Current.BySteam(id);
                var made = Make(info?.Name ?? Clean(name), info?.Exe.FirstOrDefault() ?? "", info, folder);
                made.Build = Vdf(t, "buildid");
                (made.Store, made.SteamId, made.StoreName) = ("steam", id, Clean(name));
                list.Add(made);
            }
        }
    }

    static void Epic(List<FoundGame> list)
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
        if (!Directory.Exists(dir)) return;
        foreach (string file in Directory.GetFiles(dir, "*.item"))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            string S(string p) => doc.RootElement.TryGetProperty(p, out var v) ? v.ToString() : "";
            string name = S("DisplayName"), folder = S("InstallLocation").Replace('/', '\\'), exe = Path.GetFileNameWithoutExtension(S("LaunchExecutable"));
            if (name.Length == 0 || !Directory.Exists(folder) || name.StartsWith("Unreal Engine")) continue;
            var made = Make(Clean(name), exe, ByNameOrExe(name, exe), folder);
            (made.Store, made.StoreName) = ("epic", Clean(name));
            list.Add(made);
        }
    }

    static void Riot(List<FoundGame> list)
    {
        string saved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"VALORANT\Saved\Config");
        if (Directory.Exists(saved) && GameList.Current.ByExe("VALORANT-Win64-Shipping") is { } info) list.Add(Make(info.Name, info.Exe[0], info, ""));
    }

    static void Minecraft(List<FoundGame> list)
    {
        if (GameList.Current.ByExe("Minecraft") is not { } info) return;
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var places = new List<string> { Path.Combine(home, @"curseforge\minecraft\Instances"), Path.Combine(roaming, @"ModrinthApp\profiles"), Path.Combine(roaming, @"PrismLauncher\instances") };
        // Instances that ran before show where the launcher keeps the others.
        places.AddRange(Paths().Where(p => p.Key.StartsWith("Minecraft|")).Select(p => Path.GetDirectoryName(p.Value) ?? ""));
        var folders = places.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(Directory.GetDirectories).ToList();
        // CurseForge writes down where its packs are.
        string listed = Path.Combine(roaming, @"CurseForge\agent\GameInstances\MinecraftGameInstance.json");
        if (File.Exists(listed))
        {
            using var s = new FileStream(listed, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var doc = JsonDocument.Parse(s);
            foreach (var one in doc.RootElement.EnumerateArray())
                if (one.TryGetProperty("installPath", out var at) && at.GetString() is { Length: > 3 } path && Directory.Exists(path)) folders.Add(path.TrimEnd('\\', '/'));
        }
        folders.Add(Path.Combine(roaming, ".minecraft"));
        foreach (string f in folders.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string folder = File.Exists(Path.Combine(f, "options.txt")) ? f : Path.Combine(f, ".minecraft");
            if (!File.Exists(Path.Combine(folder, "options.txt"))) continue;
            string name = Path.GetFileName(f);
            var g = Make(name == ".minecraft" ? "Minecraft" : name.Replace('_', ' ').Replace("  ", " ").Trim(), "Minecraft", info, folder);
            list.Add(g);
        }
    }

    /// <summary>Games that ran here and are in none of the launchers.</summary>
    static void Seen(List<FoundGame> list)
    {
        foreach (var (key, path) in Paths())
        {
            if (key.StartsWith("Minecraft|") || !File.Exists(path)) continue;
            if (list.Any(g => g.Folder.Length > 0 && path.StartsWith(g.Folder + "\\", StringComparison.OrdinalIgnoreCase))) continue;
            string exe = Path.GetFileNameWithoutExtension(path);
            var info = GameList.Current.ByExe(exe);
            if (info != null && list.Any(g => g.Info == info)) continue;
            string name = History.Snapshot().LastOrDefault(r => string.Equals(r.Exe, key, StringComparison.OrdinalIgnoreCase))?.Game ?? "";
            if (info == null && name.Length == 0) continue;
            list.Add(Make(info?.Name ?? name, key, info, Path.GetDirectoryName(path) ?? ""));
        }
    }

    static FoundGame Make(string name, string key, GameInfo? info, string folder)
    {
        var g = new FoundGame { Name = name, Key = key, Info = info, Folder = folder, Installed = folder.Length > 0, Project = info?.Project ?? "" };
        if (key != "Minecraft" && folder.Length > 0 && (g.Project.Length == 0 && info?.Profile is null or "" || key.Length == 0))
        {
            // Unreal Engine games all look alike: <folder>\<Project>\Binaries\Win64\...-Shipping.exe
            try
            {
                foreach (string sub in Directory.GetDirectories(folder).Where(d => !Path.GetFileName(d).Equals("Engine", StringComparison.OrdinalIgnoreCase)).Take(30))
                {
                    string bin = Path.Combine(sub, @"Binaries\Win64");
                    if (!Directory.Exists(bin) || Directory.GetFiles(bin, "*-Shipping.exe") is not { Length: > 0 } exes) continue;
                    g.Project = Path.GetFileName(sub);
                    if (g.Key.Length == 0) g.Key = Path.GetFileNameWithoutExtension(exes[0]);
                    break;
                }
                // Otherwise the exe is most likely the one the folder is named after.
                if (g.Key.Length == 0)
                {
                    var known = History.Snapshot().Select(r => r.Exe).Distinct(StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    g.Key = Directory.GetFiles(folder, "*.exe").Select(f => Path.GetFileNameWithoutExtension(f)).FirstOrDefault(known.Contains) ?? "";
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return g;
    }

    static GameInfo? ByNameOrExe(string name, string exe) =>
        GameList.Current.ByExe(exe) ?? GameList.Current.Games.FirstOrDefault(g => string.Equals(Clean(g.Name), Clean(name), StringComparison.OrdinalIgnoreCase));

    static string Clean(string name) => Regex.Replace(name.Replace("®", "").Replace("™", ""), @"\s+", " ").Trim();

    // ------------------------------------------------------------ the running game

    static string PathsFile => Path.Combine(Log.Folder, "gamepaths.json");
    static Dictionary<string, string>? _paths;
    static Dictionary<string, string> Paths()
    {
        lock (Gate) return new(_paths ??= new(SafeFile.Read<Dictionary<string, string>>(PathsFile) ?? new(), StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Remembers where a running game is, so its settings are found when it is closed too.</summary>
    static void Remember(string key, string path)
    {
        lock (Gate)
        {
            Paths();
            if (_paths!.TryGetValue(key, out string? old) && old == path) return;
            _paths[key] = path;
            _all = null;
            if (Config.ReadOnly) return;
            try { SafeFile.Write(PathsFile, JsonSerializer.Serialize(_paths, new JsonSerializerOptions { WriteIndented = true })); }
            catch (Exception ex) { Log.Write("saving game folders: " + ex.Message); }
        }
    }

    /// <summary>The game behind a running process. Slow the first time; call from a worker thread.</summary>
    public static FoundGame Running(int pid, string key, string name)
    {
        string path = "";
        try { using var p = Process.GetProcessById(pid); path = p.MainModule?.FileName ?? ""; } catch { }
        if (key == "Minecraft")
        {
            string folder = InstanceOf(pid);
            if (folder.Length > 0) Remember("Minecraft|" + folder, folder);
            return new FoundGame { Name = name, Key = key, Info = GameList.Current.ByExe("Minecraft"), Folder = folder, Installed = true, Build = Mods(folder) };
        }
        if (path.Length > 0) Remember(key, path);
        if (All().FirstOrDefault(g => g.Folder.Length > 0 && path.StartsWith(g.Folder + "\\", StringComparison.OrdinalIgnoreCase)) is { } found)
        {
            if (found.Key.Length == 0) found.Key = key;
            return new FoundGame { Name = found.Name, Key = key, Info = found.Info, Folder = found.Folder, Project = found.Project, Installed = true, Build = found.Build };
        }
        return Make(name, key, GameList.Current.ByExe(key), Path.GetDirectoryName(path) ?? "");
    }

    /// <summary>"312 mods, a1b2c3": the number of mods in a Minecraft pack and a mark that changes when one of them does.</summary>
    static string Mods(string folder)
    {
        try
        {
            string dir = Path.Combine(folder, "mods");
            if (folder.Length == 0 || !Directory.Exists(dir)) return "";
            var names = Directory.GetFiles(dir, "*.jar").Select(f => Path.GetFileName(f)!.ToLowerInvariant()).Order(StringComparer.Ordinal).ToList();
            uint mark = 2166136261;
            foreach (char c in string.Join("|", names)) mark = (mark ^ c) * 16777619;
            return names.Count == 0 ? "" : $"{names.Count} mods, {mark & 0xFFFFFF:x6}";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ""; }
    }

    /// <summary>The game for a history key and name, or null.</summary>
    public static FoundGame? Find(string key, string name)
    {
        var all = All();
        if (key == "Minecraft")
        {
            static string Plain(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", "");
            string n = Plain(name);
            return all.Where(g => g.Key == "Minecraft").FirstOrDefault(g => Plain(g.Name) is { Length: > 3 } p && (n.StartsWith(p) || p.StartsWith(n) && n.Length > 6 || n.Contains(p)));
        }
        return all.FirstOrDefault(g => string.Equals(g.Key, key, StringComparison.OrdinalIgnoreCase)) ?? all.FirstOrDefault(g => g.Info != null && g.Info.Exe.Contains(key, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Folder of a running Minecraft: launchers pass it on the command line.</summary>
    internal static string InstanceOf(int pid)
    {
        try
        {
            using var s = new System.Management.ManagementObjectSearcher(@"root\cimv2", $"SELECT CommandLine FROM Win32_Process WHERE ProcessId={pid}") { Options = { Timeout = TimeSpan.FromSeconds(10) } };
            foreach (System.Management.ManagementObject o in s.Get())
                using (o)
                    if (GameDir(o["CommandLine"] as string ?? "") is { Length: > 0 } dir && File.Exists(Path.Combine(dir, "options.txt"))) return dir;
        }
        catch (Exception ex) { Log.Write("Minecraft folder: " + ex.Message); }
        return "";
    }

    internal static string GameDir(string commandLine)
    {
        var m = Regex.Match(commandLine, "--gameDir(?:\\s+|=)(?:\"([^\"]+)\"|(\\S+))");
        if (!m.Success) m = Regex.Match(commandLine, "\"--gameDir\"\\s+(?:\"([^\"]+)\"|(\\S+))");
        return (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Replace('/', '\\').TrimEnd('\\');
    }

    // ------------------------------------------------------------ settings files

    /// <summary>The newest file a path pattern stands for, or null. "*" stands for one folder.</summary>
    static string? Resolve(string pattern, FoundGame g)
    {
        string? best = null;
        DateTime at = DateTime.MinValue;
        foreach (string one in pattern.Split('|'))
        {
            string p = one.Replace("{project}", g.Project).Replace("{docfolder}", g.Info?.DocFolder ?? "");
            if (p.Contains("//")) continue; // the project is not known
            int end = p.IndexOf('}');
            string root = p[1..end] switch
            {
                "docs" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "local" => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "roaming" => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "steam" => SteamFolder,
                "game" or "instance" => g.Folder,
                _ => "",
            };
            if (root.Length == 0) continue;
            IEnumerable<string> dirs = new[] { root };
            string[] parts = p[(end + 2)..].Split('/');
            foreach (string part in parts[..^1])
                dirs = part == "*" ? dirs.Where(Directory.Exists).SelectMany(Directory.GetDirectories) : dirs.Select(d => Path.Combine(d, part));
            foreach (string f in dirs.Select(d => Path.Combine(d, parts[^1])).Where(File.Exists))
                if (File.GetLastWriteTime(f) is var t && t > at) (best, at) = (f, t);
        }
        return best;
    }

    /// <summary>What the game's settings files say, or null when there are none.</summary>
    public static GameSettings? Read(FoundGame g)
    {
        if (g.Profile is not { } profile) return null;
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<string>();
        foreach (string pattern in profile.Files)
        {
            try
            {
                if (Resolve(pattern, g) is not { } file || new FileInfo(file).Length > 4 * 1024 * 1024) continue;
                using var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                foreach (var (k, v) in Parse(profile.Format, new StreamReader(s).ReadToEnd())) values[k] = v;
                files.Add(file);
            }
            catch (Exception ex) { Log.Write($"settings of {g.Name}: {ex.Message}"); }
        }
        if (files.Count == 0) return null;
        var known = profile.Settings.Where(d => values.ContainsKey(d.Key)).Select(d => (d, values[d.Key])).ToList();
        return known.Count == 0 ? null : new GameSettings(known, files, files.Max(File.GetLastWriteTime));
    }

    internal static Dictionary<string, string> Parse(string format, string text)
    {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        switch (format)
        {
            case "valve":
                foreach (Match m in Regex.Matches(text, "\"([^\"]+)\"[ \\t]+\"([^\"]*)\"")) found[m.Groups[1].Value] = m.Groups[2].Value;
                break;
            case "ini":
            case "colon":
                foreach (string line in text.Split('\n'))
                {
                    string l = line.Trim();
                    // Minecraft writes key:value in one file and key=value in the other.
                    int i = format == "ini" ? l.IndexOf('=') : l.IndexOfAny(new[] { ':', '=' });
                    if (i > 0 && l[0] is not (';' or '#' or '[')) found.TryAdd(l[..i].Trim(), l[(i + 1)..].Trim().Trim('"'));
                }
                break;
            case "cfg":
                foreach (Match m in Regex.Matches(text, "^\\s*seta?\\s+(\\S+)\\s+\"([^\"]*)\"", RegexOptions.Multiline)) found[m.Groups[1].Value] = m.Groups[2].Value;
                break;
            case "xml":
                foreach (var e in System.Xml.Linq.XDocument.Parse(text).Descendants().Where(e => !e.HasElements))
                    found.TryAdd(e.Name.LocalName, (e.Attribute("value")?.Value ?? e.Value).Trim());
                break;
            case "options":
                using (var doc = JsonDocument.Parse(text))
                    foreach (var group in doc.RootElement.GetProperty("data").EnumerateArray())
                        foreach (var o in group.GetProperty("options").EnumerateArray())
                            if (o.TryGetProperty("name", out var n) && o.TryGetProperty("value", out var v)) found.TryAdd(n.GetString() ?? "", v.ToString());
                break;
        }
        return found;
    }
}

/// <summary>The settings of one game as they are now.</summary>
sealed record GameSettings(List<(SettingDef Def, string Raw)> Items, List<string> Files, DateTime Written)
{
    public string? Get(string role) => Items.FirstOrDefault(i => i.Def.Role == role).Raw;

    /// <summary>For the session record: what the values were. Width and height as one.</summary>
    public Dictionary<string, string> Snapshot() => Items.Where(i => i.Def.Role != "cap").ToDictionary(i => i.Def.Key, i => i.Raw);

    public (int w, int h) Resolution()
    {
        if (Get("size") is { } s && Regex.Match(s, @"(\d{3,5})\s*x\s*(\d{3,5})") is { Success: true } m) return (int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
        return int.TryParse(Get("width"), out int w) && int.TryParse(Get("height"), out int h) && w >= 320 && h >= 200 ? (w, h) : (0, 0);
    }
}
