using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>How often a forecast came true. Counts are weighted: recent sessions weigh most.</summary>
/// <param name="Prior">The share that comes true over all games, used while this game has few.</param>
readonly record struct Trust(float Fired, float Hits, float Prior)
{
    /// <summary>Below this a forecast is wrong more than two times out of three: noise.</summary>
    public const float Useful = 0.3f;

    public float Rate(int moreFired = 0, int moreHits = 0) => (Hits + moreHits + 3 * Prior) / (Fired + moreFired + 3);

    /// <summary>Not worth a pop-up. A game needs a few wrong ones first, however bad other games are.</summary>
    public bool Muted(int moreFired = 0, int moreHits = 0) => Fired + moreFired >= 3 && Rate(moreFired, moreHits) < Useful;
}

/// <summary>What earlier sessions say about one game. Used while it runs.</summary>
sealed class Knowledge
{
    public static readonly Knowledge None = new();

    public Baseline? Base { get; init; }
    /// <summary>Stutters in 10 seconds that are worth an alert in this game.</summary>
    public int StutterAlarm { get; init; } = 3;
    public Dictionary<string, Trust> Forecasts { get; init; } = new();
    /// <summary>Minutes after which the frame rate usually sags, and by how many percent. 0 = it does not.</summary>
    public (int Min, float Loss) Fade { get; init; }
}

/// <summary>One thing learned. Level: 0 good to know, 1 worth a look.</summary>
/// <param name="Game">"" when it is about the whole PC.</param>
/// <param name="Kind">normal, shift, muted, trusted, stutter, fade, app, power or record.</param>
sealed record Lesson(string Key, string Game, string Kind, string Text, string Basis, int Level)
{
    public string App { get; init; } = "";       // the program an "app" lesson is about
    public DateTime Since { get; init; }         // when a "shift" happened
}

/// <summary>
/// Learns from the session history: what is normal for each game, which forecasts
/// come true, what changed for good, and what bad sessions have in common. It keeps
/// score of its own predictions and widens or narrows them to match. Nothing is
/// stored besides the history itself, so deleting a session also unlearns it.
/// </summary>
static class Learner
{
    /// <summary>The setting. Off: a plain median of the last sessions and the built-in rules.</summary>
    public static volatile bool Enabled = true;

    public const string Heat = "heatsoon", Vram = "vramsoon";

    sealed record Study(List<Lesson> Lessons, Width Width, bool PowerIsNormal);

    static volatile Study _study = new(new(), Width.Default, false);
    static int _running, _again;

    /// <summary>Goes through the whole history again on a worker thread.</summary>
    public static void StudySoon()
    {
        Volatile.Write(ref _again, 1);
        if (Interlocked.Exchange(ref _running, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                while (Interlocked.Exchange(ref _again, 0) == 1) StudyNow(History.Snapshot());
            }
            catch (Exception ex) { Log.Write("Learning failed: " + ex); }
            finally { Volatile.Write(ref _running, 0); }
            if (Volatile.Read(ref _again) == 1) StudySoon();
        });
    }

    public static List<Lesson> StudyNow(List<SessionRecord> all)
    {
        var sw = Stopwatch.StartNew();
        var lessons = Lessons(all);
        _study = new Study(lessons, WidthFrom(all), PowerIsNormal(all));
        Log.Write($"learned {lessons.Count} things from {all.Count} sessions in {sw.ElapsedMilliseconds} ms");
        return lessons;
    }

    /// <summary>This card runs into its power limit in most sessions, so doing it again is no news.</summary>
    public static bool PowerLimitIsNormal => Enabled && _study.PowerIsNormal;

    // ------------------------------------------------------------ one game

    /// <param name="like">Looks only at sessions before this one, on the same parts. Null: everything up to now.</param>
    public static Knowledge For(string key, string game, SessionRecord? like = null)
    {
        if (!Enabled) return new Knowledge { Base = History.BaselineFor(key) };
        var all = Usable(History.Snapshot(), like);
        return About(all, all.Where(r => Same(r.Exe, key)).ToList(), game, _study.Width);
    }

    static Knowledge About(List<SessionRecord> all, List<SessionRecord> mine, string game, Width width)
    {
        float normalStutter = NormalStutter(Variant(mine, game));
        return new Knowledge
        {
            Base = NormalFor(mine, game, width),
            StutterAlarm = AlarmFor(normalStutter),
            Forecasts = new[] { Heat, Vram }.ToDictionary(k => k, k => TrustIn(all, mine, k)),
            Fade = FadeOf(Variant(mine, game)),
        };
    }

    static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Real sessions on the parts in the PC, oldest first.</summary>
    static List<SessionRecord> Usable(List<SessionRecord> all, SessionRecord? like = null) =>
        all.Where(r => r.Kind == "session" && r.Seconds >= 120 && r.Avg > 0
                       && (like == null ? History.SamePc(r) : r.Start < like.Start && History.SameParts(r, like.Cpu, like.Gpu)))
           .OrderBy(r => r.Start).ToList();

    /// <summary>Sessions under the same window name when there are any: Minecraft modpacks share a key but not a frame rate.</summary>
    static List<SessionRecord> Variant(List<SessionRecord> mine, string game)
    {
        var same = mine.Where(r => r.Game == game).ToList();
        return same.Count > 0 ? same : mine;
    }

    // ---- the normal range

    const int Window = 24;                 // sessions looked back on
    const int Fair = 300;                  // seconds a session must last to be held against a prediction
    const float TypicalSpread = 0.3f;

    /// <summary>How many spreads the normal range reaches down and up.</summary>
    internal readonly record struct Width(float Down, float Up)
    {
        public static readonly Width Default = new(1.28f, 1.28f);
    }

    /// <summary>Expected average FPS (as a logarithm): long and recent sessions count most.</summary>
    static double Center(List<SessionRecord> before, string game)
    {
        var list = Variant(before, game);
        int from = Math.Max(0, list.Count - Window);
        var v = new List<(double x, double w)>();
        for (int i = from; i < list.Count; i++)
            v.Add((Math.Log(list[i].Avg), Math.Min(1, list[i].Seconds / 1200.0) * Math.Pow(0.5, (list.Count - 1 - i) / 6.0)));
        return WeightedMedian(v);
    }

    /// <summary>
    /// Replays the sessions of one game: each is predicted from the ones before it alone.
    /// Gives the misses (below 0: slower than predicted) in units of the spread expected at
    /// that moment, and the spread now. Sessions under five minutes are too much down to chance.
    /// </summary>
    static (List<(DateTime at, double miss)> scores, double spread) Replay(List<SessionRecord> mine)
    {
        var misses = new List<double>();
        var scores = new List<(DateTime, double)>();
        for (int i = Math.Max(1, mine.Count - Window); i < mine.Count; i++)
        {
            if (mine[i].Seconds < Fair) continue;
            double miss = Math.Log(mine[i].Avg) - Center(mine.GetRange(0, i), mine[i].Game);
            scores.Add((mine[i].Start, miss / Spread(misses)));
            misses.Add(Math.Abs(miss));
        }
        return (scores, Spread(misses));
    }

    /// <summary>How far off predictions for this game usually are, leaning on a typical value while there are few.</summary>
    static double Spread(List<double> misses)
    {
        double own = misses.Count == 0 ? 0 : 1.4826 * Median(misses);
        return Math.Max(0.03, Math.Sqrt((misses.Count * own * own + 4 * TypicalSpread * TypicalSpread) / (misses.Count + 4)));
    }

    static List<(DateTime at, double miss)> AllScores(List<SessionRecord> use) =>
        use.GroupBy(r => r.Exe, StringComparer.OrdinalIgnoreCase).SelectMany(g => Replay(g.ToList()).scores).OrderBy(x => x.at).ToList();

    /// <summary>
    /// How far the range must reach so that one session in ten ends up below it and one in ten
    /// above, going by how earlier predictions turned out. This is where it corrects itself.
    /// </summary>
    internal static Width WidthFrom(List<SessionRecord> all) => WidthOf(AllScores(Usable(all)).Select(x => x.miss));

    static Width WidthOf(IEnumerable<double> scores)
    {
        var misses = scores.TakeLast(200).ToList();
        if (misses.Count < 20) return Width.Default;
        return new Width(Reach(misses.Select(x => -x)), Reach(misses));

        static float Reach(IEnumerable<double> side)
        {
            var v = side.OrderBy(x => x).ToList();
            return (float)Math.Clamp(v[Math.Min(v.Count - 1, (int)Math.Ceiling((v.Count + 1) * 0.9) - 1)], 0.8, 3);
        }
    }

    static Baseline? NormalFor(List<SessionRecord> mine, string game, Width width)
    {
        if (mine.Count == 0) return null;
        double mid = Center(mine, game), spread = Replay(mine).spread;
        var recent = Variant(mine, game).TakeLast(8).ToList();
        return new Baseline(mine.Count, (float)Math.Exp(mid), MedianOf(recent.Select(r => r.Low1)),
            MedianOf(recent.Select(r => r.MaxCpuTemp)), MedianOf(recent.Select(r => r.MaxGpuTemp)))
        {
            Lo = (float)Math.Exp(mid - width.Down * spread), Hi = (float)Math.Exp(mid + width.Up * spread),
            StuttersPerMin = NormalStutter(Variant(mine, game)),
        };
    }

    // ---- stutters

    static float PerMin(SessionRecord r) => r.Seconds > 0 ? r.Stutters * 60f / r.Seconds : 0;

    /// <summary>Stutters a minute that are normal, or -1 with fewer than three sessions to go by.</summary>
    static float NormalStutter(List<SessionRecord> list)
    {
        var recent = list.Where(r => r.Seconds >= 300).TakeLast(8).Select(PerMin).ToList();
        return recent.Count < 3 ? -1 : MedianOf(recent);
    }

    /// <summary>The smallest number in 10 seconds that chance alone would give in under 2% of cases.</summary>
    internal static int AlarmFor(float perMin)
    {
        if (perMin <= 0) return 3;
        double mean = Math.Min(perMin, 60) / 6.0, term = Math.Exp(-mean), below = term;
        int k = 1;
        while (1 - below >= 0.02 && k < 12) { term *= mean / k; below += term; k++; }
        return Math.Clamp(k, 3, 12);
    }

    // ---- forecasts

    static readonly ConditionalWeakTable<SessionRecord, Dictionary<string, int[]>> FromEvents = new();
    static readonly Regex Time = new(@"^(\d+):(\d\d)  ", RegexOptions.Compiled);
    static readonly Regex HeatTarget = new(@"now · (\d+)°", RegexOptions.Compiled);

    /// <summary>Forecasts made and come true in one session. Sessions from before 1.8 are read from their timeline.</summary>
    static (float fired, float hits) Outcome(SessionRecord r, string kind)
    {
        if (r.Forecasts != null)
            return r.Forecasts.TryGetValue(kind, out var f) && f is { Length: 2 } ? (f[0], f[1]) : (0, 0);
        var old = FromEvents.GetValue(r, ReadEvents);
        // Half weight: the timeline does not say for certain whether a forecast came true.
        return old.TryGetValue(kind, out var o) ? (o[0] / 2f, o[1] / 2f) : (0, 0);
    }

    static Dictionary<string, int[]> ReadEvents(SessionRecord r)
    {
        const int Within = 600;
        var result = new Dictionary<string, int[]> { [Heat] = new int[2], [Vram] = new int[2] };
        var timed = new List<(int sec, string text)>();
        foreach (string e in r.Events ?? new())
            if (Time.Match(e) is { Success: true } m && int.TryParse(m.Groups[1].Value, out int min))
                timed.Add((min * 60 + int.Parse(m.Groups[2].Value), e));
        foreach (var (sec, text) in timed)
        {
            bool Follows(params string[] what) => timed.Any(x => x.sec > sec && x.sec <= sec + Within && what.Any(x.text.Contains));
            if (text.Contains("  CPU heating up"))
            {
                float target = HeatTarget.Match(text) is { Success: true } m ? float.Parse(m.Groups[1].Value) : 90;
                result[Heat][0]++;
                if (r.MaxCpuTemp >= target || Follows("CPU running hot", "CPU is throttling", "(CPU thermal)")) result[Heat][1]++;
            }
            else if (text.Contains("  Video memory filling up"))
            {
                result[Vram][0]++;
                if (Follows("Video memory full")) result[Vram][1]++;
            }
        }
        return result;
    }

    static (float fired, float hits) Tally(List<SessionRecord> list, string kind, float halfLife)
    {
        float fired = 0, hits = 0;
        for (int i = 0; i < list.Count; i++)
        {
            var (f, h) = Outcome(list[i], kind);
            if (f <= 0) continue;
            float w = MathF.Pow(0.5f, (list.Count - 1 - i) / halfLife);
            // One long session full of the same warning is one piece of evidence more than it is fifty.
            float cap = f > 8 ? 8 / f : 1;
            fired += w * cap * f;
            hits += w * cap * h;
        }
        return (fired, hits);
    }

    static Trust TrustIn(List<SessionRecord> all, List<SessionRecord> mine, string kind)
    {
        var (gf, gh) = Tally(all, kind, 40);
        var (f, h) = Tally(mine, kind, 10);
        return new Trust(f, h, (gh + 1.5f) / (gf + 3)); // even odds until there is something to go by
    }

    // ---- long sessions

    const int FadeStep = 30;

    /// <summary>
    /// The first half hour from which the frame rate sits at least 10% below the start of the
    /// session in nearly every long session. Needs three sessions that got that far.
    /// </summary>
    internal static (int Min, float Loss) FadeOf(List<SessionRecord> list)
    {
        var curves = list.Where(r => r.Curve is { Count: >= 8 } && r.CurveSec > 0 && r.Curve.Count * r.CurveSec >= 45 * 60).TakeLast(12).ToList();
        if (curves.Count < 3) return default;
        for (int min = FadeStep; min <= 360; min += FadeStep)
        {
            var change = new List<double>();
            foreach (var r in curves)
            {
                double start = Part(r, 3, 25), later = Part(r, min, min + FadeStep);
                if (start > 0 && later > 0) change.Add(later / start - 1);
            }
            if (change.Count < 3) return default;
            double mid = Median(change);
            if (mid <= -0.10 && change.Count(c => c < -0.03) >= change.Count * 0.8) return (min, (float)(-mid * 100));
        }
        return default;

        static double Part(SessionRecord r, int fromMin, int toMin)
        {
            var part = new List<double>();
            for (int i = 0; i < r.Curve!.Count; i++)
                if ((i + 0.5) * r.CurveSec / 60 is double at && at >= fromMin && at < toMin && r.Curve[i] > 0) part.Add(r.Curve[i]);
            return part.Count == 0 ? 0 : Median(part);
        }
    }

    // ------------------------------------------------------------ everything

    internal static List<Lesson> Lessons(List<SessionRecord> all)
    {
        var use = Usable(all);
        var lessons = new List<Lesson>();
        var width = WidthFrom(all);
        var games = use.GroupBy(r => r.Exe, StringComparer.OrdinalIgnoreCase).Select(g => g.ToList())
                       .Where(g => g.Count >= 3).OrderByDescending(g => g.Sum(r => (long)r.Seconds)).ToList();

        // About the PC.
        var scores = AllScores(use).Select(x => x.miss).ToList();
        int from = Math.Max(0, scores.Count - 40), judged = scores.Count - from;
        if (judged >= 10)
        {
            int inside = Enumerable.Range(from, judged).Count(i => { var w = WidthOf(scores.Take(i)); return scores[i] >= -w.Down && scores[i] <= w.Up; });
            lessons.Add(new Lesson("", "", "record", $"Its FPS ranges were right for {inside} of the last {judged} sessions (aim: 4 in 5)",
                "Each judged only by what was known before it", 0));
        }
        lessons.AddRange(Apps(use));
        if (PowerIsNormal(all))
            lessons.Add(new Lesson("", "", "power", "This graphics card runs into its power limit in most sessions, so that no longer pops up",
                "The last 12 sessions. Still on the timeline", 0));

        // About each game. A pattern has to survive being looked for this many times.
        var tests = games.Sum(g => Variant(g, g[^1].Game).Count(r => r.Seconds >= 300) >= MinShift ? Metrics.Length : 0);
        foreach (var mine in games)
        {
            string key = mine[^1].Exe, game = mine[^1].Game;
            var know = About(use, mine, game, width);
            var variant = Variant(mine, game);
            string name = games.Count(g => g[^1].Game == game) > 1 ? $"{game} ({key})" : game; // two games made with one engine
            Lesson New(string kind, string text, string basis, int level) => new(key, name, kind, text, basis, level);

            if (know.Base is { } b)
                lessons.Add(New("normal", $"{b.Lo:0} to {b.Hi:0} FPS is the normal range, around {b.Avg:0} the most likely", $"{variant.Count} session{(variant.Count == 1 ? "" : "s")}. Long and recent ones count most", 0));
            if (know.Base is { StuttersPerMin: > 0 } sb && know.StutterAlarm > 3)
                lessons.Add(New("stutter", $"{sb.StuttersPerMin:0.#} stutters a minute are normal here, so alerts start at {know.StutterAlarm} in 10 s", "The last sessions of 5 minutes or more", 0));
            foreach (var (kind, title) in new[] { (Heat, "CPU heating up"), (Vram, "Video memory filling up") })
            {
                var trust = know.Forecasts[kind];
                int fired = 0, hits = 0;
                foreach (var r in mine)
                {
                    var (f, h) = Outcome(r, kind);
                    float scale = r.Forecasts == null ? 2 : 1;
                    fired += (int)(f * scale); hits += (int)(h * scale);
                }
                if (fired < 3) continue;
                string basis = $"Right {hits} of {fired} times";
                if (trust.Muted())
                    lessons.Add(New("muted", $"“{title}” has mostly been wrong here, so it no longer pops up", basis + ". Still on the timeline, returns once it is right again", 0));
                else if (trust.Rate() >= 0.5f)
                    lessons.Add(New("trusted", $"“{title}” is usually right here", basis, 0));
            }
            if (know.Fade.Min > 0)
                lessons.Add(New("fade", $"FPS sags by about {know.Fade.Loss:0}% after {Hours(know.Fade.Min)}", "Most long sessions. A restart may bring it back", 1));
            lessons.AddRange(Shifts(variant, tests, New));
        }
        return lessons;
    }

    internal static string Hours(int min) => min < 60 ? $"{min} min" : min % 60 == 0 ? $"{min / 60} h" : $"{min / 60}½ h";

    static bool PowerIsNormal(List<SessionRecord> all)
    {
        var last = Usable(all).Where(r => r.Seconds >= 300).TakeLast(12).ToList();
        return last.Count >= 6 && last.Count(r => r.ThrottleSeconds >= 10 && r.ThrottleWhat == "GPU power limit") * 2 >= last.Count;
    }

    // ---- lasting changes

    const int MinShift = 10;

    static readonly (string name, Func<SessionRecord, float> pick, bool ratio, float least, int bad, string unit)[] Metrics =
    {
        ("Average FPS", r => r.Avg, true, 0.10f, -1, ""),
        ("The 1% low", r => r.Low1, true, 0.15f, -1, " FPS"),
        ("The GPU's peak temperature", r => r.MaxGpuTemp, false, 5, 1, "°"),
        ("The CPU's peak temperature", r => r.MaxCpuTemp, false, 7, 1, "°"),
    };

    /// <summary>
    /// Looks for a moment after which a game ran differently for good. Shuffling the sessions
    /// shows how big a difference chance alone would produce; only clearly bigger ones count.
    /// </summary>
    static IEnumerable<Lesson> Shifts(List<SessionRecord> list, int tests, Func<string, string, string, int, Lesson> make)
    {
        var long5 = list.Where(r => r.Seconds >= 300).TakeLast(40).ToList();
        foreach (var (name, pick, ratio, least, bad, unit) in Metrics)
        {
            var s = long5.Where(r => pick(r) > 0).ToList();
            if (s.Count < MinShift) continue;
            var x = s.Select(r => (double)pick(r)).ToArray();
            var (split, p) = Split(x);
            if (split < 0 || p * tests >= 0.05) continue;
            double before = Median(x.Take(split).ToList()), after = Median(x.Skip(split).ToList());
            double change = ratio ? after / before - 1 : after - before;
            if (Math.Abs(change) < least) continue;
            bool worse = Math.Sign(change) == bad;
            string with = Changed(s[split - 1], s[split]);
            yield return make("shift",
                $"{name} is {after:0}{unit} since {s[split].Start:d MMM}, {before:0}{unit} before" + (with.Length > 0 ? $". Changed at the same time: {with}" : ""),
                $"{split} sessions before, {x.Length - split} after" + (worse && unit == "°" && with.Length == 0 ? ". Dust, a warmer room or fan settings?" : ""),
                worse ? 1 : 0) with { Since = s[split].Start };
        }
    }

    static string Changed(SessionRecord a, SessionRecord b)
    {
        var what = new List<string>();
        void Look(string name, string x, string y) { if (x.Length > 0 && y.Length > 0 && x != y) what.Add($"{name} {x} → {y}"); }
        Look("graphics driver", a.Driver, b.Driver);
        Look("game version", a.GameVersion, b.GameVersion);
        Look("Windows", a.Windows, b.Windows);
        Look("NotchHUD", a.App, b.App);
        return string.Join(", ", what);
    }

    /// <summary>The best place to cut a series in two, and the chance of a cut this clean in shuffled data.</summary>
    internal static (int split, double p) Split(double[] x)
    {
        const int Side = 4, Rounds = 4000;
        int n = x.Length;
        if (n < 2 * Side) return (-1, 1);
        var rank = Ranks(x);
        var (at, best) = Best(rank);
        var rnd = new Random(n * 7919);
        int asGood = 0;
        for (int i = 0; i < Rounds; i++)
        {
            Shuffle(rank, rnd);
            if (Best(rank).z >= best - 1e-9) asGood++;
        }
        return (at, (asGood + 1.0) / (Rounds + 1));

        static (int at, double z) Best(double[] r)
        {
            int n = r.Length, at = -1;
            double sum = 0, z = -1;
            for (int i = 1; i <= n - Side; i++)
            {
                sum += r[i - 1];
                if (i < Side) continue;
                double d = Math.Abs(sum - i * (n + 1) / 2.0) / Math.Sqrt(i * (double)(n - i) * (n + 1) / 12);
                if (d > z) (at, z) = (i, d);
            }
            return (at, z);
        }
    }

    // ---- programs that go with bad sessions

    static readonly Regex Busy = new(@"(?:Background load · (?<n>.+?) is using|Optimizer · (?<n>.+?) was busy|· (?<n>[^·]+?) (?:was busy|is busy in the background|is running in the background)$)", RegexOptions.Compiled);
    const string LowMemory = "\nmemory";

    static HashSet<string> Around(SessionRecord r)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (r.Busy != null)
        {
            foreach (var (name, sec) in r.Busy) if (sec >= 60 || sec * 20 >= r.Seconds) set.Add(name);
            if (r.LowMemorySeconds >= 60) set.Add(LowMemory);
            return set;
        }
        foreach (string e in r.Events ?? new())
        {
            if (Busy.Match(e) is { Success: true } m) set.Add(m.Groups["n"].Value.Trim());
            if (e.Contains("system memory is nearly full") || e.Contains("  Memory nearly full")) set.Add(LowMemory);
        }
        return set;
    }

    /// <summary>
    /// Compares sessions in which a program was busy with others of the same game. The labels are
    /// shuffled within each game to see what chance does. It shows what goes together, not why.
    /// </summary>
    static IEnumerable<Lesson> Apps(List<SessionRecord> use)
    {
        const int Rounds = 4000, Least = 5;
        // Only sessions that recorded what else was going on, of games played often enough to have a normal.
        var groups = use.Where(r => r.Seconds >= 300 && (r.Busy != null || r.Events is { Count: > 0 }))
            .GroupBy(r => (r.Exe.ToLowerInvariant(), r.Game)).Select(g => g.ToList()).Where(g => g.Count >= 3)
            .Select(g => g.Select(r => (r, with: Around(r))).ToList()).ToList();
        var names = groups.SelectMany(g => g).SelectMany(x => x.with).GroupBy(n => n, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() >= Least).Select(g => g.Key).ToList();
        (string text, Func<SessionRecord, double> value)[] outcomes =
        {
            ("average FPS", r => Math.Log(Math.Max(1, r.Avg))),
            ("the 1% low", r => Math.Log(Math.Max(1, r.Low1))),
        };
        foreach (string name in names)
        {
            var mixed = groups.Where(g => g.Any(x => x.with.Contains(name)) && g.Any(x => !x.with.Contains(name))).ToList();
            int inside = mixed.Sum(g => g.Count(x => x.with.Contains(name))), outside = mixed.Sum(g => g.Count) - inside;
            if (inside < Least || outside < Least) continue;
            foreach (var (what, value) in outcomes)
            {
                var rest = mixed.Select(g => { double mid = Median(g.Select(x => value(x.r)).ToList()); return g.Select(x => value(x.r) - mid).ToArray(); }).ToList();
                var tag = mixed.Select(g => g.Select(x => x.with.Contains(name)).ToArray()).ToList();
                double real = Gap(rest, tag);
                double percent = (Math.Exp(real) - 1) * 100;
                if (percent > -8) continue; // only what costs something is worth telling
                var rnd = new Random(name.Length * 31 + inside);
                int asBad = 0;
                for (int i = 0; i < Rounds; i++)
                {
                    foreach (var r in rest) Shuffle(r, rnd);
                    if (Gap(rest, tag) <= real + 1e-12) asBad++;
                }
                if ((asBad + 1.0) / (Rounds + 1) * names.Count * outcomes.Length >= 0.02) continue; // strict: it names a program
                bool memory = name == LowMemory;
                yield return new Lesson("", "", "app",
                    (memory ? "When system memory runs full" : $"When {name} is busy") + $", {what} is about {-percent:0}% lower than usual",
                    $"{inside} sessions with it, {outside} without. Linked, but not proven to be the cause", 1) { App = memory ? "" : name };
                break;
            }
        }

        static double Gap(List<double[]> rest, List<bool[]> tag)
        {
            var a = new List<double>(); var b = new List<double>();
            for (int g = 0; g < rest.Count; g++)
                for (int i = 0; i < rest[g].Length; i++) (tag[g][i] ? a : b).Add(rest[g][i]);
            return Median(a) - Median(b);
        }
    }

    // ------------------------------------------------------------ using it

    /// <summary>Lines for the pre-flight check: what earlier sessions of this game warn about.</summary>
    public static List<Check> Preflight(string key, string game)
    {
        var list = new List<Check>();
        if (!Enabled)
        {
            if (History.Drift(key) is { } drift) list.Add(drift);
            return list;
        }
        var lessons = _study.Lessons;
        var played = Usable(History.Snapshot()).Where(r => Same(r.Exe, key)).ToList();
        foreach (var l in lessons.Where(l => l.Kind == "shift" && l.Level > 0 && Same(l.Key, key) && (l.Game == game || l.Game.StartsWith(game + " ("))))
            if (played.Count(r => r.Start >= l.Since) <= 10) { list.Add(new Check(false, l.Text)); break; } // after ten sessions it is no news
        var apps = lessons.Where(l => l.Kind == "app" && l.App.Length > 0).ToList();
        if (apps.Count > 0)
        {
            var running = Processes.All().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (apps.FirstOrDefault(l => running.Contains(l.App)) is { } app) list.Add(new Check(false, $"{app.App} is running. With it busy, {app.Text[(app.Text.IndexOf(", ") + 2)..]}"));
        }
        return list;
    }

    /// <summary>How a finished session compares with what was normal for the game at that point.</summary>
    public static List<(string text, int level)> Compare(SessionRecord r)
    {
        var why = new List<(string, int)>();
        if (r.Avg <= 0 || r.Kind != "session" || For(r.Exe, r.Game, r).Base is not { } b) return why;
        string range = $"{b.Lo:0} to {b.Hi:0} FPS";
        float d = (r.Avg - b.Avg) / b.Avg * 100f;
        if (b.Lo > 0 && r.Seconds < Fair) why.Add(($"FPS averaged {r.Avg:0}, where {range} is normal for this game. Under five minutes is too short to judge.", 0));
        else if (b.Lo <= 0) why.Add(($"FPS was {Math.Abs(d):0}% {(d < 0 ? "below" : "above")} your usual {b.Avg:0} in this game.", d <= -12 ? 2 : 0));
        else if (r.Avg < b.Lo) why.Add(($"FPS was unusually low: {r.Avg:0} on average, where {range} is normal for this game.", 2));
        else if (r.Avg > b.Hi) why.Add(($"FPS was unusually high: {r.Avg:0} on average, where {range} is normal for this game.", 0));
        else why.Add(($"FPS was in the normal range for this game ({range}).", 0));

        if (b.StuttersPerMin >= 0 && r.Seconds >= 300 && PerMin(r) >= 1 && PerMin(r) > b.StuttersPerMin * 2 + 1)
            why.Add(($"More stutters than usual: {PerMin(r):0.#} a minute, normally {b.StuttersPerMin:0.#}.", 2));
        if (b.Sessions >= 3 && b.MaxGpu > 0 && r.MaxGpuTemp >= b.MaxGpu + 6)
            why.Add(($"The GPU got {r.MaxGpuTemp - b.MaxGpu:0}° hotter than it usually does in this game.", 1));
        if (b.Sessions >= 3 && b.MaxCpu > 0 && r.MaxCpuTemp >= b.MaxCpu + 8)
            why.Add(($"The CPU got {r.MaxCpuTemp - b.MaxCpu:0}° hotter than it usually does in this game.", 1));
        return why;
    }

    // ------------------------------------------------------------ arithmetic

    static double Median(List<double> v)
    {
        if (v.Count == 0) return 0;
        var s = v.ToArray();
        Array.Sort(s);
        return s.Length % 2 == 1 ? s[s.Length / 2] : (s[s.Length / 2 - 1] + s[s.Length / 2]) / 2;
    }

    static float MedianOf(IEnumerable<float> v) => (float)Median(v.Select(x => (double)x).ToList());

    static double WeightedMedian(List<(double x, double w)> v)
    {
        v.Sort((a, b) => a.x.CompareTo(b.x));
        double half = v.Sum(t => t.w) / 2, sum = 0;
        foreach (var (x, w) in v)
            if ((sum += w) >= half) return x;
        return v[^1].x;
    }

    static double[] Ranks(double[] x)
    {
        var order = Enumerable.Range(0, x.Length).OrderBy(i => x[i]).ToArray();
        var rank = new double[x.Length];
        for (int i = 0; i < order.Length;)
        {
            int j = i;
            while (j + 1 < order.Length && x[order[j + 1]] == x[order[i]]) j++;
            for (int k = i; k <= j; k++) rank[order[k]] = (i + j) / 2.0 + 1; // equal values share their rank
            i = j + 1;
        }
        return rank;
    }

    static void Shuffle(double[] v, Random rnd)
    {
        for (int i = v.Length - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (v[i], v[j]) = (v[j], v[i]);
        }
    }
}
