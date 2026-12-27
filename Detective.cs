using System.Numerics;

namespace NotchHUD;

/// <param name="Lift">How many times as often stutters came while it was going on.</param>
/// <param name="Share">Percent of the stutters it accounts for, beyond what would have come anyway.</param>
/// <param name="Unsure">Went on nearly the whole time, so there was nothing to compare it with.</param>
readonly record struct Clue(string Cause, float Lift, int Share, string Unsure)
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
        Timer = "background polling (stutters on a timer)", Java = "Java tidying up its memory", Drivers = "a driver holding a core", OtherDisk = "another program using the disk";

    static readonly string[] Names = { Vram, Disk, Core, Apps, Memory, Throttle, Loading, Java, Drivers, OtherDisk };

    /// <summary>A stop this long is a stutter by itself: a frame counts as one from 12 ms above the usual on.</summary>
    public const int JavaMs = 12;

    const int HogEvery = 5; // the sensors look at background programs once in this many seconds

    readonly List<ushort> _on = new();     // per second of gameplay: a bit per condition
    readonly List<byte> _spikes = new();
    readonly Dictionary<string, int> _hogs = new(StringComparer.OrdinalIgnoreCase);
    int _total, _onTimer, _loadedAt;
    Clue _found = Clue.None;
    int _foundAt = -1;

    public int Seconds => _on.Count;
    public int Stutters => _total;

    /// <summary>A loading screen just ended: what follows is the game warming up again.</summary>
    public void Loaded() => _loadedAt = _on.Count;

    /// <summary>One second of gameplay. Loading screens, menus and cutscenes are left out.</summary>
    public void Add(int stutters, bool onTimer, Sensors m)
    {
        if (_on.Count >= 86_400) return;
        bool hog = m.HogPct >= 8;
        int now = (m.VramPct >= 95 ? 1 : 0) | (m.DiskReadMBs >= 8 ? 2 : 0) | (m.CpuMaxThread >= 97 ? 4 : 0) | (hog ? 8 : 0)
            | (m.RamPct >= 90 ? 16 : 0) | (m.CpuThrottle.Length > 0 || m.GpuThrottle == "thermal" ? 32 : 0)
            | (_on.Count - _loadedAt < 120 ? 64 : 0)
            | (m.JavaPauseMs >= JavaMs ? 128 : 0) | (m.DriverPct >= 25 ? 256 : 0) | (m.OtherDiskMBs >= 30 ? 512 : 0);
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

    /// <summary>The best explanation so far. Worked out again every half minute, or when asked for the final word.</summary>
    public Clue Find(bool final = false)
    {
        if (_foundAt >= 0 && (_on.Count == _foundAt || !final && _on.Count - _foundAt < 30)) return _found;
        _foundAt = _on.Count;
        return _found = Look();
    }

    Clue Look()
    {
        int n = _on.Count;
        if (_total >= 5 && _onTimer * 2 >= _total) return new Clue(Timer, 0, 100 * _onTimer / _total, "");
        var hit = new Bits(n);
        int hits = 0;
        for (int i = 0; i < n; i++) if (_spikes[i] > 0) { hit.Set(i); hits++; }
        if (hits < 8 || n < 300) return Clue.None;

        var best = Clue.None;
        string unsure = "";
        double most = 0;
        for (int c = 0; c < Names.Length; c++)
        {
            // Readings and frames are a second or so apart, so a condition also covers its neighbours.
            var with = new Bits(2 * n);
            int seconds = 0;
            for (int i = 0; i < n; i++)
            {
                int bit = 1 << c;
                if ((_on[i] & bit) == 0 && (i == 0 || (_on[i - 1] & bit) == 0) && (i == n - 1 || (_on[i + 1] & bit) == 0)) continue;
                with.Set(i); with.Set(i + n);
                seconds++;
            }
            if (seconds >= n * 0.9) { if (unsure.Length == 0) unsure = Names[c]; continue; }
            if (seconds < 10 || n - seconds < 30) continue;
            int inside = Bits.Common(hit, with, 0);
            if (inside < 5) continue;
            double rateIn = inside / (double)seconds, rateOut = (hits - inside + 0.5) / (n - seconds); // half a hit: never divide by none
            double lift = rateIn / rateOut, share = (inside - seconds * rateOut) / hits;
            if (lift < 2 || share < 0.2 || share <= most) continue;

            // Slid along the session, the condition keeps its shape but loses any real link with the
            // stutters. By a few seconds it would still cover the same ones; short sessions have too little room to leave out more.
            int near = Math.Min(60, n / 60), span = n - 2 * near, rounds = Math.Min(600, span), asGood = 0;
            for (int k = 0; k < rounds; k++)
                if (Bits.Common(hit, with, near + (int)((long)k * span / rounds)) >= inside) asGood++;
            if ((asGood + 1.0) / (rounds + 1) > 0.005) continue;
            most = share;
            best = new Clue(Named(Names[c]), (float)lift, (int)Math.Round(share * 100), "");
        }
        return best with { Unsure = unsure };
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
        _ => cause.EndsWith(Busy) ? $"while {cause[..^Busy.Length]} is busy" : "during " + cause,
    };

    const string Busy = " being busy";

    /// <summary>The kind of cause, without the name of a program that may be in it.</summary>
    public static string Plain(string cause) => cause.EndsWith(Busy) ? Apps : cause == Timer || Names.Contains(cause) ? cause : "";

    /// <summary>What can be done about it, or "".</summary>
    public static string Advice(string cause) => cause switch
    {
        Vram => "Lower the texture quality.",
        Disk => "A faster drive helps.",
        Core => "Lower view distance or crowds, or cap the FPS.",
        Memory => "Close other programs.",
        Throttle => "Check coolers and airflow.",
        Loading => "It settles after a few minutes.",
        Java => "Give the game a little more memory in its launcher, or use a newer Java. Far too much memory makes each stop longer.",
        Drivers => "Update the network, sound and graphics drivers. The replay of the session shows when it happens.",
        OtherDisk => "The replay of the session names the program.",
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
