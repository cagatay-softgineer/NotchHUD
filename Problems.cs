namespace NotchHUD;

/// <summary>One problem that happened, with what was seen. Why and Fix are set when more is known than the guide says.</summary>
public sealed class Problem
{
    public string Id { get; init; } = "";
    public string What { get; set; } = "";
    public string Why { get; set; } = "";
    public string[]? Fix { get; set; }
    public string Game { get; set; } = "";
    public int Level { get; set; } = 1;          // 0 good to know, 1 worth a look, 2 act now
    public DateTime First { get; init; }
    public DateTime Last { get; set; }
    public int Count { get; set; } = 1;
    public bool Lasting { get; set; }            // a state that ends by itself or by a fix, not a moment
    public bool Solved { get; set; }

    internal Help? Help => Guide.Find(Id);
    public string WhyText => Why.Length > 0 ? Why : Help?.Why ?? "";
    public string[] FixText => Fix ?? Help?.Fix ?? Array.Empty<string>();
    public bool Open => Level > 0 && !Solved;

    public Problem Copy() => (Problem)MemberwiseClone();
}

/// <summary>
/// What went wrong since NotchHUD started, on the PC, in games and in NotchHUD itself.
/// Any thread may report. The same problem is one entry with a count.
/// </summary>
static class Problems
{
    const int Most = 80;
    static readonly List<Problem> List = new();
    static readonly Queue<Problem> News = new();
    static readonly object Gate = new();

    /// <summary>Something happened: an alert, a Windows error.</summary>
    /// <param name="same">Tells apart entries with the same id, such as crashes of two programs.</param>
    public static void Happened(string id, string what, int level = 1, string why = "", string[]? fix = null, string game = "", DateTime? at = null, string same = "") =>
        Report(id, what, level, why, fix, game, at ?? DateTime.Now, same, lasting: false, tell: false);

    /// <summary>Something is wrong until <see cref="Over"/> is called. Reporting it again changes nothing but the wording.</summary>
    /// <param name="tell">Worth a pop-up the first time.</param>
    public static void Going(string id, string what, int level = 1, string why = "", string[]? fix = null, bool tell = false, string same = "") =>
        Report(id, what, level, why, fix, "", DateTime.Now, same, lasting: true, tell);

    static void Report(string id, string what, int level, string why, string[]? fix, string game, DateTime at, string same, bool lasting, bool tell)
    {
        lock (Gate)
        {
            string key = id + "|" + same;
            var p = List.FirstOrDefault(x => x.Id == id && Keys.GetValueOrDefault(x) == key);
            bool fresh = p == null || p.Lasting && p.Solved;
            if (p == null)
            {
                p = new Problem { Id = id, First = at, Last = at };
                Keys[p] = key;
                List.Add(p);
                if (List.Count > Most)
                {
                    // Room is made by the oldest one that no longer matters.
                    var gone = List.Where(x => x != p).OrderBy(x => x.Lasting && !x.Solved).ThenBy(x => x.Level).ThenBy(x => x.Last).First();
                    List.Remove(gone);
                    Keys.Remove(gone);
                }
            }
            else if (!lasting || p.Solved) p.Count++;
            if (at >= p.Last || p.What.Length == 0) (p.What, p.Why, p.Fix, p.Game, p.Last) = (what, why, fix, game, at);
            p.Level = Math.Max(level, lasting ? 0 : p.Level);
            (p.Lasting, p.Solved) = (lasting, false);
            if (!fresh) return;
            if (lasting) Log.Write($"problem: [{id}] {what}");
            if (tell && News.Count < 5) News.Enqueue(p.Copy());
        }
    }

    static readonly Dictionary<Problem, string> Keys = new();

    /// <summary>The problem is gone.</summary>
    public static void Over(string id, string same = "")
    {
        lock (Gate)
            foreach (var p in List.Where(p => p.Lasting && !p.Solved && Keys.GetValueOrDefault(p) == id + "|" + same))
            {
                p.Solved = true;
                p.Last = DateTime.Now;
                Log.Write($"problem over: [{id}] {p.What}");
            }
    }

    /// <summary>An alert that is explained in the guide becomes an entry.</summary>
    public static void Note(Alert a, string game)
    {
        if (Guide.Find(a.Key) == null) return;
        int colon = a.Key.IndexOf(':');
        Happened(colon < 0 ? a.Key : a.Key[..colon], a.Detail.Length > 0 ? $"{a.Title}: {a.Detail}" : a.Title, a.Color == Theme.Hot ? 2 : 1, a.Why, null, game, null, colon < 0 ? "" : a.Key[(colon + 1)..]);
    }

    /// <summary>Copies: what needs attention first, then the newest.</summary>
    public static List<Problem> Snapshot()
    {
        lock (Gate)
            return List.Select(p => p.Copy()).OrderByDescending(p => p.Lasting && p.Open).ThenBy(p => p.Solved).ThenByDescending(p => p.Last).ToList();
    }

    /// <summary>How many the tray menu counts: what is wrong now, and what happened since the window was last read.</summary>
    public static int Unread
    {
        get { lock (Gate) return List.Count(p => p.Open && p.Last > _read); }
    }
    static DateTime _read;
    public static void MarkRead() { lock (Gate) _read = DateTime.Now; }

    /// <summary>The next one worth a pop-up, or null. One that is over by then is left out.</summary>
    public static Problem? TakeNews()
    {
        lock (Gate)
            while (News.TryDequeue(out var p))
                if (List.Any(x => x.Id == p.Id && x.Open)) return p;
        return null;
    }

    internal static void Clear() { lock (Gate) { List.Clear(); Keys.Clear(); News.Clear(); _read = default; } }
}
