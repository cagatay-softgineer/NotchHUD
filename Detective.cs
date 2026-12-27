using System.Numerics;

namespace NotchHUD;

/// <param name="Lift">How many times as often stutters came while it was going on.</param>
/// <param name="Share">Percent of the stutters it accounts for, beyond what would have come anyway.</param>
/// <param name="Unsure">Went on nearly the whole time, so there was nothing to compare it with.</param>
/// <param name="Maybe">Most stutters came with it, but the session is too short to rule out chance.</param>
/// <param name="Also">What the stutters go together with that came without the first cause, or "".</param>
readonly record struct Clue(string Cause, float Lift, int Share, string Unsure, string Also = "", int AlsoShare = 0, string Maybe = "")
{
    public static readonly Clue None = new("", 0, 0, "");
}

/// <summary>
/// Finds out what stutters go together with. It notes for every second of gameplay whether there
/// was a stutter and what else was going on, then compares seconds with and without each condition.
/// A condition that is always there (full video memory on a small card) is not blamed for being
/// there, and one that merely overlaps by chance does not survive being slid along the session.
/// </summary>
sealed class Detective
{
    public const string Vram = "full video memory", Disk = "reading from the disk", Core = "one CPU core at its limit",
        Apps = "background apps", Memory = "low system memory", Throttle = "throttling", Loading = "the first minutes after loading",
        Timer = "background polling (stutters on a timer)", Java = "Java tidying up its memory", Drivers = "a driver holding a core", OtherDisk = "another program using the disk",
        Shaders = "compiling shaders", Burst = "a burst of work in the game itself";

    static readonly string[] Names = { Vram, Disk, Core, Apps, Memory, Throttle, Loading, Java, Drivers, OtherDisk, Shaders, Burst };

    /// <summary>A stop this long is a stutter by itself: a frame counts as one from 12 ms above the usual on.</summary>
    public const int JavaMs = 12;

    /// <summary>
    /// The game reads this much in a second. Little, but measured: in a recorded Minecraft session the seconds above
    /// it had three times as many stutters. A game that reads all the time is not blamed for it.
    /// </summary>
    const float DiskMBs = 1;

    const int HogEvery = 5; // the sensors look at background programs once in this many seconds

    readonly List<ushort> _on = new();     // per second of gameplay: a bit per condition
    readonly List<byte> _spikes = new();
    readonly Dictionary<string, int> _hogs = new(StringComparer.OrdinalIgnoreCase);
    int _total, _onTimer, _loadedAt;
    Clue _found = Clue.None;
    int _foundAt = -1;

    public int Seconds => _on.Count;
    public int Stutters => _total;

    /// <summary>Enough seconds and stutters to say something about their cause, or that there is none to be seen.</summary>
    public bool Enough => _on.Count >= 300 && _spikes.Count(s => s > 0) >= 8;

    /// <summary>A loading screen just ended: what follows is the game warming up again.</summary>
    public void Loaded() => _loadedAt = _on.Count;

    /// <summary>One second of gameplay. Loading screens, menus and cutscenes are left out.</summary>
    public void Add(int stutters, bool onTimer, Sensors m)
    {
        if (_on.Count >= 86_400) return;
        bool hog = m.HogPct >= 8;
        // Without the recorder only the load of the whole PC is known, and that can be another program's.
        Bursting = Work(float.IsNaN(m.OwnCpu) ? m.CpuLoad : m.OwnCpu) && !(hog && float.IsNaN(m.OwnCpu));
        int now = (m.VramPct >= 95 ? 1 : 0) | (m.DiskReadMBs >= DiskMBs ? 2 : 0) | (m.CpuMaxThread >= 97 ? 4 : 0) | (hog ? 8 : 0)
            | (m.RamPct >= 90 ? 16 : 0) | (m.CpuThrottle.Length > 0 || m.GpuThrottle == "thermal" ? 32 : 0)
            | (_on.Count - _loadedAt < 120 ? 64 : 0)
            | (m.JavaPauseMs >= JavaMs ? 128 : 0) | (m.DriverPct >= 25 ? 256 : 0) | (m.OtherDiskMBs >= 30 ? 512 : 0)
            | (m.ShaderMs >= JavaMs ? 1024 : 0) | (Bursting ? 2048 : 0);
        // The reading about background programs covers the seconds before it.
        if (hog)
            for (int i = Math.Max(0, _on.Count - HogEvery + 1); i < _on.Count; i++) _on[i] |= 8;
        _on.Add((ushort)now);
        _spikes.Add((byte)Math.Clamp(stutters, 0, 255));
        if (stutters <= 0) return;
        _total += stutters;
        if (onTimer) _onTimer += stutters;
        if (hog && m.HogName is { Length: > 0 } name && (_hogs.Count < 40 || _hogs.ContainsKey(name))) _hogs[name] = _hogs.GetValueOrDefault(name) + 1;
    }

    /// <summary>The game needed far more processor time in the last second than it usually does.</summary>
    public bool Bursting { get; private set; }

    readonly Queue<float> _work = new();
    readonly List<float> _sorted = new(); // the same numbers in order

    /// <summary>Half as much again as in the middle of the last five minutes, and five percent of the processor more.</summary>
    bool Work(float own)
    {
        if (float.IsNaN(own)) return false;
        own = Math.Clamp(own, 0, 100);
        bool burst = _sorted.Count >= 60 && _sorted[_sorted.Count / 2] is var usual && own >= usual * 1.5f + 5;
        _work.Enqueue(own);
        int at = _sorted.BinarySearch(own);
        _sorted.Insert(at < 0 ? ~at : at, own);
        if (_work.Count > 300) _sorted.RemoveAt(_sorted.BinarySearch(_work.Dequeue()));
        return burst;
    }

    /// <summary>The best explanation so far. Worked out again every half minute, or when asked for the final word.</summary>
    public Clue Find(bool final = false)
    {
        if (_foundAt >= 0 && (_on.Count == _foundAt || !final && _on.Count - _foundAt < 30)) return _found;
        _foundAt = _on.Count;
        return _found = Look();
    }

    Clue Look()
    {
        int n = _on.Count, hits = _spikes.Count(s => s > 0);
        if (_total >= 5 && _onTimer * 2 >= _total) return new Clue(Timer, 0, 100 * _onTimer / _total, "");
        if (hits < 8 || n < 300) return Clue.None;
        // Readings and frames are a second or so apart, so a condition also covers its neighbours.
        var on = new int[n];
        for (int i = 0; i < n; i++) on[i] = _on[i] | (i > 0 ? _on[i - 1] : 0) | (i < n - 1 ? _on[i + 1] : 0);
        var spikes = _spikes.Select(s => s > 0).ToArray();
        var (first, lift, share, unsure, maybe) = Best(on, spikes, hits);
        if (first < 0) return Clue.None with { Unsure = unsure, Maybe = maybe < 0 ? "" : Named(Names[maybe]) };
        var clue = new Clue(Named(Names[first]), lift, share, unsure);
        // The same question once more for the seconds that the first answer does not cover.
        var rest = Enumerable.Range(0, n).Where(i => (on[i] & 1 << first) == 0).ToArray();
        var (second, _, more, _, _) = Best(rest.Select(i => on[i]).ToArray(), rest.Select(i => spikes[i]).ToArray(), hits);
        return second < 0 ? clue : clue with { Also = Named(Names[second]), AlsoShare = more };
    }

    /// <summary>The condition that accounts for the most stutters, -1 when none does beyond chance.</summary>
    /// <param name="all">What the share is a share of.</param>
    static (int, float, int, string, int) Best(int[] on, bool[] spikes, int all)
    {
        int n = on.Length, hits = spikes.Count(s => s), best = -1, bestShare = 0;
        float bestLift = 0;
        string unsure = "";
        double most = 0, likely = 0;
        int maybe = -1;
        if (hits < 8 || n < 300) return (-1, 0, 0, "", -1);
        double least = hits == all ? 0.2 : 0.1; // the second answer explains what is left, so it can be smaller
        var hit = new Bits(n);
        for (int i = 0; i < n; i++) if (spikes[i]) hit.Set(i);
        for (int c = 0; c < Names.Length; c++)
        {
            var with = new Bits(2 * n);
            int seconds = 0;
            for (int i = 0; i < n; i++)
            {
                if ((on[i] & 1 << c) == 0) continue;
                with.Set(i); with.Set(i + n);
                seconds++;
            }
            if (seconds >= n * 0.9) { if (unsure.Length == 0) unsure = Names[c]; continue; }
            if (seconds < 10 || n - seconds < 30) continue;
            int inside = Bits.Common(hit, with, 0);
            if (inside < 5) continue;
            double rateIn = inside / (double)seconds, rateOut = (hits - inside + 0.5) / (n - seconds); // half a hit: never divide by none
            double lift = rateIn / rateOut, share = (inside - seconds * rateOut) / all;
            if (lift < 2 || share < least || share <= most) continue;

            // Slid along the session, the condition keeps its shape but loses any real link with the
            // stutters. By a few seconds it would still cover the same ones; short sessions have too little room to leave out more.
            int near = Math.Min(60, n / 60), span = n - 2 * near, rounds = Math.Min(600, span), asGood = 0;
            for (int k = 0; k < rounds; k++)
                if (Bits.Common(hit, with, near + (int)((long)k * span / rounds)) >= inside) asGood++;
            double chance = (asGood + 1.0) / (rounds + 1);
            if (chance > 0.005)
            {
                // Spells of ten seconds fit by chance now and then in a session of five minutes. A link as strong as this is worth a hint.
                if (chance <= 0.1 && lift >= 5 && share >= 0.6 && inside >= 8 && share > likely) (likely, maybe) = (share, c);
                continue;
            }
            most = share;
            (best, bestLift, bestShare) = (c, (float)lift, (int)Math.Round(share * 100));
        }
        return (best, bestLift, bestShare, unsure, maybe);
    }

    /// <summary>Names the program when it is mostly the same one.</summary>
    string Named(string cause)
    {
        if (cause != Apps || _hogs.Count == 0) return cause;
        var top = _hogs.MaxBy(h => h.Value);
        return top.Value * 10 >= _hogs.Values.Sum() * 7 ? top.Key + Busy : cause;
    }

    /// <summary>The cause inside a sentence: "stutters come twice as often while the game reads from the disk".</summary>
    public static string When(string cause) => cause switch
    {
        Vram => "while video memory is full",
        Disk => "while the game reads from the disk",
        Core => "while one CPU core is at its limit",
        Apps => "while background programs are busy",
        Memory => "while system memory is nearly full",
        Throttle => "while the hardware is throttling",
        Loading => "in the first minutes after loading",
        Java => "while Java tidies up the game's memory",
        Drivers => "while a driver holds a processor core",
        OtherDisk => "while another program uses the disk",
        Shaders => "while the game compiles shaders",
        Burst => "while the game itself has a burst of work",
        _ => cause.EndsWith(Busy) ? $"while {cause[..^Busy.Length]} is busy" : "during " + cause,
    };

    const string Busy = " being busy";

    /// <summary>The kind of cause, without the name of a program that may be in it.</summary>
    public static string Plain(string cause) => cause.EndsWith(Busy) ? Apps : cause == Timer || Names.Contains(cause) ? cause : "";

    /// <summary>What can be done about it, or "".</summary>
    /// <param name="java">The game's Java, as in <see cref="JavaPauses.About"/>.</param>
    public static string Advice(string cause, string java = "") => cause switch
    {
        Vram => "Lower the texture quality.",
        Disk => "The game loads new parts of its world then. A faster drive or a lower view distance helps.",
        Core => "Lower view distance or crowds, or cap the FPS.",
        Memory => "Close other programs.",
        Throttle => "Check coolers and airflow.",
        Loading => "It settles after a few minutes.",
        Java when java.Split(' ') is [var v, "G1" or "Parallel" or "Serial", _] && int.TryParse(v, out int version) && version >= 21 =>
            $"This Java has another way to tidy up that hardly ever stops the game, but takes more memory and processor time. To try it, add {(version < 23 ? "-XX:+UseZGC -XX:+ZGenerational" : "-XX:+UseZGC")} to the Java arguments in the launcher, note it under Did it help? and compare.",
        Java => "Give the game a little more memory in its launcher, or use a newer Java. Far too much memory makes each stop longer.",
        Drivers => "Update the network, sound and graphics drivers. The replay of the session shows when it happens.",
        OtherDisk => "The replay of the session names the program.",
        Shaders => "That is normal the first time you see something in a game, and starts over after a new graphics driver or a game update. It gets better as you play. If the game offers to compile its shaders at the start, let it finish.",
        Burst => "Mostly new parts of the world being built. Lower the view distance, and the simulation distance if the game has one.",
        Timer => "Close monitoring, RGB or launcher programs one by one to find it.",
        Apps => "Close them while you play.",
        _ => cause.EndsWith(Busy) ? "Close it while you play." : "",
    };

    /// <summary>A row of bits that can be compared with another one from any position.</summary>
    sealed class Bits
    {
        readonly ulong[] _w;
        readonly int _n;
        public Bits(int n) { _n = n; _w = new ulong[n / 64 + 2]; }
        public void Set(int i) => _w[i >> 6] |= 1UL << (i & 63);

        /// <summary>Places set in both, reading the second from an offset on.</summary>
        public static int Common(Bits a, Bits b, int offset)
        {
            int word = offset >> 6, shift = offset & 63, sum = 0;
            for (int i = 0; i * 64 < a._n; i++)
            {
                ulong low = b._w[word + i] >> shift, high = shift == 0 || word + i + 1 >= b._w.Length ? 0 : b._w[word + i + 1] << (64 - shift);
                sum += BitOperations.PopCount(a._w[i] & (low | high));
            }
            return sum;
        }
    }
}
