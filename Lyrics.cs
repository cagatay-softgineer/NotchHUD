using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>A word of a line with its own time: where it starts in the line's text, how long it is, when it is sung.</summary>
public sealed record LyricWord(float At, int Start, int Length);

/// <summary>
/// One line of timed lyrics: when it starts, in seconds, and its words ("" for a pause). Some lyrics also time
/// every word; then <see cref="Words"/> has them, and <see cref="End"/> may say when the last one ends.
/// </summary>
public sealed record LyricLine(float At, string Text, IReadOnlyList<LyricWord>? Words = null, float End = float.NaN);

/// <summary>The timed lyrics of one song.</summary>
public sealed class Lyrics
{
    public IReadOnlyList<LyricLine> Lines { get; }

    public Lyrics(IReadOnlyList<LyricLine> lines) => Lines = lines;

    /// <summary>The line sung at a moment: -1 before the first.</summary>
    public int Index(float sec)
    {
        int lo = 0, hi = Lines.Count - 1, found = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (Lines[mid].At <= sec) { found = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return found;
    }

    /// <summary>When line <paramref name="i"/> is over: where the next begins, or a few seconds after the last.</summary>
    public float EndOf(int i) =>
        i + 1 < Lines.Count ? Lines[i + 1].At : !float.IsNaN(Lines[i].End) ? Lines[i].End : Lines[i].At + 6;

    /// <summary>How far into line <paramref name="i"/> the singing is, as the number of letters sung (with a fraction), when its words are timed. NaN otherwise.</summary>
    public float Sung(int i, float sec)
    {
        if (i < 0 || i >= Lines.Count || Lines[i].Words is not { Count: > 0 } words) return float.NaN;
        if (sec < words[0].At) return words[0].Start;
        for (int k = 0; k < words.Count; k++)
        {
            float end = k + 1 < words.Count ? words[k + 1].At : Math.Min(EndOf(i), words[k].At + 2);
            if (sec >= end && k + 1 < words.Count) continue;
            // A word is lit over its time, but not slower than a second and a half, as long notes leave a gap before the next.
            float span = Math.Clamp(end - words[k].At, 0.05f, 1.5f);
            return words[k].Start + words[k].Length * Math.Clamp((sec - words[k].At) / span, 0, 1);
        }
        return Lines[i].Text.Length;
    }

    /// <summary>
    /// Like <see cref="Sung"/>, but for a line whose words are not timed it guesses: the letters go by evenly, at
    /// about eleven a second, never slower than the line lasts. NaN for a pause.
    /// </summary>
    public float Guess(int i, float sec)
    {
        float sung = Sung(i, sec);
        if (!float.IsNaN(sung) || i < 0 || i >= Lines.Count) return sung;
        int n = Lines[i].Text.Length;
        if (n == 0) return float.NaN;
        float span = Math.Max(0.3f, Math.Min((EndOf(i) - Lines[i].At) * 0.9f, n / 11f + 0.5f));
        return n * Math.Clamp((sec - Lines[i].At) / span, 0, 1);
    }

    /// <summary>The words of a text, as where each starts and how long it is.</summary>
    public static List<(int Start, int Length)> Words(string text)
    {
        var list = new List<(int, int)>();
        for (int k = 0; k < text.Length;)
        {
            while (k < text.Length && char.IsWhiteSpace(text[k])) k++;
            int s = k;
            while (k < text.Length && !char.IsWhiteSpace(text[k])) k++;
            if (k > s) list.Add((s, k - s));
        }
        return list;
    }

    /// <summary>The line before, the one sung now and the one after. A pause shows as "♪".</summary>
    public (string Before, string Now, string After) Around(float sec)
    {
        int i = Index(sec);
        string At(int k) => k >= 0 && k < Lines.Count ? (Lines[k].Text.Length > 0 ? Lines[k].Text : "♪") : "";
        return i < 0 ? ("", "♪", At(0)) : (At(i - 1), At(i), At(i + 1));
    }

    static readonly Regex Stamp = new(@"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
    static readonly Regex WordStamp = new(@"<(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?>", RegexOptions.Compiled);
    static readonly Regex Offset = new(@"^\[offset:\s*([+-]?\d+)\s*\]", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline);

    /// <summary>Reads LRC text: "[01:02.34] words", several stamps on one line, an [offset:…] in milliseconds. Null when nothing is timed.</summary>
    public static Lyrics? Parse(string? lrc)
    {
        if (string.IsNullOrWhiteSpace(lrc)) return null;
        float shift = 0;
        if (Offset.Match(lrc) is { Success: true } o && int.TryParse(o.Groups[1].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int ms))
            shift = ms / 1000f; // a positive offset makes the lines come sooner
        var lines = new List<LyricLine>();
        foreach (string raw in lrc.Replace("\r", "").Split('\n'))
        {
            var stamps = new List<float>();
            int end = 0;
            for (var m = Stamp.Match(raw); m.Success && m.Index == end; m = m.NextMatch())
            {
                stamps.Add(Seconds(m));
                end = m.Index + m.Length;
            }
            if (stamps.Count == 0) continue; // a tag such as [ar:…] or untimed text
            var (text, words, last) = Split(raw[end..]);
            foreach (float s in stamps)
            {
                // Word times belong to the first time of the line; a line sung again later moves its words along.
                float move = s - stamps[0] - shift;
                lines.Add(new LyricLine(Math.Max(0, s - shift), text, words?.Select(w => w with { At = Math.Max(0, w.At + move) }).ToList(), last + move));
            }
        }
        if (lines.Count == 0) return null;
        return new Lyrics(lines.OrderBy(l => l.At).ToList());
    }

    static float Seconds(Match m)
    {
        float frac = 0;
        if (m.Groups[3].Success)
        {
            string f = m.Groups[3].Value;
            frac = int.Parse(f, CultureInfo.InvariantCulture) / MathF.Pow(10, f.Length);
        }
        return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60 + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) + frac;
    }

    /// <summary>
    /// The text of a line, and its words when they are timed as in "&lt;00:12.30&gt;Word &lt;00:12.80&gt;next &lt;00:13.40&gt;":
    /// a time with nothing after it is when the line ends.
    /// </summary>
    static (string Text, List<LyricWord>? Words, float End) Split(string rest)
    {
        if (!WordStamp.IsMatch(rest)) return (rest.Trim(), null, float.NaN);
        var text = new System.Text.StringBuilder();
        var words = new List<LyricWord>();
        float end = float.NaN;
        var all = WordStamp.Matches(rest);
        text.Append(rest[..all[0].Index]); // words before the first time are sung with the line
        for (int k = 0; k < all.Count; k++)
        {
            int from = all[k].Index + all[k].Length, to = k + 1 < all.Count ? all[k + 1].Index : rest.Length;
            string piece = rest[from..to];
            float at = Seconds(all[k]);
            if (piece.Trim().Length == 0) { if (k == all.Count - 1) end = at; text.Append(piece); continue; }
            int lead = piece.Length - piece.TrimStart().Length;
            words.Add(new LyricWord(at, text.Length + lead, piece.Trim().Length));
            text.Append(piece);
        }
        string full = text.ToString(), trimmed = full.Trim();
        int cut = full.Length - full.TrimStart().Length;
        var moved = words.Select(w => w with { Start = w.Start - cut }).Where(w => w.Start >= 0 && w.Start + w.Length <= trimmed.Length).ToList();
        return (trimmed, moved.Count > 0 ? moved : null, end);
    }
}

/// <summary>
/// Finds timed lyrics for what plays, at LRCLIB (lrclib.net, a free and open lyrics database that needs no
/// account). Only the title, artist, album and length of the song are sent, and only when lyrics are switched
/// on. Nothing here waits: <see cref="For"/> answers from what is known and asks in the background.
/// </summary>
sealed class LyricsSource
{
    const string Site = "https://lrclib.net";
    static readonly HttpClient Http = Make();

    static HttpClient Make()
    {
        var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All })
        { Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 1024 * 1024 };
        // LRCLIB asks every program to name itself.
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"NotchHUD/{Updater.CurrentText} (+https://github.com/cagatay-softgineer/NotchHUD)");
        return c;
    }

    sealed class Entry
    {
        public Lyrics? Lyrics;
        public bool Busy, Asked;
        public long RetryAt;   // after a failure of the network; 0 once there is an answer
        public long Used;
    }

    readonly Dictionary<string, Entry> _known = new();
    readonly object _gate = new();
    readonly Func<Track, CancellationToken, Task<string?>> _fetch;

    public LyricsSource() => _fetch = Ask;

    /// <summary>For tests: answers with LRC text, or null when there are no lyrics.</summary>
    internal LyricsSource(Func<Track, CancellationToken, Task<string?>> fetch) => _fetch = fetch;

    static string Key(Track t) => $"{t.Artist}\u0001{t.Title}\u0001{t.Length}";

    /// <summary>The lyrics of a song when they are known, otherwise null (and they are looked for).</summary>
    public Lyrics? For(Track t)
    {
        if (t.Title.Length == 0 || t.Artist.Length == 0) return null; // a video or a radio stream without an artist
        string key = Key(t);
        long now = Environment.TickCount64;
        lock (_gate)
        {
            if (!_known.TryGetValue(key, out var e))
            {
                if (_known.Count >= 80) // keep the most recent songs
                    foreach (var old in _known.Where(k => !k.Value.Busy).OrderBy(k => k.Value.Used).Take(20).ToList()) _known.Remove(old.Key);
                _known[key] = e = new Entry();
            }
            e.Used = now;
            if (!e.Busy && (!e.Asked || (e.RetryAt != 0 && now >= e.RetryAt))) Look(t, e);
            return e.Lyrics;
        }
    }

    void Look(Track t, Entry e)
    {
        e.Busy = e.Asked = true;
        Task.Run(async () =>
        {
            Lyrics? found = null;
            long retry = 0;
            try { found = Lyrics.Parse(await _fetch(t, CancellationToken.None)); }
            catch (Exception ex)
            {
                retry = Environment.TickCount64 + 120_000; // the site or the network is down: ask again in two minutes
                Log.Write("lyrics: " + ex.Message);
            }
            lock (_gate) { e.Lyrics = found; e.RetryAt = retry; e.Busy = false; }
        });
    }

    /// <summary>The exact song first, then a search that allows two seconds of difference in length.</summary>
    static async Task<string?> Ask(Track t, CancellationToken stop)
    {
        string Q(string s) => Uri.EscapeDataString(s);
        string url = $"{Site}/api/get?artist_name={Q(t.Artist)}&track_name={Q(t.Title)}" + (t.Album.Length > 0 ? $"&album_name={Q(t.Album)}" : "") + (t.Length > 0 ? $"&duration={t.Length}" : "");
        using (var r = await Http.GetAsync(url, stop))
        {
            if (r.IsSuccessStatusCode)
            {
                using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync(stop));
                if (Synced(doc.RootElement) is { } lrc) return lrc;
            }
            else if (r.StatusCode != HttpStatusCode.NotFound) throw new HttpRequestException($"lrclib answered {(int)r.StatusCode}");
        }
        using (var r = await Http.GetAsync($"{Site}/api/search?artist_name={Q(t.Artist)}&track_name={Q(t.Title)}", stop))
        {
            if (!r.IsSuccessStatusCode) throw new HttpRequestException($"lrclib answered {(int)r.StatusCode}");
            using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync(stop));
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
            foreach (var hit in doc.RootElement.EnumerateArray())
            {
                double len = hit.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetDouble() : 0;
                if (t.Length > 0 && Math.Abs(len - t.Length) > 2) continue; // another version of the song: the lines would be off
                if (Synced(hit) is { } lrc) return lrc;
            }
        }
        return null;
    }

    static string? Synced(JsonElement e) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty("syncedLyrics", out var s) && s.ValueKind == JsonValueKind.String && s.GetString() is { Length: > 0 } text ? text : null;
}
