namespace NotchHUD;

/// <param name="Weight">How far out of the ordinary it was; the largest comes first.</param>
public sealed record Oddity(string Text, string Key, float Weight);

/// <summary>A stutter, or several close together.</summary>
public sealed record Moment(int Row, int Rows, int Stutters, int Worst, List<Oddity> Findings)
{
    public string Cause => Findings.Count > 0 ? Findings[0].Text : "Nothing outside the game stood out";
}

/// <summary>Goes through a recording: where the stutters are, and what was different from the calm seconds around each.</summary>
static class Replay
{
    /// <summary>Seconds with a stutter or a long frame, those next to each other as one.</summary>
    public static List<Moment> Moments(Recording r, int most = 400)
    {
        var list = new List<Moment>();
        for (int i = 0; i < r.Count; i++)
        {
            if (!Bad(r, i)) continue;
            int from = i, stutters = 0, worst = 0;
            for (; i < r.Count && i - from < 8 && Bad(r, i); i++) { stutters += r.Value("stutters", i); worst = Math.Max(worst, r.Value("worst", i)); }
            list.Add(new Moment(from, i - from, stutters, worst, new()));
            i--;
        }
        // The worst ones when there are too many to go through, in the order they happened.
        if (list.Count > most) list = list.OrderByDescending(m => m.Worst).Take(most).OrderBy(m => m.Row).ToList();
        return list.Select(m => m with { Findings = Explain(r, m.Row, m.Rows) }).ToList();
    }

    static bool Bad(Recording r, int i) => r.Value("stutters", i) > 0 && !r.Phases.ContainsKey(i);

    /// <summary>What was different in these seconds from the calm ones within two minutes.</summary>
    public static List<Oddity> Explain(Recording r, int row, int rows)
    {
        var found = new List<Oddity>();
        var calm = new List<int>();
        for (int i = Math.Max(0, row - 120); i < Math.Min(r.Count, row + rows + 120); i++)
            if ((i < row - 1 || i > row + rows) && r.Value("stutters", i) == 0 && !r.Phases.ContainsKey(i)) calm.Add(i);
        // Measuring and drawing are up to a second apart, so the second before counts too.
        var here = Enumerable.Range(Math.Max(0, row - 1), Math.Min(r.Count, row + rows) - Math.Max(0, row - 1)).ToList();
        int Peak(string c) => here.Max(i => r.Value(c, i));
        float Usual(string c) => calm.Count == 0 ? 0 : Typical(calm.Select(i => (float)r.Value(c, i)));
        float Often(string c, int level) => calm.Count == 0 ? 0 : calm.Count(i => r.Value(c, i) >= level) / (float)calm.Count;
        void Add(string key, string text, float weight) => found.Add(new Oddity(text, key, weight));

        int pause = Peak("pause");
        // Next to a much longer frame a short stop explains only a part of it.
        if (pause >= Detective.JavaMs && pause >= Usual("pause") * 1.6f) Add("java", $"Java stopped the game for {pause} ms to tidy up its memory", 1 + 2.5f * Math.Min(1, pause / (float)Math.Max(1, Peak("worst"))) + pause / 60f);

        int shaders = Peak("shaders");
        if (shaders >= Detective.JavaMs && shaders >= Usual("shaders") * 2) Add("shaders", $"The game compiled shaders for {shaders} ms", 1 + 2.5f * Math.Min(1, shaders / (float)Math.Max(1, Peak("worst"))) + Math.Min(3, shaders / 100f));

        foreach (string name in here.SelectMany(i => r.Started.GetValueOrDefault(i, Array.Empty<int>())).Distinct().Where(n => n < r.Names.Count).Select(n => r.Names[n]))
            Add("start", $"{name} started", 3);

        // A program that did far more than it does in the calm seconds.
        var cpu = new Dictionary<string, float>(); var disk = new Dictionary<string, float>();
        foreach (var p in here.SelectMany(i => r[i].Programs)) { cpu[p.Name] = Math.Max(cpu.GetValueOrDefault(p.Name), p.Cpu); disk[p.Name] = Math.Max(disk.GetValueOrDefault(p.Name), p.Disk); }
        if (cpu.Count > 0)
        {
            var before = calm.Take(240).Select(i => r[i].Programs).ToList();
            float Then(string n, Func<Doing, float> what) => before.Count == 0 ? 0 : Typical(before.Select(l => l.Where(p => p.Name == n).Select(what).FirstOrDefault()));
            foreach (var (n, v) in cpu) if (v >= 4 && v >= Then(n, p => p.Cpu) * 2.5f + 2) Add("program", $"{n} was busy: {v:0}% of the processor", 1 + v / 5);
            foreach (var (n, v) in disk) if (v >= 25 && v >= Then(n, p => p.Disk) * 2.5f + 10) Add("disk2", $"{n} used the disk: {v:0} MB in a second", 1.5f + v / 100);
        }

        int d = Peak("driver");
        if (d >= 20 && d >= Usual("driver") * 2 + 8) Add("driver", (r.Driver.Length > 0 ? $"A driver held a processor core ({d}%), most likely {r.Driver}" : $"A driver held a processor core ({d}%)"), 1.5f + d / 20f);
        int read = Peak("disk");
        if (read >= 2 && read >= Usual("disk") * 3 + 1) Add("disk", $"The game read {read} MB from the disk", 1.5f + Math.Min(3, read / 60f));
        int own = here.Max(r.Own);
        float ownUsual = calm.Count == 0 ? own : Typical(calm.Select(i => (float)r.Own(i)));
        if (own >= ownUsual * 1.5f + 5) Add("burst", $"The game had a burst of work: {own}% of the processor, usually {ownUsual:0}%", 1.3f + Math.Min(1, own / Math.Max(1, ownUsual) / 6));
        if (Peak("vram") >= 95 && Often("vram", 95) < 0.6f) Add("vram", $"Video memory was full ({Peak("vram")}%)", 2.5f);
        if (Peak("ram") >= 92 && Often("ram", 92) < 0.6f) Add("ram", $"The PC's memory was nearly full ({Peak("ram")}%)", 2.5f);
        if (Peak("core") >= 97 && Often("core", 97) < 0.4f) Add("core", "One processor core was at its limit", 1.2f);
        int clock = here.Min(i => r.Value("clock", i));
        float usualClock = Usual("clock");
        if (clock > 0 && usualClock > 0 && clock < usualClock * 0.8f) Add("clock", $"The processor slowed down to {clock / 1000f:0.0} GHz", 2);
        int gpu = here.Min(i => r.Value("gpu", i));
        float usualGpu = Usual("gpu");
        if (found.Count == 0 && usualGpu >= 60 && gpu < usualGpu * 0.6f) Add("wait", $"The graphics card had nothing to do for a moment ({gpu}%): it waited for the game", 0.5f);
        return found.OrderByDescending(f => f.Weight).Take(4).ToList();
    }

    /// <summary>The reasons in families small enough in number to tell apart at a glance. The last one is for stutters without any.</summary>
    public static readonly string[] Families = { "Java", "Compiling shaders", "Burst of work", "Loading from the disk", "Other programs", "Full memory", "Processor and drivers", "No clear reason" };

    public static int FamilyOf(Moment m) => (m.Findings.Count > 0 ? m.Findings[0].Key : "") switch
    {
        "java" => 0, "shaders" => 1, "burst" => 2, "disk" => 3, "start" or "program" or "disk2" => 4, "vram" or "ram" => 5, "driver" or "core" or "clock" => 6, _ => 7,
    };

    /// <summary>How many of the moments belong to each family.</summary>
    public static int[] Count(List<Moment> moments)
    {
        var n = new int[Families.Length];
        foreach (var m in moments) n[FamilyOf(m)]++;
        return n;
    }

    static float Typical(IEnumerable<float> v) { var s = v.Order().ToList(); return s.Count == 0 ? 0 : s[s.Count / 2]; }

    static readonly Dictionary<string, string> Kinds = new()
    {
        ["java"] = "Java tidying up its memory", ["start"] = "a program that started", ["program"] = "a busy background program", ["disk2"] = "another program using the disk", ["driver"] = "a driver",
        ["disk"] = "the game reading from the disk", ["vram"] = "full video memory", ["ram"] = "nearly full memory", ["core"] = "one processor core at its limit", ["clock"] = "the processor slowing down", ["shaders"] = "the game compiling shaders", ["burst"] = "a burst of work in the game itself", ["wait"] = "the graphics card waiting for the game",
    };

    /// <summary>
    /// The whole session in a sentence. What comes with stutters only counts when it is clearly rarer in calm
    /// seconds: something that goes on all the time comes with every stutter without causing one.
    /// </summary>
    public static string Summary(Recording r, List<Moment> moments)
    {
        if (moments.Count == 0) return "No stutters in this session";
        int minutes = Math.Max(1, r.Count / 60);
        string head = $"{moments.Sum(m => m.Stutters)} stutters in {minutes} min";
        if (moments.Count < 4) return head;
        // The same question put to calm seconds, to see how often the answer would come up anyway.
        var rnd = new Random(7);
        var calm = Enumerable.Range(0, r.Count).Where(i => r.Value("stutters", i) == 0 && !r.Phases.ContainsKey(i) && r.Value("stutters", i + 1) == 0 && r.Value("stutters", i - 1) == 0).ToList();
        var sample = Enumerable.Range(0, Math.Min(150, calm.Count)).Select(_ => Explain(r, calm[rnd.Next(calm.Count)], 1)).ToList();
        string best = "";
        double most = 0;
        foreach (var (key, name) in Kinds)
        {
            double with = moments.Count(m => m.Findings.Any(f => f.Key == key)) / (double)moments.Count;
            double without = sample.Count == 0 ? 0 : sample.Count(s => s.Any(f => f.Key == key)) / (double)sample.Count;
            if (with < 0.15 || with < without * 2 + 0.05 || with - without <= most) continue;
            most = with - without;
            best = $"{with * 100:0}% came together with {name}" + (sample.Count >= 50 ? $", which goes on in {without * 100:0}% of the calm seconds" : "");
        }
        return best.Length > 0 ? $"{head}. {best}" : $"{head}. Nothing outside the game comes with them more often than by chance, so they most likely come from the game itself";
    }
}
