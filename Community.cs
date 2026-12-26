using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NotchHUD;

/// <summary>Where a group of PCs lies: the middle one, the middle half and the middle four fifths.</summary>
sealed record Spread(int N, float P10, float P25, float P50, float P75, float P90);

/// <summary>What the server says about other PCs. Empty parts have too few of them.</summary>
sealed class Others
{
    public Dictionary<string, Dictionary<string, Spread>> Groups = new(); // all, gpu, cpu, both -> score -> spread
    public Dictionary<string, int> Count = new();
    public List<(string Gpu, int N, int Graphics)> Cards = new();
    public Dictionary<string, (Spread All, Spread? SameCard)> Games = new();
}

/// <summary>
/// Sharing results with other NotchHUD users and comparing with them. Off until switched on. What is sent is
/// the names of the parts, the scores and, when wanted, average FPS per game, under a random number that says
/// nothing about the person. With that number everything can be deleted again.
/// </summary>
static class Community
{
    static readonly HttpClient Http = Make();
    static HttpClient Make()
    {
        var c = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 2 * 1024 * 1024 };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("NotchHUD");
        return c;
    }

    /// <summary>The server's address, "" while there is none. It comes with the game list, so it can open or move without a new version.</summary>
    public static string Url(Config c)
    {
        string url = (c.CommunityUrl.Length > 0 ? c.CommunityUrl : GameList.Current.Community).TrimEnd('/');
        return Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.IsLoopback) ? url : "";
    }

    static readonly System.Text.RegularExpressions.Regex Odd = new(@"[^\w .,:;'&!?()+\-/@™®·°\[\]]");
    internal static string Name(string s) { s = System.Text.RegularExpressions.Regex.Replace(Odd.Replace(s, " "), @"\s+", " ").Trim(); return s.Length > 80 ? s[..80].Trim() : s; }

    /// <summary>Exactly what is sent.</summary>
    public static JsonObject Message(string id, BenchResult? bench, List<SessionRecord>? history, string cpu, string gpu, float ramGB, bool list)
    {
        var m = new JsonObject { ["id"] = id, ["app"] = Updater.CurrentText, ["cpu"] = Name(cpu), ["gpu"] = Name(gpu), ["ram"] = (int)Math.Round(ramGB), ["list"] = list };
        if (bench != null) m["bench"] = Scores(bench);
        var games = new JsonArray();
        foreach (var g in (history ?? new()).Where(r => r.Kind == "session" && r.Seconds >= 300 && r.Avg >= 1 && r.Avg <= 2000 && History.SameParts(r, cpu, gpu)).GroupBy(r => r.Exe.ToLowerInvariant()))
        {
            // Only games from the list: the name of anything else could say more than was meant.
            var info = GameList.Current.ByExe(g.First().Exe);
            if (info == null) continue;
            var last = g.OrderBy(r => r.Start).TakeLast(8).ToList();
            float time = last.Sum(r => r.Seconds);
            games.Add(new JsonObject
            {
                ["game"] = Name(info.Name), ["fps"] = Math.Round(last.Sum(r => r.Avg * r.Seconds) / time, 1), ["low"] = Math.Round(Math.Min(2000, last.Sum(r => r.Low1 * r.Seconds) / time), 1),
                ["limit"] = last.GroupBy(r => r.Limit).MaxBy(x => x.Sum(r => r.Seconds))!.Key, ["hours"] = Math.Round(g.Sum(r => r.Seconds) / 3600.0, 1),
            });
            if (games.Count >= 60) break;
        }
        if (games.Count > 0) m["games"] = games;
        return m;
    }

    internal static JsonObject Scores(BenchResult b) => new() { ["single"] = b.Single, ["multi"] = b.Multi, ["memory"] = b.Memory, ["graphics"] = b.Graphics, ["drive"] = b.Drive, ["total"] = b.Total };

    /// <summary>A window with every letter of a message.</summary>
    public static void Show(IWin32Window owner, JsonObject message)
    {
        using var f = new Form();
        Dark.Apply(f, "This is all that is sent", new Size(640, 560));
        f.Controls.Add(new System.Windows.Forms.TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 10f), Text = message.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Replace("\n", "\r\n").Replace("\r\r", "\r") });
        f.ShowDialog(owner);
    }

    /// <summary>As text of a known length: the server takes nothing it cannot see the end of.</summary>
    static StringContent Body(JsonObject o) => new(o.ToJsonString(), System.Text.Encoding.UTF8, "application/json");

    internal const string Unreachable = "The server cannot be reached. Check your internet connection, or try again later";

    /// <summary>What an answer means. From 500 up it is the server, or what stands in front of it, that has the trouble.</summary>
    internal static string Answer(int code) => code is >= 200 and < 300 ? "" : code == 429 ? "The server has heard enough from this PC for now. Try again in an hour"
        : code >= 500 ? "The server has a problem at the moment. Try again later" : $"The server did not take it (code {code})";

    /// <summary>"" when it worked, else why not.</summary>
    public static async Task<string> Send(string url, JsonObject message, string path = "/v1/results")
    {
        try
        {
            using var r = await Http.PostAsync(url + path, Body(message));
            return Answer((int)r.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return Unreachable; }
    }

    public static async Task<string> Forget(string url, string id, string path = "/v1/results")
    {
        try
        {
            using var q = new HttpRequestMessage(HttpMethod.Delete, url + path) { Content = Body(new JsonObject { ["id"] = id }) };
            using var r = await Http.SendAsync(q);
            return Answer((int)r.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return Unreachable; }
    }

    public static async Task<Others> Ask(string url, string cpu, string gpu, IEnumerable<string> games)
    {
        var o = new Others();
        string q(string s) => Uri.EscapeDataString(Name(s));
        var d = await Http.GetFromJsonAsync<JsonObject>($"{url}/v1/compare?cpu={q(cpu)}&gpu={q(gpu)}") ?? new();
        foreach (string group in new[] { "all", "gpu", "cpu", "both" })
            if (d[group] is JsonObject g)
            {
                o.Count[group] = (int)Num(g["n"]);
                o.Groups[group] = g.Where(x => x.Value is JsonObject).ToDictionary(x => x.Key, x => Read((JsonObject)x.Value!));
            }
        foreach (var c in d["cards"] as JsonArray ?? new()) if (c is JsonObject x) o.Cards.Add((Link.Clean(x["gpu"]?.ToString() ?? "", 80), (int)Num(x["n"]), (int)Num(x["graphics"])));
        var names = games.Take(40).ToList();
        if (names.Count > 0 && await Http.GetFromJsonAsync<JsonObject>($"{url}/v1/games?gpu={q(gpu)}&" + string.Join("&", names.Select(n => "game=" + q(n)))) is { } l)
            foreach (string n in names) if (l[Name(n)] is JsonObject x && x["all"] is JsonObject all) o.Games[n] = (Read(all), x["gpu"] is JsonObject same ? Read(same) : null);
        return o;

        static float Num(JsonNode? n) => n is JsonValue v && v.TryGetValue(out double x) ? (float)x : 0;
        static Spread Read(JsonObject s) => new((int)Num(s["n"]), Num(s["p10"]), Num(s["p25"]), Num(s["p50"]), Num(s["p75"]), Num(s["p90"]));
    }
}
