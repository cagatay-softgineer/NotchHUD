using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>One language: lang/xx.json, shipped in the exe.</summary>
sealed class LanguageFile
{
    public string Name { get; set; } = "";            // in the language itself
    public int Speech { get; set; }                   // Windows' number for the language, to find a voice that speaks it
    public string[] Months { get; set; } = Array.Empty<string>();
    public string[] ShortMonths { get; set; } = Array.Empty<string>();
    public string[] Days { get; set; } = Array.Empty<string>();      // from Sunday
    public string[] ShortDays { get; set; } = Array.Empty<string>();
    public Dictionary<string, string> Text { get; set; } = new();    // English, with {0} for what is filled in -> the language
}

/// <summary>
/// The language of the app. The code says everything in English; the windows and the drawing functions pass
/// each text through <see cref="T"/> on its way to the screen. A text with numbers or names in it is matched
/// against the sentences of the language file. What the file does not have stays English.
/// </summary>
static class L
{
    public static readonly (string Code, string Name)[] Languages = { ("en", "English"), ("tr", "Türkçe"), ("de", "Deutsch"), ("es", "Español") };

    /// <param name="Core">The longest piece between what is filled in.</param>
    /// <param name="Number">Something counted, such as "{0} games" or "{0} of {1}": only numbers may fill it, or a channel called "Friday games" and Call of Duty would be translated too.</param>
    sealed record Pattern(Regex Match, string To, string Head, string Tail, int Weight, int Holes, bool Number, int Follows = -1, string Core = "");

    sealed class Book
    {
        public LanguageFile File = new();
        public Dictionary<string, string> Exact = new(StringComparer.Ordinal), Loose = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, List<Pattern>> ByHead = new(StringComparer.Ordinal);
        public List<Pattern> Open = new();             // begin with something filled in
    }

    static volatile Book? _book;
    static ConcurrentDictionary<string, string> _cache = new();

    public static string Code { get; private set; } = "en";
    /// <summary>For the tests: what was asked for and is not in the language file.</summary>
    internal static HashSet<string>? Missed = null;
#if TESTS
    internal static long Searched, SearchTicks; // texts that were not remembered yet, and the time it took to look them up
#endif
    /// <summary>For the tests: what was shown since the language was chosen, and how.</summary>
    internal static KeyValuePair<string, string>[] Shown => _cache.ToArray();
    /// <summary>Names of days and months for ToString.</summary>
    public static CultureInfo Dates { get; private set; } = CultureInfo.InvariantCulture;
    public static int Speech => _book?.File.Speech ?? 0;

    /// <summary>What Windows is set to, when the app speaks it.</summary>
    public static string OfWindows()
    {
        // The language of its menus, not the country set for dates and numbers: many use an English Windows elsewhere.
        return (GetUserDefaultUILanguage() & 0x3FF) switch { 0x1F => "tr", 0x07 => "de", 0x0A => "es", _ => "en" };
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ushort GetUserDefaultUILanguage();

    /// <param name="code">"" takes the language of Windows.</param>
    public static void Use(string code)
    {
        if (code.Length == 0) code = OfWindows();
        if (code == Code && (_book != null || code == "en")) return;
        Book? book = null;
        if (code != "en")
            try
            {
                using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"lang.{code}.json");
                if (s != null) book = Read(JsonSerializer.Deserialize<LanguageFile>(s, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
            }
            catch (Exception ex) { Log.Write($"language {code}: {ex.Message}"); }
        Set(book, book == null ? "en" : code);
    }

    static void Set(Book? book, string code)
    {
        Code = code;
        Dates = CultureInfo.InvariantCulture;
        if (book?.File is { Months.Length: 12, ShortMonths.Length: 12, Days.Length: 7, ShortDays.Length: 7 } f)
        {
            var c = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            var d = c.DateTimeFormat;
            d.MonthNames = d.MonthGenitiveNames = f.Months.Append("").ToArray();
            d.AbbreviatedMonthNames = d.AbbreviatedMonthGenitiveNames = f.ShortMonths.Append("").ToArray();
            d.DayNames = f.Days;
            d.AbbreviatedDayNames = f.ShortDays;
            Dates = c;
        }
        // Dates inside sentences follow; numbers keep their point.
        CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = Dates;
        _book = book;
        _cache = new();
    }

    internal static void Use(LanguageFile file, string code) => Set(Read(file), code);

    static readonly HashSet<string> Counted = new() { "session", "sessions", "game", "games", "hours", "stutter", "stutters", "setting", "settings", "points", "records", "cutscene", "cutscenes", "h", "min", "s", "avg", "now", "Smooth", "Mostly smooth", "Rough", "of" };

    static readonly Regex Tip = new(@"\. \{(\d)\}$", RegexOptions.Compiled); // ends with a sentence that is filled in
    static readonly Regex Hole = new(@"\{(\d)\}", RegexOptions.Compiled);

    static Book Read(LanguageFile f)
    {
        var b = new Book { File = f };
        // What comes before a sentence that is filled in can also stand on its own, or before two of them.
        var all = f.Text.ToList();
        foreach (var (from, to) in f.Text)
            if (Tip.Match(from) is { Success: true } a && Tip.Match(to) is { Success: true } z && a.Value == z.Value && !f.Text.ContainsKey(from[..a.Index]))
                all.Add(new(from[..a.Index], to[..z.Index]));
        foreach (var (from, to) in all)
        {
            if (to.Length == 0) continue;
            var holes = Hole.Matches(from);
            if (holes.Count == 0) { b.Exact[from] = to; b.Loose.TryAdd(from, to); continue; }
            var rx = new StringBuilder("^");
            int at = 0, weight = 0;
            foreach (Match h in holes)
            {
                string literal = from[at..h.Index];
                weight += literal.Length;
                rx.Append(Regex.Escape(literal)).Append("(?<h").Append(h.Groups[1].Value).Append(">.+?)");
                at = h.Index + h.Length;
            }
            weight += from.Length - at;
            rx.Append(Regex.Escape(from[at..])).Append('$');
            string head = from[..holes[0].Index];
            var p = new Pattern(new Regex(rx.ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromMilliseconds(40)), to, head, from[at..], weight, holes.Count,
                (holes.Count == 1 || from == "{0} of {1}") && Counted.Contains(Hole.Replace(from, "").Trim()), Tip.Match(from) is { Success: true } t ? t.Value[3] - '0' : -1, Hole.Split(from).Where((_, i) => i % 2 == 0).MaxBy(x => x.Length)!);
            string key = Word(head);
            if (key.Length == 0) b.Open.Add(p);
            else if (b.ByHead.TryGetValue(key, out var list)) list.Add(p);
            else b.ByHead[key] = new() { p };
        }
        // The sentence with the most words of its own says the most about what it is.
        static int Order(Pattern x, Pattern y) => y.Weight != x.Weight ? y.Weight.CompareTo(x.Weight) : x.Holes.CompareTo(y.Holes);
        b.Open.Sort(Order);
        foreach (var l in b.ByHead.Values) l.Sort(Order);
        return b;
    }

    /// <summary>The first word, when it is complete.</summary>
    static string Word(string s)
    {
        int i = s.IndexOf(' ');
        return i > 0 ? s[..i] : "";
    }

    /// <summary>The text in the language of the app.</summary>
    public static string T(string? s)
    {
        if (s == null) return "";
        var book = _book;
        if (book == null || s.Length < 2) return s;
        var cache = _cache;
        if (cache.TryGetValue(s, out string? known)) return known;
#if TESTS
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
        string? found = Find(book, s, 0);
#if TESTS
        Interlocked.Increment(ref Searched);
        Interlocked.Add(ref SearchTicks, System.Diagnostics.Stopwatch.GetTimestamp() - began);
#endif
        if (found == null) Missed?.Add(s);
        string result = found ?? s;
        if (cache.Count > 20_000) cache.Clear();
        cache[s] = result;
        return result;
    }

    static readonly Regex Before = new(@"^(\d+\.\s+|(\d+:)?\d+:\d\d\s+)", RegexOptions.Compiled); // the steps of a list, and when something happened
    const string Edge = " .:…•▲●✓‹›↓↑*♪→+%";

    static string? Find(Book b, string s, int depth)
    {
        if (depth > 8 || s.Length < 2 || !s.Any(char.IsLetter)) return null;
        // The end of what stood in brackets: what is inside is looked up without it.
        string end = s.EndsWith(").") ? ")." : ")";
        if (s.EndsWith(end) && s.Count(c => c == ')') > s.Count(c => c == '(')) return Find(b, s[..^end.Length], depth) is { } inside ? inside + end : null;
        if (Whole(b, s, depth) is { } whole) return whole;

        // Without the bullet, dots and spaces around it.
        int from = 0, to = s.Length;
        if (Before.Match(s) is { Success: true } number) from = number.Length;
        while (from < to && Edge.Contains(s[from])) from++;
        while (to > from && Edge.Contains(s[to - 1])) to--;
        if (from > 0 && s.Length - from >= 2 && to < s.Length && Whole(b, s[from..], depth + 1) is { } ended) return s[..from] + ended; // it is known with its full stop
        if (to - from >= 2 && (from > 0 || to < s.Length) && Find(b, s[from..to], depth + 1) is { } core) return s[..from] + core + s[to..];

        // Lists: every line or part on its own.
        foreach (string cut in new[] { "\n", "  ·  ", " · " })
        {
            if (!s.Contains(cut)) continue;
            bool any = false;
            string all = string.Join(cut, s.Split(cut).Select(part => { string? t = Find(b, part, depth + 1); any |= t != null; return t ?? part; }));
            return any ? all : null;
        }
        // Sentences, then what a colon, a bracket or a comma separates.
        if (s.Contains(". ")) return Sentences(b, s, depth);
        foreach (string cut in new[] { ": ", " (", ", " })
        {
            int i = s.IndexOf(cut, StringComparison.Ordinal);
            if (i <= 0 || i + cut.Length >= s.Length) continue;
            string a = s[..i], c = s[(i + cut.Length)..];
            string? x = Find(b, a, depth + 1), y = Find(b, c, depth + 1);
            if (x != null || y != null) return (x ?? a) + cut + (y ?? c);
        }
        return null;
    }

    /// <summary>Several sentences: the longest runs of them that are known as one text, however many there are.</summary>
    static string? Sentences(Book b, string s, int depth)
    {
        string[] parts = s.Split(". ");
        var done = new List<string>();
        bool any = false;
        for (int i = 0; i < parts.Length;)
        {
            string? found = null;
            int to = Math.Min(parts.Length, i + 8);
            for (; to > i; to--)
            {
                if (i == 0 && to == parts.Length) continue; // the whole of it is not known
                string piece = string.Join(". ", parts[i..to]);
                found = Whole(b, piece, depth);
                if (found == null && !piece.EndsWith('.') && Whole(b, piece + ".", depth) is { } stop) found = stop.TrimEnd('.');
                if (found == null && to == i + 1) found = Find(b, piece, depth + 1);
                if (found != null) break;
            }
            any |= found != null;
            done.Add(found ?? parts[i]);
            i = Math.Max(to, i + 1);
        }
        return any ? string.Join(". ", done) : null;
    }

    static string? Whole(Book b, string s, int depth)
    {
        if (b.Exact.TryGetValue(s, out string? hit)) return hit;
        if (b.Loose.TryGetValue(s, out hit)) return s.Any(char.IsLower) ? char.IsUpper(s[0]) ? First(hit) : hit : Up(hit);
        if (b.ByHead.TryGetValue(Word(s), out var list) && Fill(b, list, s, depth) is { } filled) return filled;
        return Fill(b, b.Open, s, depth);
    }

    static string? Fill(Book b, List<Pattern> list, string s, int depth)
    {
        foreach (var p in list)
        {
            if (s.Length <= p.Head.Length + p.Tail.Length || !s.StartsWith(p.Head, StringComparison.Ordinal) || !s.EndsWith(p.Tail, StringComparison.Ordinal)
                || !s.Contains(p.Core, StringComparison.Ordinal)) continue; // its longest words are not there: no need to look closer
            Match m;
            try { m = p.Match.Match(s); } catch (RegexMatchTimeoutException) { continue; }
            if (!m.Success || p.Number && !m.Groups.Cast<Group>().Skip(1).All(g => g.Value.Length <= 12 && g.Value.Any(char.IsDigit))) continue;
            // With few words of its own a sentence would swallow others: a full stop inside what is filled in means it did.
            if (m.Groups.Cast<Group>().Skip(1).Any(g => g.Value.Contains(". ") || g.Value.Contains(" · ") || g.Value.Contains('\n'))) continue;
            // "about 45% of the stutters. {1}" may have caught only the first half of a tip of two sentences. Then the tip has to be looked up as a whole.
            if (p.Follows >= 0 && m.Groups["h" + p.Follows].Value is var tip && tip.Count(c => c == ' ') >= 2 && Find(b, tip, depth + 1) == null) continue;
            return Hole.Replace(p.To, h => { string v = m.Groups["h" + h.Groups[1].Value].Value; return Find(b, v, depth + 1) ?? v; });
        }
        return null;
    }

    static string First(string s) => s.Length == 0 ? s : Up(s[..1]) + s[1..];

    /// <summary>In capitals, by the rules of the language: Turkish makes İ of i.</summary>
    public static string Up(string s) => (Code == "tr" ? s.Replace('i', 'İ').Replace('ı', 'I') : s).ToUpperInvariant();

    public static string Span(int seconds) => seconds >= 3600 ? $"{seconds / 3600} h {seconds / 60 % 60} min" : $"{Math.Max(1, seconds / 60)} min";
}
