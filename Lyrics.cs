using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>One line of timed lyrics: when it starts, in seconds, and its words ("" for a pause).</summary>
public sealed record LyricLine(float At, string Text);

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

    /// <summary>The line before, the one sung now and the one after. A pause shows as "♪".</summary>
    public (string Before, string Now, string After) Around(float sec)
    {
        int i = Index(sec);
        string At(int k) => k >= 0 && k < Lines.Count ? (Lines[k].Text.Length > 0 ? Lines[k].Text : "♪") : "";
        return i < 0 ? ("", "♪", At(0)) : (At(i - 1), At(i), At(i + 1));
    }

    static readonly Regex Stamp = new(@"\[(\d{1,3}):(\d{1,2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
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
                float frac = 0;
                if (m.Groups[3].Success)
                {
                    string f = m.Groups[3].Value;
                    frac = int.Parse(f, CultureInfo.InvariantCulture) / MathF.Pow(10, f.Length);
                }
                stamps.Add(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60 + int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) + frac);
                end = m.Index + m.Length;
            }
            if (stamps.Count == 0) continue; // a tag such as [ar:…] or untimed text
            string text = raw[end..].Trim();
            foreach (float s in stamps) lines.Add(new LyricLine(Math.Max(0, s - shift), text));
        }
        if (lines.Count == 0) return null;
        return new Lyrics(lines.OrderBy(l => l.At).ToList());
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
