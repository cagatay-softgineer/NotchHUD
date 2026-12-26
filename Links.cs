using System.IO.Pipes;
using System.Net.Http;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NotchHUD;

public sealed record Speaker(string Name, bool Talking, bool Muted, bool Deaf, bool Me);

/// <summary>The voice channel one is in, with who speaks.</summary>
public sealed record VoiceRoom(string Source, string Channel, IReadOnlyList<Speaker> People, string Note)
{
    public static readonly VoiceRoom None = new("", "", Array.Empty<Speaker>(), "");
}

public sealed record ChatLine(string Name, string Text);

/// <summary>What OBS and the Twitch chat say.</summary>
public sealed record StreamState(bool Obs, bool Live, int LiveSec, bool Recording, int RecordSec, float Kbps, float SkippedPct, float Fps, string Channel, float ChatPerMin, IReadOnlyList<ChatLine> Chat, string Note)
{
    public static readonly StreamState None = new(false, false, 0, false, 0, 0, 0, 0, "", 0, Array.Empty<ChatLine>(), "");
}

/// <summary>Keeps passwords and keys readable for this Windows user only.</summary>
static class Secret
{
    public static string Hide(string s)
    {
        if (s.Length == 0) return "";
        try { return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser)); }
        catch (Exception ex) { Log.Write("keeping a key: " + ex.Message); return ""; }
    }

    public static string Show(string s)
    {
        if (s.Length == 0) return "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(s), null, DataProtectionScope.CurrentUser)); }
        catch { return ""; }
    }
}

/// <summary>A connection to another program that is tried again, more slowly each time, for as long as it is switched on.</summary>
abstract class Link : IDisposable
{
    CancellationTokenSource? _stop;
    string _with = "";

    /// <summary>What keeps it from working, for the card and the settings.</summary>
    public volatile string Trouble = "";
    public volatile bool Connected;
    protected abstract string Name { get; }
    protected abstract Task Run(CancellationToken stop);
    protected virtual void Lost() { }

    /// <summary>Starts, stops or starts again when what it needs has changed.</summary>
    /// <param name="with">Everything the connection depends on; "" when it is switched off.</param>
    public void Use(string with)
    {
        if (with == _with) return;
        _with = with;
        _stop?.Cancel();
        _stop = null;
        Lost();
        (Connected, Trouble) = (false, "");
        if (with.Length == 0) return;
        var stop = _stop = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            for (int tries = 0; !stop.IsCancellationRequested; tries++)
            {
                string was = Trouble;
                try { await Run(stop.Token); }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
                catch (Refused ex) { Trouble = ex.Message; tries = Math.Max(tries, 4); }
                catch (Exception ex) { if (tries < 2) Log.Write($"{Name}: {ex.Message}"); Trouble = Missing; }
                if (stop.IsCancellationRequested) break;
                if (Connected) tries = 0;
                Connected = false;
                Lost();
                if (Trouble != was && Trouble.Length > 0) Log.Write($"{Name}: {Trouble}");
                try { await Task.Delay(TimeSpan.FromSeconds(Math.Min(120, 5 << Math.Min(tries, 5))), stop.Token); } catch { }
            }
        });
    }

    protected virtual string Missing => $"{Name} is not running, or does not allow the connection";

    /// <summary>The other side said no: trying again soon would not help.</summary>
    protected sealed class Refused(string why) : Exception(why);

    public void Dispose() => _stop?.Cancel();

    protected static async Task<ClientWebSocket> Open(string url, CancellationToken stop)
    {
        var ws = new ClientWebSocket();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
        limit.CancelAfter(8000);
        try { await ws.ConnectAsync(new Uri(url), limit.Token); return ws; }
        catch { ws.Dispose(); throw; }
    }

    protected static Task Send(WebSocket ws, string text, CancellationToken stop) => ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, stop);

    /// <summary>One whole message, null when the other side hung up.</summary>
    protected static async Task<string?> Receive(WebSocket ws, CancellationToken stop)
    {
        using var all = new MemoryStream();
        var part = new byte[16 * 1024];
        while (true)
        {
            var r = await ws.ReceiveAsync(part.AsMemory(), stop);
            if (r.MessageType == WebSocketMessageType.Close) return null;
            all.Write(part, 0, r.Count);
            if (all.Length > 8 * 1024 * 1024) throw new InvalidDataException("the message is too long");
            if (r.EndOfMessage) return Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length);
        }
    }

    protected static string S(JsonNode? n) => n switch { null => "", JsonValue v when v.TryGetValue(out string? s) => s ?? "", _ => n.ToJsonString() };
    protected static bool B(JsonNode? n) => n is JsonValue v && (v.TryGetValue(out bool b) && b || v.TryGetValue(out string? s) && s is "true" or "1" || v.TryGetValue(out int i) && i != 0);
    protected static double D(JsonNode? n) => n is JsonValue v ? v.TryGetValue(out double d) ? d : v.TryGetValue(out string? s) && double.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out d) ? d : 0 : 0;

    /// <summary>Text from other people: one line, no control characters, not endless.</summary>
    internal static string Clean(string s, int most = 200)
    {
        s = new string(s.Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray()).Trim();
        return s.Length > most ? s[..most].TrimEnd() + "…" : s;
    }
}

/// <summary>
/// TeamSpeak 5 and 6 through "Remote Apps", which the player allows once inside TeamSpeak. Read only.
/// </summary>
sealed class TeamSpeakLink : Link
{
    sealed class Person { public string Name = "", Channel = ""; public bool Talking, Muted, Deaf; }
    sealed class Server { public string Me = "", Name = ""; public Dictionary<string, string> Channels = new(); public Dictionary<string, Person> People = new(); }

    readonly Dictionary<string, Server> _servers = new();
    string _active = "";
    readonly Func<string> _key;
    readonly Action<string> _keep;
    public volatile VoiceRoom Room = VoiceRoom.None;
    internal int Port = 5899;

    /// <param name="keep">Told the key TeamSpeak gives out once the player has said yes.</param>
    public TeamSpeakLink(Func<string> key, Action<string> keep) => (_key, _keep) = (key, keep);

    protected override string Name => "TeamSpeak";
    protected override string Missing => "TeamSpeak is not running, or Remote Apps is off in its settings";
    protected override void Lost() { Room = VoiceRoom.None; _servers.Clear(); _active = ""; }

    protected override async Task Run(CancellationToken stop)
    {
        using var ws = await Open($"ws://127.0.0.1:{Port}/", stop);
        await Send(ws, new JsonObject
        {
            ["type"] = "auth",
            ["payload"] = new JsonObject
            {
                ["identifier"] = "com.softgineer.notchhud", ["version"] = Updater.CurrentText, ["name"] = "NotchHUD", ["description"] = "Shows who is speaking. Changes nothing.",
                ["content"] = new JsonObject { ["apiKey"] = _key() },
            },
        }.ToJsonString(), stop);
        Trouble = "Allow NotchHUD in TeamSpeak: a message waits there";
        while (await Receive(ws, stop) is { } text)
            if (JsonNode.Parse(text) is JsonObject m) Take(m);
        if (!Connected) throw new Refused("TeamSpeak did not allow the connection. Allow NotchHUD under Remote Apps in its settings");
    }

    internal void Take(JsonObject m)
    {
        var p = m["payload"] as JsonObject;
        if (p == null) return;
        string server = S(p["connectionId"]), who = S(p["clientId"]);
        switch (S(m["type"]))
        {
            case "auth":
                if (m["status"] is JsonObject st && D(st["code"]) != 0) throw new Refused("TeamSpeak said no: " + Clean(S(st["message"]), 80));
                if (S(p["apiKey"]) is { Length: > 0 } key && key != _key()) _keep(key);
                (Connected, Trouble) = (true, "");
                foreach (var c in p["connections"] as JsonArray ?? new()) if (c is JsonObject o) Fill(S(o["id"]), o);
                break;
            case "connectStatusChanged":
                int status = (int)D(p["status"]);
                if (status == 0) { _servers.Remove(server); if (_active == server) _active = _servers.Keys.FirstOrDefault() ?? ""; }
                else if (Of(server) is var s0) { if (S((p["info"] as JsonObject)?["clientId"]) is { Length: > 0 } me) s0.Me = me; _active = server; }
                break;
            case "channels": Channels(Of(server), p["info"] as JsonObject); break;
            case "channelCreated": case "channelPropertiesUpdated":
                if (S((p["properties"] as JsonObject)?["name"]) is { Length: > 0 } channel) Of(server).Channels[S(p["channelId"])] = Clean(channel, 60);
                break;
            case "clientMoved":
                string to = S(p["newChannelId"]);
                if (to is "" or "0") Of(server).People.Remove(who);
                else { var x = Who(Of(server), who); x.Channel = to; x.Talking = false; About(x, p["properties"] as JsonObject); }
                if (who == Of(server).Me) _active = server;
                break;
            case "clientPropertiesUpdated": About(Who(Of(server), who), p["properties"] as JsonObject); break;
            case "clientSelfPropertyUpdated":
                if (Of(server).Me.Length > 0) About(Who(Of(server), Of(server).Me), new JsonObject { [S(p["flag"])] = p["newValue"]?.DeepClone() });
                break;
            case "talkStatusChanged": Who(Of(server), who).Talking = (int)D(p["status"]) is 1 or 3; break;
            case "serverPropertiesUpdated": if (S((p["properties"] as JsonObject)?["name"]) is { Length: > 0 } n) Of(server).Name = Clean(n, 60); break;
            default: return;
        }
        Show();
    }

    Server Of(string id) => _servers.TryGetValue(id, out var s) ? s : _servers[id] = new();
    static Person Who(Server s, string id) => s.People.TryGetValue(id, out var p) ? p : s.People[id] = new();

    static void About(Person p, JsonObject? o)
    {
        if (o == null) return;
        if (S(o["nickname"]) is { Length: > 0 } name) p.Name = Clean(name, 40);
        if (o.ContainsKey("inputMuted")) p.Muted = B(o["inputMuted"]);
        if (o.ContainsKey("outputMuted")) p.Deaf = B(o["outputMuted"]);
    }

    void Fill(string id, JsonObject o)
    {
        var s = Of(id);
        s.Me = S(o["clientId"]);
        s.Name = Clean(S((o["properties"] as JsonObject)?["name"]), 60);
        Channels(s, o["channelInfos"] as JsonObject);
        foreach (var c in o["clientInfos"] as JsonArray ?? new())
            if (c is JsonObject x) { var p = Who(s, S(x["id"])); p.Channel = S(x["channelId"]); About(p, x["properties"] as JsonObject); }
        if (_active.Length == 0) _active = id;
    }

    static void Channels(Server s, JsonObject? info)
    {
        void One(JsonNode? c) { if (c is JsonObject o) s.Channels[S(o["id"])] = Clean(S((o["properties"] as JsonObject)?["name"]), 60); }
        foreach (var c in info?["rootChannels"] as JsonArray ?? new()) One(c);
        foreach (var (_, list) in info?["subChannels"] as JsonObject ?? new()) foreach (var c in list as JsonArray ?? new()) One(c);
    }

    void Show()
    {
        if (!_servers.TryGetValue(_active, out var s) || !s.People.TryGetValue(s.Me, out var me)) { Room = VoiceRoom.None; return; }
        Room = new VoiceRoom("TeamSpeak", s.Channels.GetValueOrDefault(me.Channel, s.Name), s.People.Where(p => p.Value.Channel == me.Channel && p.Value.Name.Length > 0)
            .Select(p => new Speaker(p.Value.Name, p.Value.Talking, p.Value.Muted, p.Value.Deaf, p.Key == s.Me)).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(), "");
    }
}

/// <summary>
/// Discord's own connection for programs on the same PC. Discord only lets an app hear who speaks when its
/// maker asks for it, so everyone uses an application of their own: free, made in two minutes on Discord's page.
/// </summary>
sealed class DiscordLink : Link
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };
    readonly Func<(string id, string secret, string token)> _keys;
    readonly Action<string> _keep;
    public volatile VoiceRoom Room = VoiceRoom.None;
    internal string Pipe = "discord-ipc-";
    internal string TokenUrl = "https://discord.com/api/oauth2/token";

    sealed class Person { public string Name = ""; public bool Talking, Muted, Deaf; }
    readonly Dictionary<string, Person> _people = new();
    string _me = "", _channel = "", _channelName = "";
    int _nonce;

    public DiscordLink(Func<(string id, string secret, string token)> keys, Action<string> keep) => (_keys, _keep) = (keys, keep);

    protected override string Name => "Discord";
    protected override string Missing => "Discord is not running";
    protected override void Lost() { Room = VoiceRoom.None; _people.Clear(); _channel = ""; }

    protected override async Task Run(CancellationToken stop)
    {
        var (id, secret, token) = _keys();
        using var pipe = await Connect(stop);
        await Write(pipe, 0, new JsonObject { ["v"] = 1, ["client_id"] = id }, stop);
        var ready = await Read(pipe, stop) ?? throw new Refused("Discord does not know this application number");
        if (S(ready["evt"]) != "READY") throw new Refused("Discord does not know this application number");

        // The access from last time first; only without one is the player asked.
        var kept = Parse(token);
        string access = S(kept?["access_token"]);
        if (access.Length == 0 || !await LogIn(pipe, access, stop))
        {
            JsonObject? fresh = S(kept?["refresh_token"]) is { Length: > 0 } again ? await Token(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = again }, id, secret, stop) : null;
            if (fresh == null)
            {
                Trouble = "Allow NotchHUD in Discord: a window waits there";
                var yes = await Ask(pipe, "AUTHORIZE", new JsonObject { ["client_id"] = id, ["scopes"] = new JsonArray("rpc", "rpc.voice.read") }, stop);
                string code = S((yes["data"] as JsonObject)?["code"]);
                if (code.Length == 0) throw new Refused("Discord was not allowed to tell NotchHUD who speaks");
                fresh = await Token(new() { ["grant_type"] = "authorization_code", ["code"] = code, ["redirect_uri"] = "http://localhost" }, id, secret, stop)
                    ?? throw new Refused("Discord refused the key. Check the client secret, and that http://localhost is among the redirects of your application");
            }
            _keep(fresh.ToJsonString());
            if (!await LogIn(pipe, S(fresh["access_token"]), stop)) throw new Refused("Discord did not accept the login");
        }
        (Connected, Trouble) = (true, "");
        await Write(pipe, 1, Command("SUBSCRIBE", new JsonObject(), "VOICE_CHANNEL_SELECT"), stop);
        await Write(pipe, 1, Command("GET_SELECTED_VOICE_CHANNEL", new JsonObject()), stop);
        while (await Read(pipe, stop) is { } m)
            if (Take(m) is { } enter)
            {
                foreach (string e in Events) await Write(pipe, 1, Command("SUBSCRIBE", new JsonObject { ["channel_id"] = enter }, e), stop);
            }
    }

    static readonly string[] Events = { "VOICE_STATE_CREATE", "VOICE_STATE_UPDATE", "VOICE_STATE_DELETE", "SPEAKING_START", "SPEAKING_STOP" };

    async Task<bool> LogIn(Stream pipe, string access, CancellationToken stop)
    {
        var r = await Ask(pipe, "AUTHENTICATE", new JsonObject { ["access_token"] = access }, stop);
        _me = S(((r["data"] as JsonObject)?["user"] as JsonObject)?["id"]);
        return S(r["evt"]) != "ERROR" && _me.Length > 0;
    }

    /// <summary>Takes a message in. Returns the channel that was just entered, to listen to.</summary>
    internal string? Take(JsonObject m)
    {
        var d = m["data"] as JsonObject;
        string evt = S(m["evt"]), cmd = S(m["cmd"]);
        if (evt == "ERROR") return null;
        if (cmd is "GET_SELECTED_VOICE_CHANNEL" or "GET_CHANNEL")
        {
            _people.Clear();
            string was = _channel;
            _channel = S(d?["id"]);
            _channelName = Clean(S(d?["name"]), 60);
            foreach (var v in d?["voice_states"] as JsonArray ?? new()) if (v is JsonObject o) State(o);
            Show();
            return _channel.Length > 0 && _channel != was ? _channel : null;
        }
        switch (evt)
        {
            case "VOICE_CHANNEL_SELECT":
                string to = S(d?["channel_id"]);
                if (to.Length == 0) { _channel = ""; _people.Clear(); Show(); }
                else _again = to;
                break;
            case "VOICE_STATE_CREATE": case "VOICE_STATE_UPDATE": if (d != null) State(d); Show(); break;
            case "VOICE_STATE_DELETE": _people.Remove(S((d?["user"] as JsonObject)?["id"])); Show(); break;
            case "SPEAKING_START": case "SPEAKING_STOP": if (_people.TryGetValue(S(d?["user_id"]), out var p)) { p.Talking = evt == "SPEAKING_START"; Show(); } break;
        }
        return null;
    }

    string _again = ""; // a channel was entered: ask who is in it

    void State(JsonObject v)
    {
        var user = v["user"] as JsonObject;
        string id = S(user?["id"]);
        if (id.Length == 0) return;
        if (!_people.TryGetValue(id, out var p)) p = _people[id] = new();
        string nick = S(v["nick"]);
        p.Name = Clean(nick.Length > 0 ? nick : S(user?["global_name"]) is { Length: > 0 } g ? g : S(user?["username"]), 40);
        var s = v["voice_state"] as JsonObject;
        p.Muted = B(s?["mute"]) || B(s?["self_mute"]);
        p.Deaf = B(s?["deaf"]) || B(s?["self_deaf"]);
    }

    void Show() => Room = _channel.Length == 0 ? VoiceRoom.None
        : new VoiceRoom("Discord", _channelName, _people.Select(p => new Speaker(p.Value.Name, p.Value.Talking, p.Value.Muted, p.Value.Deaf, p.Key == _me)).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToList(), "");

    async Task<JsonObject?> Token(Dictionary<string, string> form, string id, string secret, CancellationToken stop)
    {
        form["client_id"] = id;
        form["client_secret"] = secret;
        using var r = await Http.PostAsync(TokenUrl, new FormUrlEncodedContent(form), stop);
        return r.IsSuccessStatusCode ? Parse(await r.Content.ReadAsStringAsync(stop)) : null;
    }

    static JsonObject? Parse(string s) { try { return s.Length == 0 ? null : JsonNode.Parse(s) as JsonObject; } catch (JsonException) { return null; } }

    async Task<NamedPipeClientStream> Connect(CancellationToken stop)
    {
        for (int i = 0; i < 10; i++)
        {
            var p = new NamedPipeClientStream(".", Pipe + i, PipeDirection.InOut, PipeOptions.Asynchronous);
            try { await p.ConnectAsync(150, stop); return p; }
            catch (Exception ex) when (ex is TimeoutException or IOException or UnauthorizedAccessException) { p.Dispose(); }
        }
        throw new IOException("no Discord on this PC answers");
    }

    JsonObject Command(string cmd, JsonObject args, string evt = "")
    {
        var o = new JsonObject { ["cmd"] = cmd, ["args"] = args, ["nonce"] = (++_nonce).ToString() };
        if (evt.Length > 0) o["evt"] = evt;
        return o;
    }

    async Task<JsonObject> Ask(Stream pipe, string cmd, JsonObject args, CancellationToken stop)
    {
        var c = Command(cmd, args);
        string nonce = S(c["nonce"]);
        await Write(pipe, 1, c, stop);
        while (await Read(pipe, stop) is { } m) if (S(m["nonce"]) == nonce) return m;
        throw new IOException("Discord hung up");
    }

    static async Task Write(Stream pipe, int op, JsonObject o, CancellationToken stop)
    {
        byte[] body = Encoding.UTF8.GetBytes(o.ToJsonString()), all = new byte[body.Length + 8];
        BitConverter.TryWriteBytes(all, op);
        BitConverter.TryWriteBytes(all.AsSpan(4), body.Length);
        body.CopyTo(all, 8);
        await pipe.WriteAsync(all, stop);
    }

    async Task<JsonObject?> Read(Stream pipe, CancellationToken stop)
    {
        while (true)
        {
            if (_again.Length > 0) { string to = _again; _again = ""; await Write(pipe, 1, Command("GET_CHANNEL", new JsonObject { ["channel_id"] = to }), stop); }
            var head = new byte[8];
            try { await pipe.ReadExactlyAsync(head, stop); } catch (EndOfStreamException) { return null; }
            int op = BitConverter.ToInt32(head), n = BitConverter.ToInt32(head, 4);
            if (n is < 0 or > 4 * 1024 * 1024) throw new InvalidDataException("not a Discord message");
            var body = new byte[n];
            await pipe.ReadExactlyAsync(body, stop);
            if (op == 2) return null;
            if (op == 3) { BitConverter.TryWriteBytes(head, 4); await pipe.WriteAsync(head.Concat(body).ToArray(), stop); continue; }
            if (JsonNode.Parse(body) is JsonObject o) return o;
        }
    }
}

/// <summary>OBS Studio through its own WebSocket server: is it live, is it recording, does it drop frames.</summary>
sealed class ObsLink : Link
{
    readonly Func<(int port, string password)> _how;
    public volatile StreamState State = StreamState.None;
    public ObsLink(Func<(int port, string password)> how) => _how = how;
    protected override string Name => "OBS";
    protected override string Missing => "OBS is not running, or its WebSocket server is off (Tools, WebSocket Server Settings)";
    protected override void Lost() => State = StreamState.None;

    /// <summary>The answer to OBS's question, from the password. OBS documents it with its protocol.</summary>
    internal static string Answer(string password, string salt, string challenge)
    {
        static string Hash(string s) => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
        return Hash(Hash(password + salt) + challenge);
    }

    protected override async Task Run(CancellationToken stop)
    {
        var (port, password) = _how();
        using var ws = await Open($"ws://127.0.0.1:{port}/", stop);
        double bytes = 0; long at = 0;
        var now = StreamState.None with { Obs = true };
        while (await Receive(ws, stop) is { } text)
        {
            if (JsonNode.Parse(text) is not JsonObject m || m["d"] is not JsonObject d) continue;
            switch ((int)D(m["op"]))
            {
                case 0:
                    var me = new JsonObject { ["rpcVersion"] = 1, ["eventSubscriptions"] = 0 };
                    if (d["authentication"] is JsonObject a) me["authentication"] = Answer(password, S(a["salt"]), S(a["challenge"]));
                    await Send(ws, new JsonObject { ["op"] = 1, ["d"] = me }.ToJsonString(), stop);
                    break;
                case 2:
                    (Connected, Trouble) = (true, "");
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            while (!stop.IsCancellationRequested && ws.State == WebSocketState.Open)
                            {
                                foreach (string what in new[] { "GetStreamStatus", "GetRecordStatus", "GetStats" })
                                    await Send(ws, new JsonObject { ["op"] = 6, ["d"] = new JsonObject { ["requestType"] = what, ["requestId"] = what } }.ToJsonString(), stop);
                                await Task.Delay(2000, stop);
                            }
                        }
                        catch { }
                    }, stop);
                    break;
                case 7 when d["responseData"] is JsonObject r:
                    switch (S(d["requestType"]))
                    {
                        case "GetStreamStatus":
                            double b = D(r["outputBytes"]), total = D(r["outputTotalFrames"]);
                            long t = Environment.TickCount64;
                            float kbps = at > 0 && b >= bytes && t > at ? (float)((b - bytes) * 8 / (t - at)) : now.Kbps;
                            (bytes, at) = (b, t);
                            now = now with { Live = B(r["outputActive"]), LiveSec = (int)(D(r["outputDuration"]) / 1000), Kbps = B(r["outputActive"]) ? kbps : 0, SkippedPct = total > 0 ? (float)(D(r["outputSkippedFrames"]) / total * 100) : 0 };
                            break;
                        case "GetRecordStatus": now = now with { Recording = B(r["outputActive"]) && !B(r["outputPaused"]), RecordSec = (int)(D(r["outputDuration"]) / 1000) }; break;
                        case "GetStats": now = now with { Fps = (float)D(r["activeFps"]) }; break;
                    }
                    State = now;
                    break;
            }
        }
        if (!Connected) throw new Refused(ws.CloseStatus is { } c && (int)c == 4009 ? "OBS says the password is wrong" : Missing);
    }
}

/// <summary>The chat of a Twitch channel, read without an account the way Twitch allows it.</summary>
sealed class TwitchLink : Link
{
    readonly Func<string> _channel;
    readonly List<ChatLine> _lines = new();
    readonly Queue<long> _times = new();
    public volatile IReadOnlyList<ChatLine> Chat = Array.Empty<ChatLine>();
    internal string Url = "wss://irc-ws.chat.twitch.tv:443/";
    public TwitchLink(Func<string> channel) => _channel = channel;
    protected override string Name => "Twitch";
    protected override string Missing => "The chat cannot be reached";
    protected override void Lost() { lock (_lines) { _lines.Clear(); _times.Clear(); } Chat = Array.Empty<ChatLine>(); }

    public float PerMinute { get { lock (_lines) { long now = Environment.TickCount64; while (_times.TryPeek(out long t) && now - t > 60_000) _times.Dequeue(); return _times.Count; } } }

    /// <summary>A channel name as Twitch has them, "" when it is none.</summary>
    internal static string Tidy(string s)
    {
        s = s.Trim().TrimEnd('/').Split('/')[^1].TrimStart('#', '@').ToLowerInvariant();
        return s.Length is >= 3 and <= 25 && s.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_') ? s : "";
    }

    protected override async Task Run(CancellationToken stop)
    {
        string channel = Tidy(_channel());
        if (channel.Length == 0) throw new Refused("That is not a channel name");
        using var ws = await Open(Url, stop);
        await Send(ws, $"CAP REQ :twitch.tv/tags\r\nPASS none\r\nNICK justinfan{Random.Shared.Next(10_000, 99_999)}\r\nJOIN #{channel}\r\n", stop);
        while (await Receive(ws, stop) is { } text)
            foreach (string line in text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("PING")) { await Send(ws, "PONG" + line[4..] + "\r\n", stop); continue; }
                (Connected, Trouble) = (true, "");
                Take(line);
            }
    }

    internal void Take(string line)
    {
        int at = line.IndexOf(" PRIVMSG #", StringComparison.Ordinal), colon = at < 0 ? -1 : line.IndexOf(" :", at, StringComparison.Ordinal);
        if (colon < 0) return;
        string name = "";
        if (line[0] == '@') name = line[1..line.IndexOf(' ')].Split(';').FirstOrDefault(t => t.StartsWith("display-name="))?[13..] ?? "";
        if (name.Length == 0) { int bang = line.LastIndexOf('!', at), from = line.LastIndexOf(':', Math.Max(0, bang)); if (bang > from) name = line[(from + 1)..bang]; }
        string text = line[(colon + 2)..];
        if (text.StartsWith("\u0001ACTION ")) text = text[8..].TrimEnd('\u0001');
        lock (_lines)
        {
            _lines.Add(new ChatLine(Clean(name, 30), Clean(text)));
            if (_lines.Count > 12) _lines.RemoveAt(0);
            _times.Enqueue(Environment.TickCount64);
            Chat = _lines.ToList();
        }
    }
}
