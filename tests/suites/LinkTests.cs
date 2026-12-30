using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace NotchHUD;
static class LinkTestsMain
{
    static int ok, bad;
    static void Is(bool c, string w)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            Console.WriteLine("FAIL " + w);
        }
    }

    static bool Wait(Func<bool> f, int ms = 6000)
    {
        var t = System.Diagnostics.Stopwatch.StartNew();
        while (t.ElapsedMilliseconds < ms)
        {
            if (f())
                return true;
            Thread.Sleep(20);
        }

        return f();
    }

    // a small WebSocket server: accepts one client at a time and hands it to the script
    static TcpListener Ws(Func<WebSocket, Task> script)
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                TcpClient c;
                try
                {
                    c = await l.AcceptTcpClientAsync();
                }
                catch
                {
                    return;
                }

                _ = Task.Run(async () =>
                {
                    try
                    {
                        using (c)
                        {
                            var s = c.GetStream();
                            var sb = new StringBuilder();
                            var b = new byte[1];
                            while (!sb.ToString().EndsWith("\r\n\r\n"))
                            {
                                if (await s.ReadAsync(b) == 0)
                                    return;
                                sb.Append((char)b[0]);
                            }

                            string key = sb.ToString().Split("\r\n").First(x => x.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))[18..].Trim();
                            await s.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 101 x\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"))) + "\r\n\r\n"));
                            using var ws = WebSocket.CreateFromStream(s, true, null, TimeSpan.FromSeconds(30));
                            await script(ws);
                        }
                    }
                    catch (Exception ex)
                    {
                        if (ex is not (IOException or WebSocketException or OperationCanceledException))
                            Console.WriteLine("server: " + ex.Message);
                    }
                });
            }
        });
        return l;
    }

    static int PortOf(TcpListener l) => ((IPEndPoint)l.LocalEndpoint).Port;
    static Task Tx(WebSocket w, string s) => w.SendAsync(Encoding.UTF8.GetBytes(s), WebSocketMessageType.Text, true, default);
    static async Task<JsonObject?> Rx(WebSocket w)
    {
        var b = new byte[65536];
        var r = await w.ReceiveAsync(new ArraySegment<byte>(b), default);
        return r.MessageType == WebSocketMessageType.Close ? null : JsonNode.Parse(Encoding.UTF8.GetString(b, 0, r.Count)) as JsonObject;
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Config.ReadOnly = true;
        // ---- TeamSpeak, with the messages its protocol has
        JsonObject? login = null;
        WebSocket? tsw = null;
        var ts = Ws(async w =>
        {
            tsw = w;
            login = await Rx(w);
            await Task.Delay(100);
            await Tx(w, """{"type":"auth","status":{"code":0,"message":"ok"},"payload":{"apiKey":"key-1","connections":[{"id":1,"clientId":7,"properties":{"name":"Our server"},"channelInfos":{"rootChannels":[{"id":"10","properties":{"name":"Lobby"}}],"subChannels":{"10":[{"id":"11","properties":{"name":"Friday games"}}]}},"clientInfos":[{"id":7,"channelId":"11","properties":{"nickname":"Me","inputMuted":false}},{"id":8,"channelId":"11","properties":{"nickname":"Bora\u202e"}},{"id":9,"channelId":"10","properties":{"nickname":"Else"}}]}]}}""");
            while (await Rx(w) != null)
            {
            }
        });
        string kept = "";
        var tl = new TeamSpeakLink(() => kept, k => kept = k)
        {
            Port = PortOf(ts)
        };
        tl.Use("on");
        Is(Wait(() => tl.Room.People.Count == 2), "TeamSpeak room: " + tl.Trouble);
        Is(tl.Room.Channel == "Friday games" && tl.Room.People.Any(p => p.Me && p.Name == "Me") && tl.Room.People.Any(p => p.Name == "Bora"), "names cleaned: " + string.Join(",", tl.Room.People.Select(p => p.Name)));
        Is(kept == "key-1" && (string? )login!["payload"]!["name"] == "NotchHUD", "key kept");
        Is(tl.Connected && tl.Trouble == "", "connected");
        void Ts(string s) => Tx(tsw!, s).Wait();
        Ts("""{"type":"talkStatusChanged","payload":{"connectionId":1,"clientId":8,"status":1}}""");
        Is(Wait(() => tl.Room.People.Any(p => p.Name == "Bora" && p.Talking)), "Bora speaks");
        Ts("""{"type":"talkStatusChanged","payload":{"connectionId":1,"clientId":8,"status":0}}""");
        Is(Wait(() => !tl.Room.People.Any(p => p.Talking)), "and stops");
        Ts("""{"type":"clientMoved","payload":{"connectionId":1,"clientId":9,"oldChannelId":"10","newChannelId":"11","properties":{}}}""");
        Is(Wait(() => tl.Room.People.Count == 3), "someone joins");
        Ts("""{"type":"clientPropertiesUpdated","payload":{"connectionId":1,"clientId":9,"properties":{"outputMuted":true}}}""");
        Is(Wait(() => tl.Room.People.Any(p => p.Name == "Else" && p.Deaf)), "deaf");
        Ts("""{"type":"clientMoved","payload":{"connectionId":1,"clientId":8,"oldChannelId":"11","newChannelId":"0"}}""");
        Is(Wait(() => tl.Room.People.Count == 2), "someone leaves");
        Ts("""{"type":"somethingNew","payload":{"x":[1,2]}}""");
        Ts("""{"type":"clientMoved","payload":{"connectionId":1,"clientId":7,"oldChannelId":"11","newChannelId":"10"}}""");
        Is(Wait(() => tl.Room.Channel == "Lobby" && tl.Room.People.Count == 1), "I move: " + tl.Room.Channel);
        Ts("""{"type":"connectStatusChanged","payload":{"connectionId":1,"status":0}}""");
        Is(Wait(() => tl.Room.People.Count == 0), "disconnected");
        tl.Use("");
        Is(tl.Room == VoiceRoom.None && !tl.Connected, "switched off");
        ts.Stop();
        var none = new TeamSpeakLink(() => "", _ =>
        {
        })
        {
            Port = 1
        };
        none.Use("on");
        Is(Wait(() => none.Trouble.Contains("not running"), 9000), "no TeamSpeak: " + none.Trouble);
        none.Use("");
        // ---- OBS: login with a password, live, speed
        int polls = 0;
        string? given = null;
        var obs = Ws(async w =>
        {
            await Tx(w, """{"op":0,"d":{"rpcVersion":1,"authentication":{"challenge":"ch","salt":"sa"}}}""");
            var m = await Rx(w);
            given = (string? )m!["d"]!["authentication"];
            if (given != ObsLink.Answer("pw", "sa", "ch"))
            {
                await w.CloseAsync((WebSocketCloseStatus)4009, "no", default);
                return;
            }

            await Tx(w, """{"op":2,"d":{}}""");
            while (await Rx(w)is { } r)
            {
                string t = (string)r["d"]!["requestType"]!;
                if (t == "GetStreamStatus")
                    polls++;
                string data = t switch
                {
                    "GetStreamStatus" => $$"""{"outputActive":true,"outputDuration":{{3725000 + polls * 2000}},"outputBytes":{{polls * 1500000}},"outputSkippedFrames":10,"outputTotalFrames":1000}""",
                    "GetRecordStatus" => """{"outputActive":true,"outputPaused":false,"outputDuration":60000}""",
                    _ => """{"activeFps":59.9}"""
                };
                await Tx(w, "{\"op\":7,\"d\":{\"requestType\":\"" + t + "\",\"requestStatus\":{\"result\":true},\"responseData\":" + data + "}}");
            }
        });
        // example from the documentation of obs-websocket
        Is(ObsLink.Answer("supersecretpassword", "lM1GncleQOaCu9lT1yeUZhFYnqhsLLP1G5lAGo3ixaI=", "+IxH4CnCiqpX1rM9scsNynZzbOe4KhDeYcTNS3PDaeY=") == "1Ct943GAT+6YQUUX47Ia/ncufilbe6+oD6lY+5kaCu4=", "OBS answer as documented");
        string pw = "pw";
        var ol = new ObsLink(() => (PortOf(obs), pw));
        ol.Use("1");
        Is(Wait(() => ol.State.Kbps > 0, 8000), "OBS speed");
        Is(ol.State is { Live: true, Recording: true, LiveSec: > 3700 } && ol.State.Kbps is> 4000 and < 8000 && Math.Abs(ol.State.SkippedPct - 1) < .01 && ol.State.Fps > 59, "OBS state: " + ol.State);
        pw = "wrong";
        ol.Use("2");
        Is(Wait(() => ol.Trouble.Contains("password")), "wrong password: " + ol.Trouble);
        ol.Use("");
        obs.Stop();
        // ---- Twitch
        bool pong = false;
        string joined = "";
        var tw = Ws(async w =>
        {
            var b = new byte[4096];
            var r = await w.ReceiveAsync(new ArraySegment<byte>(b), default);
            joined = Encoding.UTF8.GetString(b, 0, r.Count);
            await Tx(w, ":tmi.twitch.tv 001 x :Welcome\r\nPING :tmi.twitch.tv\r\n");
            r = await w.ReceiveAsync(new ArraySegment<byte>(b), default);
            pong = Encoding.UTF8.GetString(b, 0, r.Count).StartsWith("PONG :tmi");
            await Tx(w, "@badges=;display-name=Ada_L;emotes= :ada_l!ada_l@ada_l.tmi.twitch.tv PRIVMSG #mychannel :hello :) there\r\n:bob!bob@bob.tmi.twitch.tv PRIVMSG #mychannel :\u0001ACTION waves\u0001\r\n");
            await Task.Delay(3000);
        });
        var wl = new TwitchLink(() => "https://www.twitch.tv/MyChannel")
        {
            Url = $"ws://127.0.0.1:{PortOf(tw)}/"};
        wl.Use("mychannel");
        Is(Wait(() => wl.Chat.Count == 2), "Twitch chat");
        Is(wl.Chat[0] == new ChatLine("Ada_L", "hello :) there") && wl.Chat[1] == new ChatLine("bob", "waves"), "lines: " + string.Join(" / ", wl.Chat));
        Is(pong && joined.Contains("JOIN #mychannel") && wl.PerMinute == 2, "joined, answers ping");
        wl.Use("");
        tw.Stop();
        Is(TwitchLink.Tidy("#Foo_1") == "foo_1" && TwitchLink.Tidy("a b") == "" && TwitchLink.Tidy("x\r\nJOIN #y") == "", "channel names");
        foreach (string odd in new[]
        {
            "",
            "@",
            ":",
            "@a=b",
            "@x PRIVMSG #a :",
            " PRIVMSG #a :x",
            ":!@ PRIVMSG #a :x"
        }

        )
            try
            {
                wl.Take(odd);
                ok++;
            }
            catch (Exception ex)
            {
                Is(false, "odd line " + odd + ": " + ex.GetType().Name);
            }

        // ---- Discord: permission, key exchange, speaking
        string pipeName = "nh-test-" + Environment.ProcessId + "-";
        var http = new TcpListener(IPAddress.Loopback, 0);
        http.Start();
        string form = "";
        _ = Task.Run(async () =>
        {
            while (true)
            {
                using var c = await http.AcceptTcpClientAsync();
                var s = c.GetStream();
                var b = new byte[8192];
                int n = await s.ReadAsync(b);
                string q = Encoding.UTF8.GetString(b, 0, n);
                if (!q.Contains("grant_type"))
                    q += Encoding.UTF8.GetString(b, 0, await s.ReadAsync(b));
                form = q;
                string body = """{"access_token":"acc","refresh_token":"ref"}""";
                await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n{body}"));
            }
        });
        NamedPipeServerStream? dp = null;
        int asked = 0;
        async Task Put(int op, string s)
        {
            byte[] x = Encoding.UTF8.GetBytes(s);
            await dp!.WriteAsync(BitConverter.GetBytes(op).Concat(BitConverter.GetBytes(x.Length)).Concat(x).ToArray());
        }

        _ = Task.Run(async () =>
        {
            while (true)
            {
                dp = new NamedPipeServerStream(pipeName + "0", PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 65536, 65536);
                await dp.WaitForConnectionAsync();
                try
                {
                    while (true)
                    {
                        var h = new byte[8];
                        await dp.ReadExactlyAsync(h);
                        var b = new byte[BitConverter.ToInt32(h, 4)];
                        await dp.ReadExactlyAsync(b);
                        if (BitConverter.ToInt32(h) == 4)
                            continue;
                        var m = JsonNode.Parse(b)!;
                        if (BitConverter.ToInt32(h) == 0)
                        {
                            await Put(3, "{}");
                            await Put(1, """{"cmd":"DISPATCH","evt":"READY","data":{"v":1}}""");
                            continue;
                        }

                        string cmd = (string)m["cmd"]!, nonce = (string)m["nonce"]!;
                        string data = cmd switch
                        {
                            "AUTHORIZE" => """{"code":"c0de"}""",
                            "AUTHENTICATE" => """{"user":{"id":"1","username":"me"}}""",
                            "GET_SELECTED_VOICE_CHANNEL" or "GET_CHANNEL" => """{"id":"55","name":"Raid","voice_states":[{"nick":"Me","user":{"id":"1","username":"me"},"voice_state":{"self_mute":true}},{"nick":null,"user":{"id":"2","username":"cem","global_name":"Cem"},"voice_state":{"mute":false}}]}""",
                            _ => "{}"
                        };
                        if (cmd == "AUTHORIZE")
                            asked++;
                        await Put(1, "{\"cmd\":\"" + cmd + "\",\"nonce\":\"" + nonce + "\",\"evt\":null,\"data\":" + data + "}");
                    }
                }
                catch (IOException)
                {
                    dp.Dispose();
                }
            }
        });
        string token = "";
        DiscordLink Dl() => new(() => ("123", "sec", token), t => token = t)
        {
            Pipe = pipeName,
            TokenUrl = $"http://127.0.0.1:{PortOf(http)}/token"};
        var dl = Dl();
        dl.Use("x");
        Is(Wait(() => dl.Room.People.Count == 2), "Discord room: " + dl.Trouble);
        Is(dl.Room.Channel == "Raid" && dl.Room.People.Any(p => p is { Name: "Me", Me: true, Muted: true }) && dl.Room.People.Any(p => p.Name == "Cem"), "people " + string.Join(",", dl.Room.People));
        Is(asked == 1 && token.Contains("acc") && form.Contains("client_secret=sec") && form.Contains("code=c0de"), "asked once, key kept");
        Put(1, """{"cmd":"DISPATCH","evt":"SPEAKING_START","data":{"user_id":"2"}}""").Wait();
        Is(Wait(() => dl.Room.People.Any(p => p.Name == "Cem" && p.Talking)), "Cem speaks");
        Put(1, """{"cmd":"DISPATCH","evt":"VOICE_STATE_DELETE","data":{"user":{"id":"2"}}}""").Wait();
        Is(Wait(() => dl.Room.People.Count == 1), "Cem leaves");
        Put(1, """{"cmd":"DISPATCH","evt":"VOICE_CHANNEL_SELECT","data":{"channel_id":null}}""").Wait();
        Is(Wait(() => dl.Room == VoiceRoom.None), "I leave");
        dl.Use("");
        var d2 = Dl();
        d2.Use("y");
        Is(Wait(() => d2.Connected), "again " + d2.Trouble);
        Is(asked == 1, "not asked a second time");
        d2.Use("");
        // ---- keys
        Is(Secret.Show(Secret.Hide("geheim ğ")) == "geheim ğ" && !Secret.Hide("geheim").Contains("geheim") && Secret.Show("rubbish") == "", "keys hidden");
        // ---- media: what Windows says now, without pressing anything
        using (var mw = new MediaWatch())
        {
            mw.Start();
            Is(Wait(() => mw.Works, 8000), "Windows media answers");
            Console.WriteLine("media: " + (mw.Now.Title.Length > 0 ? $"something from {mw.Now.App}, playing {mw.Now.Playing}, {mw.Now.Position:0} of {mw.Now.Length} s" : "nothing playing"));
        }

        Is(MediaWatch.App("Spotify.exe") == "Spotify" && MediaWatch.App("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify") == "Spotify" && MediaWatch.App("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic") == "Media Player" && MediaWatch.App("vlc.exe") == "Vlc", "player names");
        var tr = new Track("t", "a", "x", true, 200, 10, new DateTime(2026, 1, 1));
        Is(tr.PositionNow(new DateTime(2026, 1, 1, 0, 0, 5)) == 15 && tr.PositionNow(new DateTime(2027, 1, 1)) == 200, "position runs on");
        // ---- phone view
        string did = "";
        using (var ps = new PhoneServer(18787, "testkeytestkeytest", x => did = x, local: true))
        {
            Is(ps.Trouble == "", "server starts " + ps.Trouble);
            using var hc = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
            string B = "http://127.0.0.1:18787";
            int Code(string p, HttpMethod? m = null) => (int)hc.Send(new HttpRequestMessage(m ?? HttpMethod.Get, B + p)).StatusCode;
            Is(Code("/") == 404 && Code("/wrongkeywrongkeyxx/") == 404 && Code("/testkeytestkeytes") == 404, "without the key nothing");
            Is(Code("/testkeytestkeytest") == 301, "without the slash");
            var pg = hc.Send(new HttpRequestMessage(HttpMethod.Get, B + "/testkeytestkeytest/"));
            string html = pg.Content.ReadAsStringAsync().Result;
            Is((int)pg.StatusCode == 200 && html.Contains("EventSource") && pg.Headers.Contains("X-Frame-Options") && pg.Headers.GetValues("Content-Security-Policy").First().Contains("default-src 'none'"), "page with its guards");
            Is(html.Contains("notchhud-layout") && html.Contains("orientation: landscape") && html.Contains("Nothing to show now"), "the page can lay out its windows sideways");
            Is(Code("/testkeytestkeytest/do?next", HttpMethod.Post) == 204 && did == "media next", "music button");
            did = "";
            Code("/testkeytestkeytest/do?format", HttpMethod.Post);
            Code("/testkeytestkeytest/do?next");
            Is(did == "", "nothing else can be done");
            Is(Code("/testkeytestkeytest/../../Windows/win.ini") == 404, "no files");
            var live = hc.Send(new HttpRequestMessage(HttpMethod.Get, B + "/testkeytestkeytest/live"), HttpCompletionOption.ResponseHeadersRead).Content.ReadAsStream();
            Is(Wait(() => ps.Watched), "page is watched");
            var data = CockpitPreview.Social(CockpitPreview.Sample(true));
            data.Game = "<img src=x onerror=1>";
            data.Low01 = float.NaN;
            ps.Feed(data, Theme.Get("Ice"));
            var rd = new StreamReader(live);
            string line = "";
            for (int i = 0; i < 6 && !line.StartsWith("data:"); i++)
                line = rd.ReadLine()!;
            var js = JsonNode.Parse(line[5..])!;
            Is((int)js["fps"]! == 84 && js["low2"] == null && (string? )js["game"] == "<img src=x onerror=1>" && js["voice"]!["p"]!.AsArray().Count == 5, "readings arrive");
            Is((string?)js["w"]!["When the phone is turned"] == "When the phone is turned" && (string?)js["w"]!["Frame rate"] == "Frame rate", "with the words for laying it out");
            // Lyrics: a key and the song's place in the readings, the lines themselves once from their own address.
            string? lyKey = (string?)js["track"]!["ly"];
            Is(lyKey != null && js["track"]!["pos"] != null && (bool)js["track"]!["inflate"]!, $"the readings name the lyrics: {lyKey}");
            var lyj = JsonNode.Parse(hc.GetStringAsync(B + "/testkeytestkeytest/lyrics").Result)!;
            var lyl = lyj["l"]!.AsArray();
            Is((string?)lyj["k"] == lyKey && lyl.Count == 3 && (string?)lyl[1]!["t"] == "Radio low, the engine hums" && lyl[1]!["p"]!.AsArray().Count == 2 && (float)lyl[1]!["p"]![1]![1]! == 26, "and the lyrics come with how far each line is sung over time");
            var timed = Lyrics.Parse("[00:01.00]<00:01.00>One <00:01.50>two\n[00:04.00]")!;
            var tj = JsonNode.Parse(PhoneServer.LyricsJson(timed))!["l"]![0]!["p"]!.AsArray();
            Is(tj.Count == 4 && (float)tj[0]![0]! == 1 && (float)tj[1]![1]! == 3 && (float)tj[2]![0]! == 1.5f && (float)tj[3]![1]! == 7, $"timed words, as the Cockpit reckons them: {tj.ToJsonString()}");
            Is(PhoneServer.LyricsJson(null) == "{\"k\":null,\"l\":[]}", "and none without lyrics");
            File.WriteAllText(Path.Combine(Log.Folder, "live.json"), line[5..]);
            Console.WriteLine($"one update: {line.Length / 1024.0:0.0} KB");
            live.Dispose();
            for (int i = 0; i < 3; i++)
            {
                ps.Feed(data, Theme.Get("Ice"));
                Thread.Sleep(100);
            }

            Is(Wait(() => !ps.Watched, 12000), "page closed is noticed");
            using var second = new PhoneServer(18787, "otherkeyotherkeyxx", _ =>
            {
            }, local: true);
            Is(second.Trouble.Contains("used by another"), "port taken: " + second.Trouble);
            foreach (string raw in new[]
            {
                "",
                "\r\n\r\n",
                "GET\r\n\r\n",
                "GET / HTTP/1.1\r\n" + new string ('x', 20000)
            }

            )
            {
                using var c = new TcpClient("127.0.0.1", 18787);
                try
                {
                    c.GetStream().Write(Encoding.ASCII.GetBytes(raw));
                }
                catch (IOException)
                {
                }
            }

            Is(Code("/testkeytestkeytest/") == 200, "still answers after rubbish");
        }

        Is(PhoneServer.Home(IPAddress.Parse("192.168.1.4")) && PhoneServer.Home(IPAddress.Parse("10.1.1.1")) && PhoneServer.Home(IPAddress.Parse("172.20.0.1")) && !PhoneServer.Home(IPAddress.Parse("172.32.0.1")) && !PhoneServer.Home(IPAddress.Parse("8.8.8.8")) && !PhoneServer.Home(IPAddress.Parse("::ffff:8.8.8.8")) && PhoneServer.NewKey().Length == 20 && PhoneServer.NewKey() != PhoneServer.NewKey(), "home addresses");
        // ---- game mode, without changing anything on this PC
        var plans = Power.Plans();
        string plan = Power.Active();
        Is(plans.Count > 0 && plans.Any(p => p.Id == plan), "power plans: " + string.Join(", ", plans.Select(p => p.Name)));
        string scr = Screen.PrimaryScreen!.DeviceName;
        var dn = Display.Now(scr);
        var rates = Display.Rates(scr);
        Is(dn.Hz > 0 && rates.Contains(dn.Hz) && rates.All(h => Display.Set(scr, h, tryOnly: true)), $"{dn.W}x{dn.H} at {dn.Hz} Hz, could do {string.Join(", ", rates)}");
        Is(!Display.Set(scr, 7, tryOnly: true), "a rate it cannot do");
        var outs = Sound.Outputs();
        string snd = Sound.Now();
        if (outs.Count == 0) Console.WriteLine("no sound output on this PC");
        else Is(outs.Any(o => o.Id == snd), "sound outputs: " + outs.Count);
        Is(GameMode.Begin(new ModeSet { Power = plan, Hz = dn.Hz, Sound = snd }, "x", IntPtr.Zero).Count == 0, "already so: nothing to do");
        Is(GameMode.Begin(new ModeSet { Power = "00000000-0000-0000-0000-000000000001", Hz = 7, Sound = "nope" }, "x", IntPtr.Zero).Count == 0, "what does not exist is left alone");
        GameMode.End();
        Is(Power.Active() == plan && Sound.Now() == snd && Display.Now(scr).Hz == dn.Hz, "nothing changed");
        Console.WriteLine($"{ok} passed, {bad} failed");
        Environment.Exit(bad);
        return bad;
    }
}
