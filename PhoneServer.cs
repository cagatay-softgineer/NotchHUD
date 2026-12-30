using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace NotchHUD;

/// <summary>
/// The Cockpit for a phone or tablet: a small web page served on the home network. Only devices on the same
/// network get an answer, and only with the key that is part of the address. It shows readings; the one thing
/// it can do is steer the music.
/// </summary>
sealed class PhoneServer : IDisposable
{
    const string Rule = "NotchHUD phone view";
    const int MostClients = 6;

    readonly int _port;
    readonly string _key;
    readonly Action<string> _act;
    readonly CancellationTokenSource _stop = new();
    readonly List<Client> _clients = new();
    TcpListener? _listener;
    byte[] _last = Array.Empty<byte>();
    int _open;

    sealed class Client { public required Stream Stream; public volatile byte[]? Next; public readonly SemaphoreSlim Wake = new(0, 1); }

    public string With => $"{_port}|{_key}";
    public string Address { get; }
    public volatile string Trouble = "";
    public bool Watched { get { lock (_clients) return _clients.Count > 0; } }

    /// <param name="act">Called with "media toggle", "media next" or "media previous".</param>
    /// <param name="local">Only this PC, for the tests.</param>
    public PhoneServer(int port, string key, Action<string> act, bool local = false)
    {
        (_port, _key, _act) = (port, key, act);
        Address = $"http://{(local ? "127.0.0.1" : LocalAddress())}:{port}/{key}/";
        try
        {
            _listener = new TcpListener(local ? IPAddress.Loopback : IPAddress.Any, port);
            _listener.Start(16);
            _ = Task.Run(Accept);
            if (!local) ThreadPool.QueueUserWorkItem(_ => Firewall(true));
            Log.Write($"phone view on port {port}");
            Problems.Over("own-phone");
        }
        catch (SocketException ex)
        {
            _listener = null;
            Trouble = ex.SocketErrorCode == SocketError.AddressAlreadyInUse ? $"Port {port} is used by another program. Choose another one" : ex.Message;
            Problems.Going("own-phone", "The phone view does not work: " + Trouble, 1);
        }
    }

    public static string NewKey() => string.Concat(RandomNumberGenerator.GetBytes(20).Select(b => "abcdefghijkmnpqrstuvwxyz23456789"[b % 32]));

    /// <summary>The address of this PC on the network the internet comes from.</summary>
    static string LocalAddress()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
                var p = nic.GetIPProperties();
                if (!p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))) continue;
                if (p.UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork && Home(a.Address)) is { } own) return own.Address.ToString();
            }
        }
        catch { }
        return "127.0.0.1";
    }

    /// <summary>Addresses that only exist inside a home or office network.</summary>
    internal static bool Home(IPAddress a)
    {
        if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
        if (IPAddress.IsLoopback(a)) return true;
        if (a.AddressFamily != AddressFamily.InterNetwork) return a.IsIPv6LinkLocal || a.IsIPv6UniqueLocal;
        byte[] b = a.GetAddressBytes();
        return b[0] == 10 || b[0] == 172 && b[1] is >= 16 and <= 31 || b[0] == 192 && b[1] == 168 || b[0] == 169 && b[1] == 254;
    }

    /// <summary>Lets the local network reach this one port, and takes that back when the view is switched off.</summary>
    void Firewall(bool on)
    {
        try
        {
            using var me = WindowsIdentity.GetCurrent();
            if (!new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator)) return;
            Net($"advfirewall firewall delete rule name=\"{Rule}\"");
            if (on) Net($"advfirewall firewall add rule name=\"{Rule}\" dir=in action=allow protocol=TCP localport={_port} profile=private,domain remoteip=localsubnet");
        }
        catch (Exception ex) { Log.Write("firewall: " + ex.Message); }

        static void Net(string args)
        {
            using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), args) { CreateNoWindow = true, UseShellExecute = false });
            p?.WaitForExit(8000);
        }
    }

    async Task Accept()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient c;
            try { c = await _listener!.AcceptTcpClientAsync(_stop.Token); }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { break; }
            catch (SocketException) { continue; }
            if (c.Client.RemoteEndPoint is not IPEndPoint from || !Home(from.Address) || Volatile.Read(ref _open) >= 32) { c.Dispose(); continue; }
            Interlocked.Increment(ref _open);
            _ = Task.Run(async () =>
            {
                try { using (c) { c.NoDelay = true; await Serve(c.GetStream()); } }
                catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException or ObjectDisposedException) { }
                catch (Exception ex) { Log.Write("phone view: " + ex.Message); }
                finally { Interlocked.Decrement(ref _open); }
            });
        }
    }

    async Task Serve(NetworkStream s)
    {
        string head = await Head(s);
        string[] first = head.Split('\n')[0].Split(' ');
        if (first.Length < 3) return;
        string method = first[0], path = first[1];
        string want = "/" + _key;
        // The same time for every wrong key.
        bool known = path.Length >= want.Length && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(path[..want.Length]), Encoding.ASCII.GetBytes(want));
        if (!known) { await Task.Delay(300, _stop.Token); await Answer(s, "404 Not Found", "text/plain", "Open the address from NotchHUD's settings."u8.ToArray()); return; }
        switch (path[want.Length..].Split('?')[0])
        {
            case "": await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 301 Moved\r\nLocation: {want}/\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), _stop.Token); break;
            case "/" when method == "GET": await Answer(s, "200 OK", "text/html; charset=utf-8", Page()); break;
            case "/live" when method == "GET": await Live(s); break;
            case "/lyrics" when method == "GET": await Answer(s, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(LyricsJson(Volatile.Read(ref _lyrics)))); break;
            case "/do" when method == "POST":
                string what = path.Split('?').ElementAtOrDefault(1) ?? "";
                if (what is "toggle" or "next" or "previous") _act("media " + what);
                await Answer(s, "204 No Content", "text/plain", Array.Empty<byte>());
                break;
            default: await Answer(s, "404 Not Found", "text/plain", Array.Empty<byte>()); break;
        }
    }

    static byte[]? _page;
    static byte[] Page()
    {
        if (_page != null) return _page;
        using var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("phone.html")!;
        using var m = new MemoryStream();
        s.CopyTo(m);
        return _page = m.ToArray();
    }

    async Task<string> Head(NetworkStream s)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        limit.CancelAfter(5000);
        var all = new byte[8192];
        int n = 0;
        while (n < all.Length)
        {
            int got = await s.ReadAsync(all.AsMemory(n), limit.Token);
            if (got == 0) break;
            n += got;
            if (all.AsSpan(0, n).IndexOf("\r\n\r\n"u8) >= 0) return Encoding.ASCII.GetString(all, 0, n);
        }
        return "";
    }

    async Task Answer(Stream s, string status, string type, byte[] body)
    {
        await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; img-src data:; base-uri 'none'\r\nConnection: close\r\n\r\n"), _stop.Token);
        if (body.Length > 0) await s.WriteAsync(body, _stop.Token);
    }

    /// <summary>Sends the readings for as long as the page is open. A slow phone skips some instead of falling behind.</summary>
    async Task Live(Stream s)
    {
        var me = new Client { Stream = s };
        lock (_clients)
        {
            if (_clients.Count >= MostClients) return;
            _clients.Add(me);
        }
        try
        {
            await s.WriteAsync("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-store\r\nConnection: close\r\n\r\nretry: 2000\n\n"u8.ToArray(), _stop.Token);
            if (_last.Length > 0) await s.WriteAsync(_last, _stop.Token);
            while (!_stop.IsCancellationRequested)
            {
                if (!await me.Wake.WaitAsync(10_000, _stop.Token)) { await s.WriteAsync(": still here\n\n"u8.ToArray(), _stop.Token); continue; }
                if (Interlocked.Exchange(ref me.Next, null) is { } data)
                {
                    using var limit = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
                    limit.CancelAfter(10_000);
                    await s.WriteAsync(data, limit.Token);
                }
            }
        }
        finally { lock (_clients) _clients.Remove(me); }
    }

    Lyrics? _lyrics; // of the song playing, for the page to fetch once when the key in the readings changes

    /// <summary>New readings for every open page.</summary>
    public void Feed(CockpitData d, ThemeSpec t)
    {
        Volatile.Write(ref _lyrics, d.Lyrics);
        lock (_clients)
        {
            if (_clients.Count == 0) { _last = Array.Empty<byte>(); return; }
            _last = Encoding.UTF8.GetBytes("data: " + Json(d, t) + "\n\n");
            foreach (var c in _clients)
            {
                c.Next = _last;
                if (c.Wake.CurrentCount == 0) try { c.Wake.Release(); } catch (SemaphoreFullException) { }
            }
        }
    }

    static readonly string[] Words =
    {
        "Processor", "Graphics card", "Memory", "Video memory", "Network", "Busiest programs", "What stands out", "What happened", "Game settings", "Your games", "Sessions", "Drives and cooling", "Music and video", "Voice chat", "Stream",
        "AVERAGE", "1% LOW", "0.1% LOW", "STUTTERS 10 S", "TEMP", "GHZ", "WATTS", "TOP THREAD", "FAN RPM", "JITTER", "LOST", "ROUTER", "On the desktop", "Frame times", "muted", "deaf", "Connection lost. Trying again…", "LIVE", "REC", "Load",
        "Frame rate", "Nothing to show now", "Layout", "Window", "Windows", "Use it", "When the phone is turned", "Always", "Never", "Reset", "Done",
    };

    static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>What the page shows, already in the language of the app.</summary>
    internal static string Json(CockpitData d, ThemeSpec t)
    {
        static object? N(float v, int digits = 0) => float.IsNaN(v) || float.IsInfinity(v) ? null : Math.Round(v, digits);
        static string C(Color c) => $"#{c.R:x2}{c.G:x2}{c.B:x2}";
        static List<object?> Line(List<float> v, int most) => v.TakeLast(most).Select(x => N(x)).ToList();
        int n = Math.Min(d.FrameCount, 240);
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["t"] = new { name = t.Name, look = CockpitView.LookOf(t.Name).ToString().ToLowerInvariant(), a = C(t.Accent), b = C(t.Accent2), c = C(t.Accent3), top = C(t.BodyTop), end = C(t.BodyBottom), ink = C(t.Ink), soft = C(t.Soft), label = C(t.Label), good = C(t.Good), warn = C(t.Warn), hot = C(t.Hot), light = t.Light, round = t.Round },
            ["w"] = Words.ToDictionary(w => w, L.T), ["lang"] = L.Code,
            ["now"] = d.Now.ToString("HH:mm"), ["date"] = d.Now.ToString("dddd d MMMM", L.Dates),
            ["game"] = d.InGame ? d.Game : "", ["phase"] = L.T(d.Phase), ["sec"] = d.PlayedSec, ["error"] = L.T(d.Error),
            ["fps"] = N(d.Fps), ["avg"] = N(d.Avg), ["low"] = N(d.Low1), ["low2"] = N(d.Low01), ["ms"] = N(d.Median, 1), ["stut"] = d.Stutters, ["score"] = d.Score, ["quality"] = d.Score >= 0 ? L.T(Advisor.Quality(d.Score)) : "", ["limit"] = L.T(d.Limit),
            ["frames"] = d.InGame && n > 1 ? d.Frames.AsSpan(d.FrameCount - n, n).ToArray().Select(f => N(f, 1)).ToArray() : null,
            ["cpu"] = new { name = d.CpuName, load = N(d.CpuLoad), temp = N(d.CpuTemp), ghz = N(d.CpuClock / 1000, 1), w = N(d.CpuPower), top = N(d.CpuTop), lvl = Lvl(d.CpuTemp, d.CpuWarn, d.CpuHot), line = Line(d.CpuLoads, 60), slow = L.T(d.CpuThrottle), threads = d.Threads.Select(x => N(x)).ToArray() },
            ["gpu"] = new { name = d.GpuName, load = N(d.GpuLoad), temp = N(d.GpuTemp), ghz = N(d.GpuClock / 1000, 1), w = N(d.GpuPower), fan = N(d.GpuFan), lvl = Lvl(d.GpuTemp, d.GpuWarn, d.GpuHot), line = Line(d.GpuLoads, 60), slow = L.T(d.GpuThrottle) },
            ["ram"] = new[] { N(d.RamUsed, 1), N(d.RamTotal) }, ["vram"] = new[] { N(d.VramUsed / 1024, 1), N(d.VramTotal / 1024) },
            ["net"] = new { ping = N(d.Ping), jitter = N(d.PingJitter), loss = N(d.PingLoss, 1), router = N(d.RouterPing), down = N(d.Down, 1), up = N(d.Up, 1), lvl = Lvl(d.Ping, d.PingWarn, d.PingHot) },
            ["programs"] = d.Programs.Take(8).Select(p => new { n = p.Name, c = N(p.Cpu, 1), m = N(p.RamMB) }), ["parts"] = d.Parts.Take(8).Select(p => new { n = L.T(p.Name), v = p.Value, l = p.Level }),
            ["insights"] = d.Insights.Take(5).Select(i => new { t = L.T(i.Text), l = i.Level }), ["events"] = d.Events.TakeLast(6).Reverse().Select(L.T),
            ["advice"] = d.Advice is { } a ? new { v = L.T(a.Verdict), b = L.T(a.Basis), l = a.Level, i = a.Items.Take(12).Select(i => new { n = L.T(i.Name), now = L.T(i.Now), want = i.Dir != 0 ? L.T(i.Want) : "", d = i.Dir }) } : null,
            ["games"] = d.InGame ? null : d.Games.Take(6).Select(g => new { n = g.Name, t = L.T(g.Text), l = g.Level }),
            ["sessions"] = d.Sessions.Take(6).Select(s => new { g = s.Game, d = s.Start.ToString("d MMM", L.Dates), m = s.Seconds / 60, a = N(s.Avg), l = N(s.Low1) }),
            ["track"] = d.Track.Title.Length > 0 ? new { t = d.Track.Title, a = d.Track.Artist, p = d.Track.Playing, at = d.Track.PositionNow(d.Now), len = d.Track.Length, pos = Math.Round(d.Track.PositionAt(DateTime.Now), 2), ly = d.Lyrics is { Lines.Count: > 0 } ly ? LyricsKey(ly) : null, inflate = d.Inflate } : null,
            ["voice"] = d.Voice.People.Count > 0 ? new { c = d.Voice.Channel, s = d.Voice.Source, p = d.Voice.People.Take(16).Select(p => new { n = p.Name, s = p.Talking, m = p.Muted, d = p.Deaf }) } : null,
            ["stream"] = d.Stream.Obs || d.Stream.Channel.Length > 0 ? new { live = d.Stream.Live, rec = d.Stream.Recording, sec = d.Stream.Live ? d.Stream.LiveSec : d.Stream.RecordSec, kbps = N(d.Stream.Kbps), skip = N(d.Stream.SkippedPct, 1), chat = d.Stream.Chat.TakeLast(6).Select(c => new { n = c.Name, t = c.Text }) } : null,
            ["alert"] = d.Alert is { } al ? new { t = L.T(al.Title), d = L.T(al.Detail), c = C(al.Color) } : null,
        }, Plain);

        static int Lvl(float v, float warn, float hot) => float.IsNaN(v) ? 0 : v >= hot ? 2 : v >= warn ? 1 : 0;
    }

    /// <summary>Names one song's lyrics, for the page to know when to fetch new ones.</summary>
    internal static string LyricsKey(Lyrics ly) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(ly).ToString("x");

    /// <summary>
    /// The lyrics for the page: every line with when it starts and its text, and how far it is sung over time as
    /// points to go between in a straight line, from the same reckoning as the Cockpit's, so the page needs none of it.
    /// </summary>
    internal static string LyricsJson(Lyrics? ly)
    {
        if (ly is not { Lines.Count: > 0 }) return "{\"k\":null,\"l\":[]}";
        var lines = new List<object>();
        for (int i = 0; i < ly.Lines.Count; i++)
        {
            var line = ly.Lines[i];
            var p = new List<float[]>();
            if (line.Words is { Count: > 0 } words)
                for (int k = 0; k < words.Count; k++)
                {
                    float end = k + 1 < words.Count ? words[k + 1].At : Math.Min(ly.EndOf(i), words[k].At + 2);
                    float span = Math.Clamp(end - words[k].At, 0.05f, 1.5f);
                    p.Add(new[] { R(words[k].At), words[k].Start });
                    p.Add(new[] { R(words[k].At + span), words[k].Start + words[k].Length });
                }
            else if (line.Text.Length > 0)
            {
                int n = line.Text.Length;
                float span = Math.Max(0.3f, Math.Min((ly.EndOf(i) - line.At) * 0.9f, n / 11f + 0.5f));
                p.Add(new[] { R(line.At), 0f });
                p.Add(new[] { R(line.At + span), n });
            }
            lines.Add(new { a = R(line.At), e = R(ly.EndOf(i)), t = line.Text, p });
        }
        return JsonSerializer.Serialize(new { k = LyricsKey(ly), l = lines }, Plain);

        static float R(float v) => MathF.Round(v, 3);
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _listener?.Stop(); } catch { }
        Firewall(false);
        Log.Write("phone view closed");
    }
}

/// <summary>The address as a square code for the phone's camera.</summary>
sealed class QrBox : Control
{
    readonly List<System.Collections.BitArray> _dots;

    public QrBox(string text)
    {
        DoubleBuffered = true;
        using var maker = new QRCoder.QRCodeGenerator();
        using var code = maker.CreateQrCode(text, QRCoder.QRCodeGenerator.ECCLevel.M);
        _dots = code.ModuleMatrix.Select(r => new System.Collections.BitArray(r)).ToList();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.White);
        int n = _dots.Count, k = Math.Max(1, Math.Min(Width, Height) / n), x0 = (Width - n * k) / 2, y0 = (Height - n * k) / 2;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (_dots[y][x]) e.Graphics.FillRectangle(Brushes.Black, x0 + x * k, y0 + y * k, k, k);
    }
}
