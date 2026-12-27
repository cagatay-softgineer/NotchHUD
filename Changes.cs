namespace NotchHUD;

/// <summary>Something changed on purpose: a setting, a driver, a cleaned cooler.</summary>
public sealed class Change
{
    public string Text { get; set; } = "";
    public string Exe { get; set; } = "";     // the game's history key; "" = the whole PC
    public string Game { get; set; } = "";
    public DateTime At { get; set; }
    public bool Told { get; set; }            // its verdict has been announced
    [System.Text.Json.Serialization.JsonIgnore] public bool Found { get; set; } // read from the sessions, not noted by hand
    [System.Text.Json.Serialization.JsonIgnore] public string Kind { get; set; } = ""; // of a found one: driver, game, windows or settings
    internal string Mark => $"{Kind}|{Exe}|{Text}|{At:yyyyMMddHHmm}";
}

/// <param name="State">0 waiting for sessions, 1 no clear difference, 2 clearly better, 3 clearly worse, 4 both.</param>
sealed record Verdict(int State, string Text, string Basis);

/// <summary>
/// Answers "did it help?". Sessions of the same game differ a lot by themselves, so a change only
/// counts when it is bigger than that. How much sessions vary comes from the sessions on either
/// side, leaning on a typical value while there are few of them.
/// </summary>
static class Changes
{
    static string FilePath => Path.Combine(Log.Folder, "changes.json");
    static readonly object Gate = new();
    static List<Change>? _all;

    public static List<Change> All()
    {
        lock (Gate)
        {
            _all ??= (SafeFile.Read<List<Change>>(FilePath) ?? new()).Where(c => c != null).ToList();
            return _all.OrderBy(c => c.At).ToList();
        }
    }

    public static void Add(Change c) => Edit(all => all.Add(c));
    public static void Remove(Change c) => Edit(all => all.Remove(c));
    public static void MarkTold(Change c)
    {
        if (!c.Found) { Edit(_ => c.Told = true); return; }
        lock (Gate)
        {
            c.Told = true;
            if (!Marks.Add(c.Mark) || Config.ReadOnly) return;
            try { SafeFile.Write(MarksPath, System.Text.Json.JsonSerializer.Serialize(Marks.TakeLast(400))); }
            catch (Exception ex) { Log.Write("saving told updates: " + ex.Message); }
        }
    }

    static string MarksPath => Path.Combine(Log.Folder, "told.json");
    static HashSet<string>? _marks;
    static HashSet<string> Marks => _marks ??= new(SafeFile.Read<List<string>>(MarksPath) ?? new());

    /// <summary>An update found by itself whose verdict was announced before.</summary>
    public static bool WasTold(Change c) { lock (Gate) return c.Told || c.Found && Marks.Contains(c.Mark); }

    static void Edit(Action<List<Change>> what)
    {
        lock (Gate)
        {
            All();
            what(_all!);
            if (Config.ReadOnly) return;
            try { SafeFile.Write(FilePath, System.Text.Json.JsonSerializer.Serialize(_all, new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); }
            catch (Exception ex) { History.SaveFailed("your notes under Did it help?", ex); }
        }
    }

    static SettingsProfile? ProfileOf(SessionRecord r)
    {
        var list = GameList.Current;
        string id = list.ByExe(r.Exe)?.Profile is { Length: > 0 } p ? p : r.Settings!.Keys.Any(k => k.StartsWith("sg.")) ? "unreal" : "";
        return list.Profiles.GetValueOrDefault(id);
    }

    /// <summary>Changes the sessions themselves show: a new graphics driver, or other settings in a game.</summary>
    public static List<Change> FoundIn(List<SessionRecord> all)
    {
        var list = new List<Change>();
        SessionRecord? last = null;
        foreach (var r in all.Where(r => r.Driver.Length > 0).OrderBy(r => r.Start))
        {
            if (last != null && last.Driver != r.Driver && last.Gpu == r.Gpu)
                list.Add(new Change { Text = $"Graphics driver {last.Driver} → {r.Driver}", At = r.Start, Found = true, Kind = "driver" });
            last = r;
        }
        // Windows: only a new release, or an update of it. The build is written 26300.1234.
        last = null;
        foreach (var r in all.Where(r => r.Windows.Length > 0).OrderBy(r => r.Start))
        {
            if (last != null && last.Windows != r.Windows)
                list.Add(new Change { Text = last.Windows.Split('.')[0] != r.Windows.Split('.')[0] ? $"New Windows version {r.Windows}" : $"Windows update {last.Windows} → {r.Windows}", At = r.Start, Found = true, Kind = "windows" });
            last = r;
        }
        // Updates of a game: Steam's own number for the version where there is one, since many games never change that of their exe.
        foreach (var game in all.Where(r => r.Build.Length > 0 || r.GameVersion.Length > 0).GroupBy(r => (r.Exe.ToLowerInvariant(), r.Exe == "Minecraft" ? r.Game : "")))
        {
            SessionRecord? before = null;
            foreach (var r in game.OrderBy(r => r.Start))
            {
                bool build = before != null && before.Build.Length > 0 && r.Build.Length > 0;
                if (before != null && (build ? before.Build != r.Build : before.GameVersion.Length > 0 && r.GameVersion.Length > 0 && before.GameVersion != r.GameVersion))
                {
                    bool mods = build && r.Build.Contains(" mods, ");
                    string text = mods ? before.Build.Split(',')[0] == r.Build.Split(',')[0] ? "Mods updated" : $"Mods changed: {before.Build.Split(' ')[0]} → {r.Build.Split(' ')[0]}"
                        : before.GameVersion != r.GameVersion && r.GameVersion.Length > 0 ? $"Game update to {r.GameVersion}" : "Game update";
                    list.Add(new Change { Text = text, Exe = r.Exe, Game = r.Game, At = r.Start, Found = true, Kind = "game" });
                }
                before = r;
            }
        }
        // The settings of a game, noted with every session, that are not what they were the session before.
        foreach (var game in all.Where(r => r.Kind == "session" && r.Settings != null).GroupBy(r => (r.Exe.ToLowerInvariant(), r.Exe == "Minecraft" ? r.Game : "")))
        {
            SessionRecord? before = null;
            foreach (var r in game.OrderBy(r => r.Start))
            {
                if (before != null && GameAdvisor.Changed(ProfileOf(r), before.Settings!, r.Settings!) is { Length: > 0 } what)
                    list.Add(new Change { Text = what, Exe = r.Exe, Game = r.Game, At = r.Start, Found = true, Kind = "settings" });
                before = r;
            }
        }
        return list;
    }

    // ------------------------------------------------------------ the verdict

    const int Most = 12;      // sessions looked at on either side
    const double Lean = 4;    // how many sessions the typical variation counts for

    /// <summary>What is compared. Typical: how much it varies between sessions, and between benchmark runs.</summary>
    static readonly (string name, Func<SessionRecord, float> pick, bool ratio, double typical, double bench, int good, double least)[] Metrics =
    {
        ("average FPS", r => r.Avg, true, 0.25, 0.05, 1, 0.03),
        ("1% low", r => r.Low1, true, 0.30, 0.10, 1, 0.03),
        ("GPU peak", r => r.MaxGpuTemp, false, 5, 3, -1, 2),
        ("CPU peak", r => r.MaxCpuTemp, false, 7, 4, -1, 2),
    };

    /// <param name="others">Every change known: sessions beyond the next or previous one say nothing about this one.</param>
    public static Verdict Judge(Change c, List<SessionRecord> all, List<Change> others)
    {
        // A driver found by itself does not cut short what was noted by hand; the basis mentions it instead.
        bool Touches(Change o) => o != c && (c.Found || !o.Found) && (o.Exe.Length == 0 || c.Exe.Length == 0 || Same(o.Exe, c.Exe) && (o.Game.Length == 0 || c.Game.Length == 0 || o.Game == c.Game));
        // Changes made within an hour of each other are one change: they cannot be told apart.
        DateTime from = others.Where(o => Touches(o) && o.At < c.At.AddHours(-1)).Select(o => o.At).DefaultIfEmpty(DateTime.MinValue).Max();
        DateTime to = others.Where(o => Touches(o) && o.At > c.At.AddHours(1)).Select(o => o.At).DefaultIfEmpty(DateTime.MaxValue).Min();
        bool together = others.Any(o => Touches(o) && Math.Abs((o.At - c.At).TotalHours) <= 1);

        var near = all.Where(r => r.Avg > 0 && r.Start >= from && r.Start < to
                                  && (c.Exe.Length == 0 || Same(r.Exe, c.Exe) && (c.Game.Length == 0 || r.Game == c.Game))).ToList();
        foreach (bool bench in new[] { true, false })
        {
            // Runs of the same scene vary far less than whole sessions, so they answer sooner.
            var use = near.Where(r => bench ? r.Kind == "benchmark" && r.Seconds >= 20 : r.Kind == "session" && r.Seconds >= 300);
            var games = use.GroupBy(r => (r.Exe.ToLowerInvariant(), r.Game)).Select(g => Sides(g, c.At)).Where(g => g.before.Count > 0 && g.after.Count > 0).ToList();
            int before = games.Sum(g => g.before.Count), after = games.Sum(g => g.after.Count);
            if (bench && (before < 2 || after < 2)) continue;
            if (before < 2 || after < 2)
            {
                int late = near.Count(r => r.Kind == "session" && r.Start >= c.At && r.Seconds >= 300);
                return new Verdict(0, before + after == 0 && late > 0 || before < 2 && late >= 2 ? "Not enough sessions from before it to compare with" : "Waiting for more sessions",
                    "Needs 2 before and 2 after, 5 minutes or longer" + (c.Exe.Length == 0 ? ", in the same games" : ""));
            }
            return Weigh(games, bench, before, after, together, c.Found);
        }
        return new Verdict(0, "", "");
    }

    static Verdict Weigh(List<(List<SessionRecord> before, List<SessionRecord> after)> games, bool bench, int before, int after, bool together, bool found)
    {
        var clear = new List<string>();
        bool better = false, worse = false;
        string plain = "", limit = "", elsewhere = "";
        foreach (var (name, pick, ratio, typical, benchTypical, good, least) in Metrics)
        {
            double sum = 0, weight = 0, free = 0;
            var olds = new List<double>(); var news = new List<double>();
            foreach (var (b0, a0) in games)
            {
                var (b, a) = name == "1% low" ? SameLows(b0, a0) : (b0, a0);
                double Value(SessionRecord r) => ratio ? Math.Log(pick(r)) : pick(r);
                var x = b.Where(r => pick(r) > 0).Select(Value).ToList();
                var y = a.Where(r => pick(r) > 0).Select(Value).ToList();
                if (x.Count == 0 || y.Count == 0) continue;
                double mx = x.Average(), my = y.Average(), own = bench ? benchTypical : typical;
                double df = x.Count + y.Count - 2 + Lean;
                double var = (x.Sum(v => (v - mx) * (v - mx)) + y.Sum(v => (v - my) * (v - my)) + Lean * own * own) / df;
                double w = 1 / (var * (1.0 / x.Count + 1.0 / y.Count));
                sum += w * (my - mx); weight += w; free += df;
                olds.Add(mx); news.Add(my);
            }
            if (weight <= 0) continue;
            double d = sum / weight, reach = Critical(free) / Math.Sqrt(weight);
            string By(double v) => ratio ? $"{(v < 0 ? "−" : "+")}{Math.Abs(Math.Exp(v) - 1) * 100:0}%" : $"{(v < 0 ? "−" : "+")}{Math.Abs(v):0}°";
            string values = games.Count == 1 ? ratio ? $" ({Math.Exp(olds[0]):0} → {Math.Exp(news[0]):0})" : $" ({olds[0]:0}° → {news[0]:0}°)" : "";
            if (plain.Length == 0)
            {
                plain = $"{name} {By(d)}{values}";
                limit = $"Less than {(Math.Exp(reach) - 1) * 100:0}% would not stand out yet";
            }
            if (Math.Abs(d) <= reach || Math.Abs(d) < least) continue;
            var one = name == "1% low" ? SameLows(games[0].before, games[0].after) : games[0];
            if (games.Count == 1 && BetterDate(one.before, one.after, r => pick(r) > 0 ? ratio ? Math.Log(pick(r)) : pick(r) : double.NaN) is { } other)
            {
                elsewhere = $"{name} did move{values}, but on {other:d MMM}, not with this";
                continue;
            }
            clear.Add($"{name} {By(d)}{values}" + (clear.Count == 0 ? $", at least {By(d - Math.Sign(d) * reach)}" : ""));
            if (Math.Sign(d) == good) better = true; else worse = true;
        }
        string what = bench ? "benchmark runs" : "sessions";
        string basis = $"{before} {what} before, {after} after" + (games.Count > 1 ? $", in {games.Count} games" : "");
        if (together) basis += ". Another change at the same time";
        if (!found && games.Any(g => g.before.Concat(g.after).Where(r => r.Driver.Length > 0).Select(r => r.Driver).Distinct().Count() > 1)) basis += ". The graphics driver changed too";
        var gpu = (games[0].before[^1].Gpu, games[0].after[0].Gpu);
        if (gpu.Item1.Length > 0 && gpu.Item2.Length > 0 && gpu.Item1 != gpu.Item2) basis += ". The graphics card changed too";
        if (clear.Count == 0) return new Verdict(1, elsewhere.Length > 0 ? "Not this: " + elsewhere : $"No clear difference: {plain}", $"{basis}. {limit}");
        if (clear.All(t => t.Contains("peak"))) basis += ". The room's temperature counts too";
        return new Verdict(better && worse ? 4 : better ? 2 : 3,
            (better && worse ? "Mixed: " : better ? "It helped: " : "It got worse: ") + string.Join(", ", clear), basis);
    }

    /// <summary>
    /// Lows of 3.4.4 and later against older ones would show the better measuring, not the change. Where both kinds are
    /// there, the kind with more sessions counts, and nothing when it is missing on one side.
    /// </summary>
    static (List<SessionRecord> before, List<SessionRecord> after) SameLows(List<SessionRecord> before, List<SessionRecord> after)
    {
        if (before.Concat(after).Select(r => r.TrueLows).Distinct().Count() < 2) return (before, after);
        return new[] { true, false }.Select(k => (before: before.Where(r => r.TrueLows == k).ToList(), after: after.Where(r => r.TrueLows == k).ToList()))
            .Where(s => s.before.Count >= 2 && s.after.Count >= 2).OrderByDescending(s => s.before.Count + s.after.Count).FirstOrDefault((new(), new()));
    }

    /// <summary>
    /// The start of the session at which the numbers really jumped, when that explains them clearly
    /// better than the change does. A jump on another day is not the change's doing.
    /// </summary>
    static DateTime? BetterDate(List<SessionRecord> before, List<SessionRecord> after, Func<SessionRecord, double> value)
    {
        var all = before.Concat(after).Where(r => !double.IsNaN(value(r))).ToList();
        int own = before.Count(r => !double.IsNaN(value(r))), n = all.Count;
        var x = all.Select(value).ToArray();
        double Left(int cut) // what is left unexplained by a jump there
        {
            double a = x.Take(cut).Average(), b = x.Skip(cut).Average();
            return x.Take(cut).Sum(v => (v - a) * (v - a)) + x.Skip(cut).Sum(v => (v - b) * (v - b)) + 1e-9;
        }
        if (n < 6) return null;
        int best = Enumerable.Range(2, n - 3).MinBy(Left);
        return best != own && n * Math.Log(Left(own) / Left(best)) > 4 ? all[best].Start : null;
    }

    /// <summary>The nearest sessions on either side, on the same parts as the nearest one.</summary>
    static (List<SessionRecord> before, List<SessionRecord> after) Sides(IEnumerable<SessionRecord> game, DateTime at)
    {
        var list = game.OrderBy(r => r.Start).ToList();
        var before = list.Where(r => r.Start < at).Reverse().ToList();
        var after = list.Where(r => r.Start >= at).ToList();
        static List<SessionRecord> Run(List<SessionRecord> l) => l.Count == 0 ? l : l.TakeWhile(r => History.SameParts(r, l[0].Cpu, l[0].Gpu)).Take(Most).ToList();
        before = Run(before);
        before.Reverse();
        return (before, Run(after));
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Student's t for 5% over the four things compared (1.25% each, two-sided), from the normal
    /// distribution by the Cornish-Fisher expansion. Good to about 1% from four degrees of freedom on.
    /// </summary>
    internal static double Critical(double df)
    {
        const double z = 2.4977;
        double z3 = z * z * z, z5 = z3 * z * z, z7 = z5 * z * z;
        return z + (z3 + z) / (4 * df) + (5 * z5 + 16 * z3 + 3 * z) / (96 * df * df) + (3 * z7 + 19 * z5 + 17 * z3 - 15 * z) / (384 * df * df * df);
    }
}
