using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>What the advice is worked out for.</summary>
/// <param name="Hz">Refresh rate of the screen the game is on.</param>
sealed record Rig(string Gpu, float VramMB, string Cpu, float RamGB, int Hz, int ScreenW, int ScreenH)
{
    public static Rig Now(Sensors m)
    {
        int hz = 0;
        try { hz = Preflight.DisplayRefresh().hz; } catch { }
        var screen = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? new Rectangle(0, 0, 1920, 1080);
        float N(float v) => float.IsNaN(v) ? 0 : v;
        return new Rig(m.Gpu?.Name ?? "", N(m.VramTotalMB), m.Cpu?.Name ?? "", N(m.RamTotalGB), hz, screen.Width, screen.Height);
    }
}

/// <param name="Want">What to set it to; the same as Now when it can stay.</param>
/// <param name="Dir">-1 lower, 1 raise, 2 change, 0 keep.</param>
sealed record SettingAdvice(string Name, string Now, string Want, int Dir, string Why)
{
    // For writing it: the key in the game's file and the value as the file has it.
    public string Key { get; init; } = "";
    public string Raw { get; init; } = "";
}

sealed class GameAdvice
{
    public string Game = "";
    public string Verdict = "";                 // one sentence
    public string Basis = "";                   // what it rests on
    public bool Measured;                       // from sessions on this PC, not from the publisher's requirements
    public bool Known;                          // the settings file was read
    public string Goal = "";
    public int Target;
    public int Level;                           // 0 fine, 1 worth a change, 2 far from the goal
    public List<string> Facts = new();
    public List<SettingAdvice> Items = new();
    public List<string> Effects = new();        // what earlier changes did
    public IEnumerable<SettingAdvice> Todo => Items.Where(i => i.Dir != 0);
}

/// <summary>
/// Recommends settings. Sessions measured on this PC decide where there are any; before that, the graphics
/// card is compared with the one the publisher recommends. Each piece of advice says why.
/// </summary>
static class GameAdvisor
{
    public static readonly string[] Goals = { "Automatic", "Looks", "Balanced", "FPS" };

    public static string GoalFor(string wanted, GameInfo? info) =>
        wanted is "Looks" or "Balanced" or "FPS" ? wanted : info?.Goal == "fps" ? "FPS" : "Balanced";

    public static int TargetFor(string goal, int hz)
    {
        if (hz < 30) hz = 60;
        return goal switch { "Looks" => Math.Min(hz, 60), "FPS" => Math.Min(hz, 240), _ => hz >= 90 ? 90 : Math.Min(hz, 60) };
    }

    // Roughly how much of the graphics card's time a setting takes at its top value. Coarse on purpose:
    // it only decides how many settings to change at once. The next session measures what it really did.
    static float Cost(int c) => c switch { 3 => 0.16f, 2 => 0.08f, 1 => 0.03f, _ => 0 };

    /// <param name="sessions">The history; those of other games are ignored.</param>
    public static GameAdvice For(FoundGame game, GameSettings? now, Rig rig, List<SessionRecord> sessions, string wanted)
    {
        var info = game.Info;
        var a = new GameAdvice { Game = game.Name, Goal = GoalFor(wanted, info), Known = now != null };
        a.Target = TargetFor(a.Goal, rig.Hz);

        var mine = sessions.Where(r => r.Kind == "session" && r.Seconds >= 300 && r.Avg > 0 && Mine(r, game) && History.SameParts(r, rig.Cpu, rig.Gpu)).OrderBy(r => r.Start).ToList();
        var snapshot = now?.Snapshot();
        int changed = 0;
        // Only sessions with today's settings say how today's settings run. Older versions did not note them.
        var fit = mine.Where(r => r.Settings == null || snapshot == null || Differences(now!, r.Settings) == 0).TakeLast(5).ToList();
        if (mine.Count > 0 && mine[^1].Settings != null && now != null) changed = Differences(now, mine[^1].Settings!);
        if (changed > 0) fit = fit.Where(r => r.Settings != null).ToList(); // the unknown ones are from before the change

        var pixels = now?.Resolution() is { w: > 0 } res ? res : (w: rig.ScreenW, h: rig.ScreenH);
        float card = GameList.Current.PowerOf(rig.Gpu), recommended = GameList.Current.PowerNeeded(info?.Rec?.Gpu ?? ""), least = GameList.Current.PowerNeeded(info?.Min?.Gpu ?? "");

        // Room: how many times the target the graphics card could deliver. 1 = just enough.
        float room = 0;
        string limit = "";
        float vramPct = 0;
        if (fit.Count > 0)
        {
            a.Measured = true;
            float fps = Median(fit.Select(r => r.Avg));
            limit = fit.GroupBy(r => r.Limit).MaxBy(g => g.Count())!.Key;
            float load = Median(fit.Select(r => r.AvgGpuLoad > 0 ? r.AvgGpuLoad : 97));
            room = fps / a.Target / Math.Clamp(load / 97f, 0.3f, 1f);
            vramPct = rig.VramMB > 0 ? Median(fit.Select(r => r.PeakVramMB)) / rig.VramMB * 100 : 0;
            a.Basis = $"Measured on this PC: {fps:0} FPS on average in {Count(fit.Count, "session")}, graphics card {load:0}% busy";
            bool there = fps >= a.Target * 0.95f;
            (a.Verdict, a.Level) = there && room > 1.35f ? (a.Goal == "FPS" ? $"Runs at {fps:0} FPS, far above the goal of {a.Target}. Settings can go up if you want a better picture" : $"Runs at {fps:0} FPS with room to spare: some settings can go up", 0)
                : there ? ($"Runs at {fps:0} FPS, which meets the goal of {a.Target}", 0)
                : limit == "CPU" ? ($"{fps:0} FPS, held back by the processor. Lower graphics settings would not make it faster", 1)
                : limit == "Cap" ? ($"Something holds it at {fps:0} FPS: V-Sync, a frame limit or the game itself", 1)
                : ($"{fps:0} FPS, short of the goal of {a.Target}. The graphics card is the limit", fps < a.Target * 0.6f ? 2 : 1);
        }
        else if (changed > 0)
        {
            a.Basis = $"{Count(changed, "setting")} changed since the last session";
            a.Verdict = $"You changed {Count(changed, "setting")}. Play for 5 minutes and it will be measured";
        }
        else if (card > 0 && (recommended > 0 || info is { Light: true }))
        {
            // The recommended card is taken as good for about 60 FPS at 1920×1080 with high settings: what publishers usually mean.
            float shape = MathF.Pow(1920f * 1080 / Math.Max(1, pixels.w * pixels.h), 0.8f);
            room = info!.Light ? Math.Max(1.6f, card / 40f) : card / recommended * shape * 60f / a.Target;
            if (a.Goal == "Balanced" && room < 0.75f && a.Target > 60) (room, a.Target) = (room * a.Target / 60, 60); // 90 is out of reach: looks matter too
            a.Basis = info.Light ? "Estimate: this game is easy for a graphics card like yours. A session of 5 minutes replaces it with a measurement"
                : $"Estimate from the publisher's requirements at {pixels.w}×{pixels.h}. A session of 5 minutes replaces it with a measurement";
            string versus = info.Light ? "" : card >= recommended * 1.15f ? "Your graphics card is stronger than the recommended one. " : card >= recommended * 0.85f ? "Your graphics card is about as strong as the recommended one. "
                : least > 0 && card < least * 0.9f ? "Your graphics card is weaker than the minimum. " : "Your graphics card is between the minimum and the recommended one. ";
            (string word, a.Level) = room >= 1.4f ? ("the highest settings", 0) : room >= 0.95f ? ("high settings", 0) : room >= 0.65f ? ("medium settings", 0)
                : room >= 0.4f ? ("low to medium settings", 1) : (room >= 0.25f ? "the lowest settings" : "the lowest settings and a lower resolution", 2);
            a.Verdict = $"{versus}For {a.Target} FPS start with {word}";
        }
        else
        {
            a.Basis = card == 0 && rig.Gpu.Length > 0 ? "Your graphics card is not in the list yet" : info == null ? "This game is not in the list yet" : "The publisher names no graphics card to compare with";
            a.Verdict = "Play for 5 minutes and it will be measured";
        }

        Requirements(a, info, rig);
        if (now != null && now.Resolution() is { w: > 0 } r2 && (long)r2.w * r2.h < (long)rig.ScreenW * rig.ScreenH * 0.9)
            a.Facts.Add($"Runs at {r2.w}×{r2.h} on a {rig.ScreenW}×{rig.ScreenH} screen" + (a.Goal == "FPS" ? ". Many players do this for speed" : room > 1.8f ? ". There is room for the full resolution, which looks sharper" : ""));
        if (now != null) Settings(a, now, rig, room, limit, vramPct, a.Measured, recommended, info);
        if (a.Measured && now != null && fit.All(r => r.Settings == null)) a.Facts.Add("Those sessions are from before NotchHUD noted settings, so they may have run with other ones");
        a.Effects = Effects(now, mine);
        return a;
    }

    internal static bool Mine(SessionRecord r, FoundGame g) =>
        g.Key == "Minecraft" ? r.Exe == "Minecraft" && SameName(r.Game, g.Name) : string.Equals(r.Exe, g.Key, StringComparison.OrdinalIgnoreCase);

    internal static bool SameName(string a, string b)
    {
        static string Plain(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", "");
        string x = Plain(a), y = Plain(b);
        return x == y || Math.Min(x.Length, y.Length) > 6 && y != "minecraft" && x != "minecraft" && (x.StartsWith(y) || y.StartsWith(x));
    }

    static void Requirements(GameAdvice a, GameInfo? info, Rig rig)
    {
        if (info?.Rec?.Gpu is { Length: > 0 } rec) a.Facts.Add("Recommended graphics: " + rec);
        else if (info?.Min?.Gpu is { Length: > 0 } min) a.Facts.Add("Minimum graphics: " + min);
        if (info?.Rec?.Cpu is { Length: > 0 } cpu) a.Facts.Add("Recommended processor: " + cpu);
        float need = Gigabytes(info?.Rec?.Ram ?? info?.Min?.Ram ?? "");
        if (need > 0 && rig.RamGB > 0) a.Facts.Add(rig.RamGB >= need * 0.93f ? $"Memory: {rig.RamGB:0} GB is enough, it wants {need:0.#} GB" : $"Memory: it wants {need:0.#} GB and this PC has {rig.RamGB:0} GB. Close other programs");
    }

    internal static float Gigabytes(string text)
    {
        var m = Regex.Match(text, @"(\d+(?:[.,]\d+)?)\s*(GB|MB)", RegexOptions.IgnoreCase);
        if (!m.Success) return 0;
        float v = float.Parse(m.Groups[1].Value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture);
        return m.Groups[2].Value.Equals("MB", StringComparison.OrdinalIgnoreCase) ? v / 1024 : v;
    }

    /// <summary>Settings that cost speed and are not as they were. Those that are only taste do not count.</summary>
    static int Differences(GameSettings now, Dictionary<string, string> then) =>
        now.Items.Count(i => i.Def.Role is not ("cap" or "blur") && then.TryGetValue(i.Def.Key, out string? old) && old != i.Raw);

    static void Settings(GameAdvice a, GameSettings now, Rig rig, float room, string limit, float vramPct, bool measured, float recommended, GameInfo? info)
    {
        var want = new Dictionary<SettingDef, (int index, string why)>();
        bool canTrace = Regex.IsMatch(rig.Gpu, @"RTX|RX ?[6-9]\d{3}|Arc", RegexOptions.IgnoreCase);
        var plain = now.Items.Where(i => i.Def.Role == "" && i.Def.Steps.Length > 1 && i.Def.IndexOf(i.Raw) >= 0).Select(i => (i.Def, at: i.Def.IndexOf(i.Raw), top: i.Def.Steps.Length - 1)).ToList();

        if (measured && limit == "CPU" && a.Level > 0)
        {
            // The processor is the limit: only what it works for makes a difference.
            foreach (var (d, at, _) in plain.Where(p => p.Def.Cpu >= 2 && p.at > 0).OrderByDescending(p => p.Def.Cpu).Take(3))
                want[d] = (at - 1, "Works the processor, which is the limit here");
        }
        else if (measured && limit != "Cap" && room < 0.95f && a.Level > 0)
        {
            // Short of the goal: the settings that cost the most first, until it should be enough.
            float need = 1 - room, saved = 0;
            foreach (var (d, at, top) in plain.Where(p => p.at > 0 && p.Def.Gpu > 0).OrderByDescending(p => p.Def.Gpu).ThenBy(p => p.top == 1).ThenByDescending(p => (float)p.at / p.top))
            {
                if (saved >= need) break;
                int down = room < 0.6f && at > 1 ? 2 : 1;
                saved += Cost(d.Gpu) * down / top;
                want[d] = (at - down, d.Gpu == 3 ? "Costs the most speed" : d.Gpu == 2 ? "Costs a fair amount of speed" : "Costs a little speed");
            }
        }
        else if (measured && room > 1.35f && a.Goal != "FPS")
        {
            // Room to spare: what looks better for little speed first.
            float spare = 1 - 1.15f / room, used = 0;
            foreach (var (d, at, top) in plain.Where(p => p.at < p.Def.Best && (limit == "CPU" ? p.Def.Cpu == 0 : p.Def.Cpu < 3)).OrderBy(p => p.Def.Gpu).ThenBy(p => (float)p.at / p.top))
            {
                float step = Cost(d.Gpu) / top;
                if (used + step > spare || want.Count >= 5) break;
                used += step;
                want[d] = (at + 1, limit == "CPU" ? "The graphics card has time left while the processor is the limit" : "There is room to spare");
            }
        }
        else if (!measured && room > 0)
        {
            float quality = room >= 1.4f ? 1f : room >= 0.95f ? 0.75f : room >= 0.65f ? 0.5f : room >= 0.4f ? 0.25f : 0f;
            // For speed, stay a step below what would only just work.
            if (a.Goal == "FPS") quality = Math.Min(quality, info is { Light: true } ? 1f : 0.75f);
            foreach (var (d, at, top) in plain.Where(p => p.Def.Gpu > 0 || p.Def.Vram > 0))
            {
                float q = Math.Clamp(quality + (d.Gpu == 3 && quality < 1 ? -0.2f : d.Gpu <= 1 && quality > 0 ? 0.2f : 0), 0, 1);
                int to = Math.Min((int)MathF.Round(q * top), Math.Max(at, d.Best));
                // A player who chose speed keeps it: the estimate is too rough to talk anyone out of low settings.
                if (to == at || to > at && a.Goal == "FPS") continue;
                want[d] = (to, to < at ? d.Gpu == 3 ? "Costs the most speed" : "Heavy for this graphics card" : "Your graphics card should manage it");
            }
        }

        foreach (var (d, raw) in now.Items)
        {
            string shown = d.NameOf(raw);
            int at = d.IndexOf(raw), top = d.Steps.Length - 1;
            if (d.Role is "width" or "height" or "size") continue;
            (int to, string why) = (at, "");
            switch (d.Role)
            {
                case "cap":
                    if (measured && limit == "Cap" && a.Level > 0 && float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cap) && cap >= 20 && cap < a.Target)
                        a.Items.Add(new(d.Name, $"{cap:0}", $"{a.Target}", 1, "This limit is what holds the frame rate") { Key = d.Key, Raw = a.Target.ToString() });
                    continue;
                case "texture":
                    (to, why) = Textures(rig.VramMB, vramPct, measured, at, top, recommended, info);
                    break;
                case "rt":
                    if (at > 0 && d.Key == "enableShaders") { if (room is > 0 and < 0.95f && limit != "CPU") (to, why) = (0, "By far the most expensive part. Or choose a lighter pack"); }
                    else if (at > 0 && !canTrace) (to, why) = (0, "This graphics card has no hardware for it");
                    else if (at > 0 && room is > 0 and < 0.95f) (to, why) = (0, "The most expensive setting there is");
                    break;
                case "scale":
                    if (at >= 0 && at < top && room > 1.35f && limit != "CPU" && a.Goal != "FPS") (to, why) = (top, "There is room for the sharper picture");
                    else if (at == top && room is > 0 and < 0.6f && !now.Items.Any(i => i.Def.Role == "upscaler")) (to, why) = (Math.Max(0, top - 1), "Fewer pixels help more than any other setting");
                    break;
                case "upscaler":
                    Upscaler(a, d, raw, shown, rig, room, limit);
                    continue;
                case "vsync":
                    if (at != 0 && (a.Goal == "FPS" || measured && limit == "Cap" && a.Level > 0)) (to, why) = (0, a.Goal == "FPS" ? "Adds delay between mouse and picture" : "Likely what holds the frame rate");
                    break;
                case "blur":
                    if (at > 0 && a.Goal == "FPS") (to, why) = (0, "Hides detail in fast movement");
                    break;
                case "on":
                    if (at == 0) (to, why) = (top, d.Note);
                    break;
                default:
                    if (want.TryGetValue(d, out var w)) (to, why) = w;
                    break;
            }
            string aim = to == at || to < 0 ? shown : d.Steps[to].name;
            int dir = aim == shown ? 0 : d.Role is "vsync" or "blur" or "on" ? 2 : to < at ? -1 : 1;
            a.Items.Add(new(d.Name, shown, aim, dir, dir == 0 ? "" : why) { Key = dir == 0 ? "" : d.Key, Raw = dir == 0 ? "" : d.Steps[to].raw });
        }
        // What to change first; the settings that can stay come last, as in the game's own menu.
        a.Items = a.Items.OrderBy(i => i.Dir == 0).ToList();
        if (a.Measured && a.Level > 0 && limit == "GPU" && !a.Todo.Any()) a.Facts.Add("The settings are as low as they go. A lower resolution is what is left");
    }

    static (int to, string why) Textures(float vramMB, float vramPct, bool measured, int at, int top, float recommended, GameInfo? info)
    {
        if (at < 0 || vramMB <= 0) return (at, "");
        if (measured && vramPct >= 95) return at > 0 ? (at - 1, $"Video memory was {vramPct:0}% full") : (at, "");
        if (measured && vramPct > 0) return vramPct < 65 && at < top ? (at + 1, $"Only {vramPct:0}% of the video memory was used, and textures cost hardly any speed") : (at, "");
        float gb = vramMB / 1024;
        // Older games were made for cards with 1 to 2 GB.
        float q = info is { Light: true } || recommended is > 0 and < 50 ? gb >= 1.8f ? 1 : 0.5f : gb >= 7.5f ? 1f : gb >= 5.5f ? 0.75f : gb >= 3.5f ? 0.5f : 0f;
        int to = (int)MathF.Round(q * top);
        return to == at ? (at, "") : to < at ? (to, $"Your card has {gb:0} GB of video memory") : (to, $"{gb:0} GB of video memory is enough, and textures cost hardly any speed");
    }

    static void Upscaler(GameAdvice a, SettingDef d, string raw, string shown, Rig rig, float room, string limit)
    {
        bool off = shown == "Off";
        string to = shown, why = "";
        if (off && room is > 0 and < 0.85f && limit != "CPU")
        {
            bool rtx = rig.Gpu.Contains("RTX", StringComparison.OrdinalIgnoreCase), arc = rig.Gpu.Contains("Arc", StringComparison.OrdinalIgnoreCase), rx9 = Regex.IsMatch(rig.Gpu, @"RX ?9\d{3}", RegexOptions.IgnoreCase);
            to = new[] { rtx ? "DLSS" : arc ? "XeSS" : rx9 ? "FSR 4" : "FSR 3", "FSR 2", "Quality" }.FirstOrDefault(n => d.Steps.Any(s => s.name == n)) ?? shown;
            why = "Draws fewer pixels and sharpens them: the biggest gain for the smallest loss";
        }
        else if (!off && room > 1.8f && limit != "CPU" && a.Goal != "FPS") (to, why) = ("Off", "There is room for the full resolution");
        a.Items.Add(new(d.Name, shown, to, to == shown ? 0 : 2, why) { Key = to == shown ? "" : d.Key, Raw = to == shown ? "" : d.Steps.FirstOrDefault(s => s.name == to).raw ?? "" });
    }

    // ------------------------------------------------------------ what changes did

    /// <summary>What was changed between two sessions, in the game's own words.</summary>
    public static string Changed(SettingsProfile? profile, Dictionary<string, string> before, Dictionary<string, string> after, int most = 3)
    {
        if (profile == null) return "";
        var list = new List<string>();
        foreach (var d in profile.Settings)
        {
            if (d.Role is "height" || !before.TryGetValue(d.Key, out string? x) || !after.TryGetValue(d.Key, out string? y)) continue;
            string a = d.NameOf(x), b = d.NameOf(y);
            if (a != b) list.Add($"{(d.Role == "width" ? "Resolution width" : d.Name)} {a} → {b}");
        }
        return list.Count == 0 ? "" : string.Join(", ", list.Take(most)) + (list.Count > most ? $" and {list.Count - most} more" : "");
    }

    static List<string> Effects(GameSettings? now, List<SessionRecord> mine)
    {
        var list = new List<string>();
        var known = mine.Where(r => r.Settings != null).ToList();
        if (now == null || known.Count < 2) return list;
        var profile = new SettingsProfile { Settings = now.Items.Select(i => i.Def).ToList() };
        for (int i = known.Count - 1; i > 0 && list.Count < 3; i--)
        {
            string what = Changed(profile, known[i - 1].Settings!, known[i].Settings!);
            if (what.Length == 0) continue;
            // Every session until the next change, on either side.
            string Key(SessionRecord r) => string.Join("|", r.Settings!.OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value));
            string k0 = Key(known[i - 1]), k1 = Key(known[i]);
            var before = known.Take(i).Reverse().TakeWhile(r => Key(r) == k0).ToList();
            var after = known.Skip(i).TakeWhile(r => Key(r) == k1).ToList();
            float x = Median(before.Select(r => r.Avg)), y = Median(after.Select(r => r.Avg));
            string sure = before.Count >= 2 && after.Count >= 2 ? "" : ". One session on a side says little";
            list.Add($"{known[i].Start:d MMM}: {what}. {x:0} → {y:0} FPS{sure}");
        }
        return list;
    }

    static float Median(IEnumerable<float> v)
    {
        var s = v.OrderBy(x => x).ToList();
        return s.Count == 0 ? 0 : s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }

    static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";

    /// <summary>The advice as text, for the clipboard.</summary>
    public static string Text(GameAdvice a)
    {
        var t = new System.Text.StringBuilder();
        t.AppendLine($"{a.Game} (goal: {a.Goal}, {a.Target} FPS)").AppendLine(a.Verdict).AppendLine(a.Basis).AppendLine();
        foreach (var i in a.Items) t.AppendLine(i.Dir == 0 ? $"  {i.Name}: {i.Now}" : $"* {i.Name}: {i.Now} -> {i.Want}  ({i.Why})");
        return t.ToString();
    }
}
