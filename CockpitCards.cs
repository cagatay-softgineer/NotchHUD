using System.Drawing.Drawing2D;

namespace NotchHUD;

/// <summary>What is on each card of the Cockpit.</summary>
sealed partial class CockpitView
{
    // ------------------------------------------------------------ the strip along the top

    void Head(CockpitData d)
    {
        float edge = Style == Look.Editorial ? U(56) : U(26), h = HeadHeight, mid = h / 2, x = edge, right = EditBox.X - U(24);
        string clock = d.Now.ToString("HH:mm"), date = d.Now.ToString("dddd d MMMM", L.Dates);
        if (d.Alert is { } alert)
        {
            var r = new RectangleF(x - U(8), U(12), right - x + U(8), h - U(24));
            using (var p = Style is Look.Hud or Look.Terminal ? Cut(r, 0, T.Shape == Shape.Blade ? U(14) : 0) : Round(r, U(14) * T.Round))
            using (var b = new SolidBrush(A(alert.Color, T.Light ? 40 : 56))) { _g.FillPath(b, p); using var pen = new Pen(A(alert.Color, 190), Math.Max(1, U(1.5f))); _g.DrawPath(pen, p); }
            Dot(alert.Color, x + U(14), mid, 14);
            float w = Say(alert.Title, Strong(24), T.Ink, x + U(44), mid + U(8), 0, r.Width * 0.45f);
            Say(alert.Detail, Body(19), T.Soft, x + U(64) + w, mid + U(7), 0, r.Right - U(20) - (x + U(64) + w));
            return;
        }

        if (Style == Look.Terminal)
        {
            // Like a prompt with the game as its argument.
            float px = x;
            px += Say("notchhud", Strong(22), T.Accent, px, mid + U(8));
            px += Say(":~$ ", Body(22), T.Label, px, mid + U(8));
            px += Say(d.InGame ? $"watch \"{d.Game}\"" : "watch --desktop", Body(22), T.Ink, px, mid + U(8), 0, (right - px) * 0.6f);
            Say("█", Body(22), T.Accent, px + U(6), mid + U(8));
            string end = $"{date.ToLowerInvariant()}  {clock}";
            if (d.InGame) end = $"up {Clock(d.PlayedSec)}  " + end;
            float used = Say(end, Body(20), T.Soft, right, mid + U(7), 2);
            if (d.Music.Length > 0) Say("♪ " + d.Music, Body(18), T.Label, right - used - U(30), mid + U(7), 2, right - used - px - U(120));
            Say("×", Strong(26), T.Label, CloseBox.X + CloseBox.Width / 2f, mid + U(9), 1);
            Tiles(mid);
            return;
        }

        bool print = Style == Look.Editorial;
        x += Say(clock, Num(print ? 40 : 36), T.Ink, x, mid + U(13)) + U(16);
        x += Say(date, print ? F(T.TitleFont, 19) : Body(18), T.Label, x, mid + U(11)) + U(28);
        Line(Rule(40), x, mid - U(14), x, mid + U(14));
        x += U(28);
        if (d.InGame)
        {
            if (d.Icon != null) { float s = U(34); _g.DrawImage(d.Icon, x, mid - s / 2, s, s); x += s + U(12); }
            x += Say(d.Game, print ? F(T.TitleFont, 26) : Strong(24), T.Ink, x, mid + U(9), 0, (right - x) * 0.45f) + U(18);
            x += Say(Clock(d.PlayedSec), NumThin(24), T.Soft, x, mid + U(9)) + U(20);
            if (d.Benching) x += Tag("BENCHMARK RUNNING", T.Hot, x, mid - U(13)) + U(12);
            else if (d.Phase.Length > 0) x += Tag(d.Phase.ToUpperInvariant(), T.Label, x, mid - U(13)) + U(12);
        }
        else x += Say(d.Error.Length > 0 ? d.Error : "On the desktop", print ? F(T.TitleFont, 22) : Body(20), d.Error.Length > 0 ? T.Warn : T.Soft, x, mid + U(8), 0, (right - x) * 0.6f) + U(20);
        if (d.Music.Length > 0) Say("♪  " + d.Music, Body(18), T.Soft, right, mid + U(7), 2, right - x - U(20));
        float c = CloseBox.X + CloseBox.Width / 2f, k = U(7);
        Line(T.Label, c - k, mid - k, c + k, mid + k, 2);
        Line(T.Label, c - k, mid + k, c + k, mid - k, 2);
        Tiles(mid);
    }

    /// <summary>The sign for arranging the cards: four tiles.</summary>
    void Tiles(float mid)
    {
        float c = EditBox.X + EditBox.Width / 2f, s = U(6.5f), g = U(1.5f);
        Fill(T.Label, new RectangleF(c - s - g, mid - s - g, s, s * 1.5f));
        Fill(T.Label, new RectangleF(c + g, mid - s - g, s, s * 0.8f));
        Fill(T.Label, new RectangleF(c - s - g, mid + s * 0.5f + g, s, s * 0.7f));
        Fill(T.Label, new RectangleF(c + g, mid - s * 0.2f + g, s, s * 1.4f));
    }

    // ------------------------------------------------------------ cards

    void Content(Card c, CockpitData d, float time)
    {
        var r = c.In;
        switch (c.Id)
        {
            case "hero": Hero(c, d, time); break;
            case "frames": if (d.InGame) Frames(r, d); else Loads(r, d); break;
            case "timeline": if (d.InGame) SessionLine(r, d); else Temperatures(r, d); break;
            case "cpu":
                if (Style == Look.Cluster) Dial(c.Outer, "PROCESSOR", d.CpuName, d.CpuLoad, 100, "%", CpuColor, new[] { ("TEMP", N0(d.CpuTemp, "°"), Level(d.CpuTemp, d.CpuWarn, d.CpuHot)), ("GHZ", Ghz(d.CpuClock), T.Ink), ("WATTS", N0(d.CpuPower), T.Ink) }, d.CpuThrottle);
                else Part(r, d.CpuName, d.CpuLoad, CpuColor, new[] { ("TEMP", N0(d.CpuTemp, "°"), Level(d.CpuTemp, d.CpuWarn, d.CpuHot)), ("GHZ", Ghz(d.CpuClock), T.Ink), ("WATTS", N0(d.CpuPower), T.Ink), ("TOP THREAD", N0(d.CpuTop, "%"), T.Ink) }, d.CpuThrottle, d.CpuLoads, d.Threads);
                break;
            case "gpu":
                if (Style == Look.Cluster) Dial(c.Outer, "GRAPHICS", d.GpuName, d.GpuLoad, 100, "%", GpuColor, new[] { ("TEMP", N0(d.GpuTemp, "°"), Level(d.GpuTemp, d.GpuWarn, d.GpuHot)), ("GHZ", Ghz(d.GpuClock), T.Ink), ("WATTS", N0(d.GpuPower), T.Ink) }, d.GpuThrottle);
                else Part(r, d.GpuName, d.GpuLoad, GpuColor, new[] { ("TEMP", N0(d.GpuTemp, "°"), Level(d.GpuTemp, d.GpuWarn, d.GpuHot)), ("GHZ", Ghz(d.GpuClock), T.Ink), ("WATTS", N0(d.GpuPower), T.Ink), float.IsNaN(d.GpuFan) ? ("HOT SPOT", N0(d.GpuHotSpot, "°"), T.Ink) : ("FAN RPM", N0(d.GpuFan), T.Ink) }, d.GpuThrottle, d.GpuLoads, null);
                break;
            case "mem": Memory(r, d); break;
            case "net": Network(r, d); break;
            case "programs": Programs(r, d); break;
            case "parts": Parts(r, d); break;
            case "insight": Bullets(r, d); break;
            case "events": Events(r, d); break;
            case "settings": if (d.Advice != null) Advice(r, d.Advice); else Games(r, d); break;
            case "recent": Recent(r, d); break;
            case "media": Media(r, d); break;
            case "voice": VoiceCard(r, d); break;
            case "stream": StreamCard(r, d); break;
        }
    }

    static string Ghz(float mhz) => float.IsNaN(mhz) ? "–" : (mhz / 1000).ToString("0.0");

    /// <summary>Processor or graphics card: load large, the rest beside it, history and threads below as space allows.</summary>
    void Part(RectangleF r, string name, float load, Color color, (string, string, Color)[] stats, string throttle, List<float> history, float[]? threads)
    {
        float y = r.Y;
        if (throttle.Length > 0) Say("Slowing down: " + throttle, Strong(17), T.Hot, r.X, y + U(15), 0, r.Width);
        else Say(name.Length > 0 ? name : "Looking for the sensor…", Body(17), T.Soft, r.X, y + U(15), 0, r.Width);
        y += U(28);
        float big = Say(N0(load), Num(62), T.Ink, r.X, y + U(50));
        Say("%", NumThin(28), T.Label, r.X + big + U(5), y + U(50));
        // As many of the others as fit beside it.
        float x = r.X + U(158), room = r.Right - x;
        int n = Math.Clamp((int)(room / U(86)), 1, stats.Length);
        for (int i = 0; i < n; i++) Stat(stats[i].Item1, stats[i].Item2, stats[i].Item3, x + i * room / n, y + U(8), 25, room / n - U(8));
        y += U(68);
        Meter(new RectangleF(r.X, y, r.Width, U(12)), load, color);
        y += U(26);
        float left = r.Bottom - y;
        bool both = threads is { Length: > 0 } && left > U(150);
        if (threads is { Length: > 0 } && left > U(30))
        {
            float h = both ? U(64) : left;
            Threads(new RectangleF(r.X, r.Bottom - h, r.Width, h), threads, color);
            left -= h + U(14);
        }
        if (left > U(36) && (both || threads is not { Length: > 0 }))
        {
            var g = new RectangleF(r.X, y, r.Width, left);
            Grid(g, 0.5f, 1f);
            Plot(g, history, 120, 100, color);
            // Where the line is not.
            bool low = history.TakeLast(30).Where(v => !float.IsNaN(v)).DefaultIfEmpty(0).Average() < 50;
            Say("last 2 minutes", Body(13), T.Label, g.Right - U(4), low ? g.Y + U(17) : g.Bottom - U(7), 2);
        }
    }

    void Threads(RectangleF r, float[] v, Color c)
    {
        float gap = Math.Max(1, U(4)), w = (r.Width + gap) / v.Length - gap, label = r.Height > U(56) ? U(18) : 0;
        if (label > 0) Say($"{v.Length} THREADS", Strong(12), T.Label, r.X, r.Y + U(11));
        using var track = new SolidBrush(Rule(18));
        for (int i = 0; i < v.Length; i++)
        {
            var slot = new RectangleF(r.X + i * (w + gap), r.Y + label, w, r.Height - label);
            float h = Math.Max(U(2), slot.Height * Math.Clamp(v[i], 0, 100) / 100);
            _g.FillRectangle(track, slot);
            // Only a thread at its limit stands out: that is what holds a game back.
            Fill(v[i] >= 95 ? T.Hot : A(c, 210), new RectangleF(slot.X, slot.Bottom - h, w, h));
        }
    }

    void Memory(RectangleF r, CockpitData d)
    {
        void Row(string name, float used, float total, string text, Color c, float y, float h)
        {
            float pct = total > 0 ? used / total * 100 : float.NaN;
            float w = Say(name, Strong(17), T.Soft, r.X, y + U(17));
            w = r.Width - w - U(20);
            Say(text, Num(24), Level(pct, 90, 97), r.Right, y + U(18), 2, w);
            Meter(new RectangleF(r.X, y + U(27), r.Width, Math.Min(U(12), Math.Max(U(6), h - U(32)))), pct, c);
        }
        bool tall = r.Height > U(190);
        float step = tall ? U(76) : r.Height / 2;
        Row("Video memory", d.VramUsed, d.VramTotal, float.IsNaN(d.VramUsed) ? "–" : $"{d.VramUsed / 1024:0.0} / {d.VramTotal / 1024:0} GB", GpuColor, r.Y, step);
        Row("Memory", d.RamUsed, d.RamTotal, d.RamTotal > 0 ? $"{d.RamUsed:0.0} / {d.RamTotal:0} GB" : "–", CpuColor, r.Y + step, step);
    }

    void Network(RectangleF r, CockpitData d)
    {
        var good = Level(d.Ping, d.PingWarn, d.PingHot);
        float big = Say(N0(d.Ping), Num(46), good, r.X, r.Y + U(38));
        Say("ms", NumThin(20), T.Label, r.X + big + U(5), r.Y + U(38));
        float x = r.X + U(130), w = (r.Right - x) / 3;
        Stat("JITTER", N0(d.PingJitter, " ms"), T.Ink, x, r.Y, 22, w - U(6));
        Stat("LOST", float.IsNaN(d.Ping) ? "–" : $"{d.PingLoss:0.#}%", d.PingLoss >= 5 ? T.Hot : d.PingLoss >= 1 ? T.Warn : T.Ink, x + w, r.Y, 22, w - U(6));
        Stat("ROUTER", N0(d.RouterPing, " ms"), T.Ink, x + 2 * w, r.Y, 22, w);
        float y = r.Y + U(56), foot = r.Bottom - U(4);
        if (foot - y < U(16)) return;
        float a = Say("↓ " + Mbit(d.Down), Strong(16), T.Soft, r.X, foot);
        Say("↑ " + Mbit(d.Up), Strong(16), T.Soft, r.X + Math.Max(a + U(20), U(130)), foot);
        if (d.Pings.Count > 1 && foot - U(24) - y > U(24))
        {
            var g = new RectangleF(r.X, y + U(4), r.Width, foot - U(28) - y);
            Grid(g, 0, 1);
            Plot(g, d.Pings, 120, Math.Max(50, d.Pings.Where(p => !float.IsNaN(p)).DefaultIfEmpty(0).Max() * 1.15f), T.Accent);
        }
    }

    static string Mbit(float v) => float.IsNaN(v) ? "–" : v >= 100 ? $"{v:0} Mbit/s" : $"{v:0.0} Mbit/s";

    void Programs(RectangleF r, CockpitData d)
    {
        float y = r.Y + U(12), row = U(29), ram = r.Right, cpu = r.Right - U(84);
        Say("CPU", Strong(12), T.Label, cpu, y, 2);
        Say("MEMORY", Strong(12), T.Label, ram, y, 2);
        y += U(8);
        if (d.Programs.Count == 0) Say("Measuring…", Body(16), T.Label, r.X, y + U(18));
        foreach (var p in d.Programs)
        {
            y += row;
            if (y > r.Bottom + U(2)) break;
            Say(p.Name, Body(17), T.Ink, r.X, y - U(6), 0, cpu - U(58) - r.X);
            Say($"{p.Cpu:0.0}%", NumThin(17), p.Cpu >= 8 ? T.Warn : T.Soft, cpu, y - U(6), 2);
            Say(p.RamMB >= 1000 ? $"{p.RamMB / 1024:0.0} GB" : $"{p.RamMB:0} MB", NumThin(17), T.Soft, ram, y - U(6), 2);
        }
    }

    void Parts(RectangleF r, CockpitData d)
    {
        float y = r.Y, row = U(28);
        foreach (var (name, value, level) in d.Parts.Append(("Running for", d.UptimeMin >= 1440 ? $"{d.UptimeMin / 1440} d {d.UptimeMin / 60 % 24} h" : $"{d.UptimeMin / 60} h {d.UptimeMin % 60} min", 0)))
        {
            y += row;
            if (y > r.Bottom + U(6)) break;
            Dot(LevelOf(level), r.X, y - U(15), 8);
            float w = Say(value, NumThin(17), level > 0 ? LevelOf(level) : T.Ink, r.Right, y - U(9), 2, r.Width * 0.5f);
            Say(name, Body(16), T.Soft, r.X + U(18), y - U(9), 0, r.Width - w - U(34));
        }
    }

    void Bullets(RectangleF r, CockpitData d)
    {
        float y = r.Y;
        var f = Body(18);
        foreach (var (text, level) in d.Insights.Count > 0 ? d.Insights : new() { (d.InGame ? "Nothing stands out. The game runs as it should." : "Nothing needs your attention.", 0) })
        {
            if (r.Bottom - y < f.Height) break;
            Dot(LevelOf(level), r.X, y + f.Height * 0.52f, 9);
            y += Tell(text, f, T.Ink, new RectangleF(r.X + U(22), y, r.Width - U(22), r.Bottom - y)) + U(9);
        }
    }

    void Events(RectangleF r, CockpitData d)
    {
        float y = r.Y, row = U(28);
        if (d.Events.Count == 0) { Tell(d.InGame ? "Nothing yet. Stutters, freezes, heat and loading screens show up here." : "Starts with your next game.", Body(17), T.Label, r); return; }
        for (int i = d.Events.Count - 1; i >= 0; i--)
        {
            y += row;
            if (y > r.Bottom + U(6)) break;
            string e = d.Events[i];
            int cut = e.IndexOf("  ", StringComparison.Ordinal);
            string at = cut > 0 ? e[..cut] : "", what = cut > 0 ? e[(cut + 2)..] : e;
            Say(at, NumThin(16), T.Label, r.X, y - U(9));
            Say(what, Body(16), i == d.Events.Count - 1 ? T.Ink : T.Soft, r.X + U(66), y - U(9), 0, r.Width - U(66));
        }
    }

    void Recent(RectangleF r, CockpitData d)
    {
        float y = r.Y + U(12), row = U(30), low = r.Right, avg = r.Right - Math.Max(U(62), Wide("1% LOW", Strong(12)) + U(14)), when = r.X;
        if (d.Sessions.Count == 0) { Say("Sessions of over a minute are listed here", Body(17), T.Label, r.X, r.Y + U(18), 0, r.Width); return; }
        Say("FPS", Strong(12), T.Label, avg, y, 2);
        Say("1% LOW", Strong(12), T.Label, low, y, 2);
        y += U(6);
        float top = d.Sessions.Max(s => s.Avg), bar = r.Width > U(620) ? U(150) : 0;
        foreach (var s in d.Sessions)
        {
            y += row;
            if (y > r.Bottom + U(2)) break;
            string day = (d.Now.Date - s.Start.Date).Days switch { 0 => "Today", 1 => "Yesterday", var n when n < 7 => s.Start.ToString("dddd", L.Dates), _ => s.Start.ToString("d MMM", L.Dates) };
            float w = Say(day, Body(16), T.Label, when, y - U(6), 0, U(96));
            float end = avg - U(52) - bar;
            string len = Span(s.Seconds);
            Say(d.InGame ? len : $"{s.Game} · {len}", Body(17), T.Ink, r.X + U(104), y - U(6), 0, end - r.X - U(112));
            if (bar > 0) Meter(new RectangleF(end, y - U(15), bar - U(10), U(9)), s.Avg / top * 100, T.Accent);
            Say(Fps(s.Avg), Num(18), T.Ink, avg, y - U(6), 2);
            Say(Fps(s.Low1), NumThin(17), T.Soft, low, y - U(6), 2);
        }
    }

    // ------------------------------------------------------------ settings

    void Advice(RectangleF r, GameAdvice a)
    {
        float y = r.Y + Tell(a.Verdict, Strong(19), a.Level >= 2 ? T.Hot : a.Level == 1 ? T.Warn : T.Ink, new RectangleF(r.X, r.Y, r.Width, Math.Min(U(78), r.Height * 0.4f))) + U(4);
        var small = Body(14);
        float basis = Math.Min(U(40), r.Height * 0.2f);
        Tell(a.Basis, small, T.Label, new RectangleF(r.X, y, r.Width, basis));
        y += Math.Min(basis, _g.MeasureString(a.Basis, small, new SizeF(r.Width, basis), _wrap).Height) + U(6);
        if (a.Items.Count == 0)
        {
            foreach (string f in a.Facts)
            {
                float used = Tell(f, Body(16), T.Soft, new RectangleF(r.X, y, r.Width, r.Bottom - y));
                if (used == 0) break;
                y += used + U(7);
            }
            return;
        }
        float row = U(29), why = U(20);
        // With room for it, each change says why.
        bool reasons = (a.Items.Count * row + a.Todo.Count() * why) <= r.Bottom - y;
        int fit = Math.Max(1, (int)((r.Bottom - y) / row)), shown = 0;
        foreach (var i in a.Items)
        {
            if (++shown > fit) break;
            y += row;
            if (shown == fit && a.Items.Count > fit) { Say($"and {a.Items.Count - fit + 1} more. Click for all", Body(15), T.Label, r.X, y - U(8), 0, r.Width); break; }
            if (i.Dir != 0)
            {
                Color c = i.Dir < 0 ? T.Warn : i.Dir == 1 ? T.Good : T.Accent;
                float w = Say(i.Want, Strong(16), c, r.Right, y - U(8), 2, r.Width * 0.36f);
                w += Say(i.Now + "  →  ", Body(15), T.Label, r.Right - w, y - U(8), 2, r.Width * 0.34f);
                Arrow(c, r.X + U(5), y - U(14), i.Dir);
                Say(i.Name, Body(16), T.Ink, r.X + U(20), y - U(8), 0, r.Width - w - U(30));
                if (reasons) { y += why; Say(i.Why, Body(14), T.Label, r.X + U(20), y - U(8), 0, r.Width - U(20)); }
            }
            else
            {
                float w = Say(i.Now, Body(16), T.Soft, r.Right, y - U(8), 2, r.Width * 0.5f);
                Say(i.Name, Body(16), T.Label, r.X + U(20), y - U(8), 0, r.Width - w - U(30));
            }
        }
        y += U(14);
        foreach (string f in a.Effects.Concat(a.Facts))
        {
            if (!reasons || r.Bottom - y < U(44)) break;
            y += Tell(f, Body(15), T.Label, new RectangleF(r.X, y, r.Width, r.Bottom - y)) + U(6);
        }
    }

    void Arrow(Color c, float x, float y, int dir)
    {
        float k = U(5);
        using var b = new SolidBrush(c);
        if (dir is 2) { _g.FillEllipse(b, x - k * 0.8f, y - k * 0.8f, k * 1.6f, k * 1.6f); return; }
        float s = dir < 0 ? 1 : -1;
        _g.FillPolygon(b, new PointF[] { new(x - k, y - s * k * 0.7f), new(x + k, y - s * k * 0.7f), new(x, y + s * k) });
    }

    void Games(RectangleF r, CockpitData d)
    {
        float y = r.Y;
        if (d.Games.Count == 0) { Tell("Your games and what their settings could be are listed here once they are found.", Body(17), T.Label, r); return; }
        foreach (var g in d.Games)
        {
            float h = U(56);
            if (y + h > r.Bottom + U(8)) break;
            Dot(LevelOf(g.Level), r.X, y + U(14), 9);
            Say(g.Name, Strong(18), T.Ink, r.X + U(22), y + U(20), 0, r.Width - U(22));
            Say(g.Text, Body(15), T.Label, r.X + U(22), y + U(41), 0, r.Width - U(22));
            y += h;
        }
    }

    // ------------------------------------------------------------ graphs

    void Frames(RectangleF r, CockpitData d)
    {
        float med = d.Median > 0 ? d.Median : 16.7f, max = med * 3.2f, foot = U(22);
        var g = new RectangleF(r.X, r.Y, r.Width - U(70), r.Height - foot);
        float[] marks = { 1, 2, 3 };
        foreach (float m in marks)
        {
            float y = g.Bottom - m * med / max * g.Height;
            using (var p = new Pen(Rule(m == 1 ? 46 : 22), 1) { DashStyle = m == 1 ? DashStyle.Dash : DashStyle.Dot }) _g.DrawLine(p, g.X, y, g.Right, y);
            Say($"{m * med:0.0} ms", NumThin(14), T.Label, r.Right, y + U(5), 2);
        }
        int n = d.FrameCount;
        if (n < 2) { Say("Waiting for frames", Body(18), T.Label, g.X + g.Width / 2, g.Y + g.Height / 2, 1); return; }
        // One column per slot shows its slowest frame, so no spike gets lost between pixels.
        int cols = Math.Min(n, Math.Max(40, (int)(g.Width / U(T.Spark == SparkStyle.Bars ? 8 : 3))));
        var worst = new float[cols];
        for (int i = 0; i < n; i++) { int k = (int)((long)i * cols / n); worst[k] = Math.Max(worst[k], d.Frames[i]); }
        if (T.Spark == SparkStyle.Bars)
        {
            float w = g.Width / cols;
            using var ok = new SolidBrush(A(T.Accent, 200)); using var bad = new SolidBrush(T.Hot);
            for (int i = 0; i < cols; i++) { float h = Math.Min(1, worst[i] / max) * g.Height; _g.FillRectangle(worst[i] > med * 1.8f ? bad : ok, g.X + i * w, g.Bottom - h, Math.Max(1, w - U(2)), h); }
        }
        else
        {
            Plot(g, worst, cols, max, T.Accent);
            float dx = g.Width / (cols - 1);
            using var hot = new SolidBrush(T.Hot);
            for (int i = 0; i < cols; i++)
                if (worst[i] > med * 1.8f) { float y = g.Bottom - Math.Min(1, worst[i] / max) * g.Height, s = U(7); _g.FillEllipse(hot, g.X + i * dx - s / 2, y - s / 2, s, s); }
        }
        float x = g.X + Say($"Last {n} frames", Body(15), T.Label, g.X, r.Bottom - U(1)) + U(18);
        Dot(T.Hot, x, r.Bottom - U(6), 8);
        Say("slow frames", Body(15), T.Label, x + U(14), r.Bottom - U(1));
        Say($"pacing varies by {d.Jitter * 100:0}%", Body(15), T.Label, g.Right, r.Bottom - U(1), 2);
    }

    /// <summary>Two lines with their names and values at the right end.</summary>
    void Two(RectangleF r, List<float> a, List<float> b, string nameA, string nameB, string unit, float max, string foot)
    {
        var g = new RectangleF(r.X, r.Y, r.Width - U(96), r.Height - U(22));
        Grid(g, 0, 0.5f, 1);
        Say($"{max:0}{unit}", NumThin(13), T.Faint, g.X, g.Y + U(14));
        Plot(g, b, 300, max, GpuColor, false);
        Plot(g, a, 300, max, CpuColor);
        float ya = End(a), yb = End(b);
        if (Math.Abs(ya - yb) < U(38)) { float mid = Math.Clamp((ya + yb) / 2, g.Y + U(36), g.Bottom - U(20)), s = ya <= yb ? 1 : -1; ya = mid - s * U(19); yb = mid + s * U(19); }
        Name(nameA, a, ya, CpuColor); Name(nameB, b, yb, GpuColor);
        Say(foot, Body(15), T.Label, g.X, r.Bottom - U(1));

        float End(List<float> v) => Math.Clamp(g.Bottom - (v.Count > 0 && !float.IsNaN(v[^1]) ? Math.Clamp(v[^1] / max, 0, 1) : 0) * g.Height, g.Y + U(16), g.Bottom - U(2));
        void Name(string n, List<float> v, float y, Color c)
        {
            Fill(c, new RectangleF(g.Right + U(10), y - U(16), U(4), U(32)));
            Say(n, Strong(13), T.Label, g.Right + U(22), y - U(4));
            Say(v.Count > 0 ? N0(v[^1], unit) : "–", Num(20), T.Ink, g.Right + U(22), y + U(15));
        }
    }

    void Loads(RectangleF r, CockpitData d) => Two(r, d.CpuLoads, d.GpuLoads, "CPU", "GPU", "%", 100, "Load over the last 5 minutes");
    void Temperatures(RectangleF r, CockpitData d) => Two(r, d.CpuTemps, d.GpuTemps, "CPU", "GPU", "°", 100, "Temperature over the last 5 minutes");

    void SessionLine(RectangleF r, CockpitData d)
    {
        var g = new RectangleF(r.X, r.Y, r.Width - U(70), r.Height - U(22));
        var v = d.Timeline;
        if (v.Count < 2) { Say("The frame rate over the session appears here after a few seconds", Body(17), T.Label, r.X, r.Y + U(20), 0, r.Width); return; }
        float max = Math.Max(v.Max(), d.UsualHi) * 1.12f;
        if (d.UsualHi > 0)
        {
            // The band where most earlier sessions ended up.
            float hi = g.Bottom - d.UsualHi / max * g.Height, lo = g.Bottom - Math.Max(0, d.UsualLo) / max * g.Height;
            Fill(A(T.Good, T.Light ? 30 : 22), new RectangleF(g.X, hi, g.Width, lo - hi));
        }
        Grid(g, 0, 1);
        Plot(g, v, v.Count, max, T.Accent);
        Say(Fps(v.Max()), NumThin(15), T.Label, r.Right, g.Bottom - v.Max() / max * g.Height + U(6), 2);
        Say("0", NumThin(15), T.Label, r.Right, g.Bottom, 2);
        float x = g.X + Say($"Average FPS, {Clock(d.TimelineSec)} per point", Body(15), T.Label, g.X, r.Bottom - U(1)) + U(20);
        if (d.UsualHi > 0 && x < g.Right - U(180)) { Fill(A(T.Good, 90), new RectangleF(x, r.Bottom - U(12), U(16), U(10))); Say($"your usual, {Fps(d.UsualLo)} to {Fps(d.UsualHi)}", Body(15), T.Label, x + U(23), r.Bottom - U(1), 0, g.Right - x - U(23)); }
    }

    // ------------------------------------------------------------ the main display

    void Hero(Card c, CockpitData d, float time)
    {
        Motion(c.Outer, time);
        switch (Style)
        {
            case Look.Terminal: HeroTerminal(c.In, d); break;
            case Look.Hud: HeroHud(c.In, d); break;
            case Look.Cluster: HeroCluster(c.In, d); break;
            case Look.Orbit: HeroOrbit(c.In, d); break;
            case Look.Editorial: HeroPrint(c.In, d); break;
            default: HeroGlass(c.In, d); break;
        }
    }

    (string label, string value)[] FpsStats(CockpitData d) => new[] { ("AVERAGE", Fps(d.Avg)), ("1% LOW", Fps(d.Low1)), ("0.1% LOW", Fps(d.Low01)), ("STUTTERS 10 S", d.Stutters.ToString()) };

    /// <summary>The numbers next to the frame rate; without a game, the last session's.</summary>
    void StatRow(RectangleF r, CockpitData d, float size = 34, int align = 0)
    {
        var last = d.Sessions.FirstOrDefault();
        var s = d.InGame ? FpsStats(d) : last != null ? new[] { ("LAST AVERAGE", Fps(last.Avg)), ("1% LOW", Fps(last.Low1)), ("PLAYED", Span(last.Seconds)) } : Array.Empty<(string, string)>();
        float w = r.Width / Math.Max(1, s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            float x = r.X + i * w + (align == 1 ? w / 2 : 0);
            Say(s[i].Item1, Strong(13), T.Label, x, r.Y + U(13), align, w - U(6));
            Say(s[i].Item2, Num(size), i == 3 && d.Stutters > 0 ? T.Warn : T.Ink, x, r.Y + U(17 + size * 0.86f), align, w - U(6));
        }
    }

    string LimitText(CockpitData d) => d.Limit switch { "GPU-BOUND" => "The graphics card is the limit", "CPU-BOUND" => "The processor is the limit", "CAPPED" => "The frame rate is capped", _ => "Finding the limit" };
    string IdleLine(CockpitData d) => d.Sessions.FirstOrDefault() is { } s ? $"Last played: {s.Game}" : "Start a game and it is measured here";
    Color ScoreColor(int s) => s >= 80 ? T.Good : s >= 55 ? T.Warn : T.Hot;

    /// <summary>The largest size at which the text fits.</summary>
    Font FitNum(string text, float width, float height, bool thin = false)
    {
        float size = height / U(1) / T.NumScale;
        var f = thin ? NumThin(size) : Num(size);
        float w = Wide(text, f);
        if (w > width) f = thin ? NumThin(size * width / w * 0.98f) : Num(size * width / w * 0.98f);
        return f;
    }

    void Ring(float cx, float cy, float rad, float width, float pct, Color c, float from = -90, float sweep = 360, bool track = true)
    {
        var r = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);
        if (track) using (var p = new Pen(Rule(24), width)) _g.DrawArc(p, r, from, sweep);
        if (!(pct > 0)) return;
        using var pen = new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        _g.DrawArc(pen, r, from, Math.Max(0.5f, sweep * Math.Clamp(pct, 0, 100) / 100));
    }

    void HeroGlass(RectangleF r, CockpitData d)
    {
        if (Sings(d)) { HeroLyrics(new RectangleF(r.X, r.Y, r.Width, r.Height - U(66)), d); StatRow(new RectangleF(r.X + U(4), r.Bottom - U(50), r.Width, U(50)), d); return; }
        float ring = Math.Min(U(82), r.Height * 0.21f), cx = r.Right - ring - U(4), cy = r.Y + ring + U(10);
        string text = d.InGame ? Fps(d.Fps) : d.Now.ToString("HH:mm");
        float foot = U(66), h = r.Height - foot - U(56);
        var f = FitNum("888", (d.InGame ? cx - ring - U(30) : r.Right) - r.X, h);
        if (!d.InGame) f = FitNum(text, r.Width, h);
        float w = Say(text, f, T.Ink, r.X - f.Size * 0.03f, r.Y + U(10) + f.Size * 0.80f);
        if (d.InGame)
        {
            Say("FPS", Strong(20), T.Accent, r.X + U(4), r.Y + U(38) + f.Size * 0.80f);
            Say($"{d.Median:0.0} ms per frame", Body(18), T.Soft, r.X + U(56), r.Y + U(38) + f.Size * 0.80f, 0, r.Width * 0.5f);
            if (d.Score >= 0)
            {
                Ring(cx, cy, ring - U(6), U(11), d.Score, ScoreColor(d.Score));
                Say(d.Score.ToString(), Num(48), T.Ink, cx, cy + U(14), 1);
                Say(Advisor.Quality(d.Score), Strong(15), T.Soft, cx, cy + U(36), 1);
            }
            if (d.Limit.Length > 0) Tag(d.Limit, T.Accent, r.Right, r.Y + ring * 2 + U(26), 2);
        }
        else Say(IdleLine(d), Body(20), T.Soft, r.X + U(4), r.Y + U(44) + f.Size * 0.80f, 0, r.Width);
        StatRow(new RectangleF(r.X + U(4), r.Bottom - U(50), r.Width, U(50)), d);
    }

    // 5×7 dot digits, one row per number, five bits each.
    static readonly Dictionary<char, int[]> Dots = new()
    {
        ['0'] = new[] { 14, 17, 19, 21, 25, 17, 14 }, ['1'] = new[] { 4, 12, 4, 4, 4, 4, 14 }, ['2'] = new[] { 14, 17, 1, 6, 8, 16, 31 }, ['3'] = new[] { 31, 2, 4, 2, 1, 17, 14 },
        ['4'] = new[] { 2, 6, 10, 18, 31, 2, 2 }, ['5'] = new[] { 31, 16, 30, 1, 1, 17, 14 }, ['6'] = new[] { 6, 8, 16, 30, 17, 17, 14 }, ['7'] = new[] { 31, 1, 2, 4, 8, 8, 8 },
        ['8'] = new[] { 14, 17, 17, 14, 17, 17, 14 }, ['9'] = new[] { 14, 17, 17, 15, 1, 2, 12 }, [':'] = new[] { 0, 4, 4, 0, 4, 4, 0 }, ['–'] = new[] { 0, 0, 0, 31, 0, 0, 0 },
    };

    void HeroTerminal(RectangleF r, CockpitData d)
    {
        if (Sings(d)) { HeroLyrics(r, d); return; }
        string text = d.InGame ? Fps(d.Fps) : d.Now.ToString("HH:mm");
        float foot = U(140), cell = Math.Min((r.Height - foot) / 7f, r.Width / (Math.Max(3, text.Length) * 6 - 1)), x = r.X, k = cell * 0.84f;
        using (var on = new SolidBrush(T.Accent)) using (var off = new SolidBrush(Rule(10)))
            foreach (char ch in text)
            {
                var rows = Dots.GetValueOrDefault(ch, Dots['–']);
                for (int j = 0; j < 7; j++) for (int i = 0; i < 5; i++) _g.FillRectangle((rows[j] >> (4 - i) & 1) != 0 ? on : off, x + i * cell, r.Y + j * cell, k, k);
                x += cell * 6;
            }
        if (d.InGame) Say("fps", Strong(24), T.Label, x + U(2), r.Y + cell * 7 - U(4));
        float y = r.Bottom - foot + U(44), col = r.Width / 2;
        void Row(string a, string b, Color c, int cl, int row) { float px = r.X + cl * col, py = y + row * U(30); float w = Say(a, Body(19), T.Label, px, py); Say(b, Strong(19), c, px + Math.Max(w, U(118)) + U(8), py, 0, col - U(140)); }
        if (d.InGame)
        {
            Row("average", Fps(d.Avg), T.Ink, 0, 0); Row("1% low", Fps(d.Low1), T.Ink, 0, 1); Row("0.1% low", Fps(d.Low01), T.Ink, 0, 2);
            Row("frame", $"{d.Median:0.0} ms", T.Ink, 1, 0); Row("smooth", d.Score >= 0 ? $"{d.Score}/100" : "…", d.Score >= 0 ? ScoreColor(d.Score) : T.Label, 1, 1); Row("limit", d.Limit.Length > 0 ? d.Limit.ToLowerInvariant() : "…", T.Ink, 1, 2);
        }
        else
        {
            Say("no game running", Body(19), T.Label, r.X, y);
            if (d.Sessions.FirstOrDefault() is { } s) { Say($"last: {s.Game}", Body(19), T.Ink, r.X, y + U(30), 0, r.Width); Say($"      {Fps(s.Avg)} fps for {Span(s.Seconds)}", Body(19), T.Soft, r.X, y + U(60), 0, r.Width); }
        }
    }

    void HeroHud(RectangleF r, CockpitData d)
    {
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height * 0.40f;
        // Upright gauges on either side of the number: graphics card left, processor right.
        float bar = U(20), gh = r.Height * 0.60f, gy = r.Y + r.Height * 0.10f, inset = U(64);
        Tower(new RectangleF(r.X + inset, gy, bar, gh), d.GpuLoad, GpuColor, "GPU", false);
        Tower(new RectangleF(r.Right - inset - bar, gy, bar, gh), d.CpuLoad, CpuColor, "CPU", true);
        if (Sings(d))
        {
            float side = inset + bar + U(76);
            HeroLyrics(new RectangleF(r.X + side, r.Y + U(6), r.Width - side * 2, r.Height - U(90)), d);
            StatRow(new RectangleF(r.X + U(56), r.Bottom - U(74), r.Width - U(112), U(56)), d, 36, 1);
            return;
        }
        string text = d.InGame ? Fps(d.Fps) : d.Now.ToString("HH:mm");
        var f = FitNum(d.InGame ? "888" : "88:88", r.Width - 2 * inset - U(210), r.Height * 0.52f);
        Say(text, f, T.Ink, cx, cy + f.Size * 0.36f, 1);
        float y = cy + f.Size * 0.36f + U(34);
        if (d.InGame)
        {
            Say($"FPS  /  {d.Median:0.0} MS", Strong(20), T.Accent, cx, y, 1);
            float tx = cx;
            string smooth = d.Score >= 0 ? L.Up(L.T($"{Advisor.Quality(d.Score)} {d.Score}")) : "";
            float w1 = d.Limit.Length > 0 ? Wide(d.Limit, Strong(14)) + U(22) : 0, w2 = smooth.Length > 0 ? Wide(smooth, Strong(14)) + U(22) : 0;
            tx -= (w1 + w2 + (w1 > 0 && w2 > 0 ? U(14) : 0)) / 2;
            if (w1 > 0) tx += Tag(d.Limit, T.Accent, tx, y + U(16)) + U(14);
            if (w2 > 0) Tag(smooth, ScoreColor(d.Score), tx, y + U(16));
        }
        else Say(L.Up(L.T(IdleLine(d))), Strong(18), T.Label, cx, y, 1, r.Width - U(300));
        StatRow(new RectangleF(r.X + U(56), r.Bottom - U(74), r.Width - U(112), U(56)), d, 36, 1);
    }

    void Tower(RectangleF r, float pct, Color c, string name, bool right)
    {
        int n = 28;
        float gap = U(3), h = (r.Height + gap) / n - gap;
        int on = float.IsNaN(pct) ? 0 : (int)MathF.Round(pct / 100 * n);
        using var full = new SolidBrush(c); using var none = new SolidBrush(Rule(24));
        for (int i = 0; i < n; i++) _g.FillRectangle(i < on ? full : none, r.X, r.Bottom - (i + 1) * (h + gap) + gap, r.Width, h);
        float x = right ? r.X - U(10) : r.Right + U(10);
        Say(name, Strong(15), T.Label, x, r.Y + U(12), right ? 2 : 0);
        Say(N0(pct, "%"), Num(24), T.Ink, x, r.Y + U(38), right ? 2 : 0);
    }

    // ---- dials

    /// <summary>A round instrument with a needle. 0 at the lower left, the top value at the lower right.</summary>
    void Gauge(float cx, float cy, float rad, float value, float max, Color c, int steps, float dangerTo = 0)
    {
        const float From = 135, Sweep = 270;
        using (var face = new GraphicsPath())
        {
            face.AddEllipse(cx - rad, cy - rad, rad * 2, rad * 2);
            using var b = new PathGradientBrush(face) { CenterColor = Mix(T.BodyTop, Color.Black, 0.2f), SurroundColors = new[] { Mix(T.BodyBottom, Color.Black, 0.45f) } };
            _g.FillPath(b, face);
        }
        using (var rim = new LinearGradientBrush(new RectangleF(cx - rad - 1, cy - rad - 1, rad * 2 + 2, rad * 2 + 2), Mix(T.Accent, Color.White, 0.25f), Mix(T.Accent2, Color.Black, 0.6f), 60f))
        using (var p = new Pen(rim, U(5))) _g.DrawEllipse(p, cx - rad, cy - rad, rad * 2, rad * 2);
        float pct = float.IsNaN(value) || max <= 0 ? 0 : Math.Clamp(value / max, 0, 1);
        Ring(cx, cy, rad * 0.90f, U(9), pct * 100, c, From, Sweep);
        if (dangerTo > 0) Ring(cx, cy, rad * 0.82f, U(4), Math.Min(1, dangerTo / max) * 100, T.Hot, From, Sweep, false);
        var f = NumThin(rad > U(230) ? 26 : 18);
        for (int i = 0; i <= steps * 5; i++)
        {
            float a = (From + Sweep * i / (steps * 5f)) * MathF.PI / 180, s = MathF.Sin(a), k = MathF.Cos(a);
            bool big = i % 5 == 0;
            float r1 = rad * 0.845f, r2 = rad * (big ? 0.77f : 0.81f);
            Line(big ? T.Soft : T.Faint, cx + k * r1, cy + s * r1, cx + k * r2, cy + s * r2, big ? 2.5f : 1.2f);
            if (big) Say($"{max * i / (steps * 5):0}", f, T.Label, cx + k * rad * 0.665f, cy + s * rad * 0.665f + f.Size * 0.36f, 1);
        }
        float n = (From + Sweep * pct) * MathF.PI / 180, nx = MathF.Cos(n), ny = MathF.Sin(n);
        // The needle stops short of the middle, so the number stays readable.
        PointF P(float along, float side) => new(cx + nx * along - ny * side, cy + ny * along + nx * side);
        using (var glow = new Pen(A(c, 60), U(12)) { StartCap = LineCap.Round, EndCap = LineCap.Round }) _g.DrawLine(glow, P(rad * 0.52f, 0), P(rad * 0.86f, 0));
        using (var b = new SolidBrush(Mix(c, Color.White, 0.35f))) _g.FillPolygon(b, new[] { P(rad * 0.50f, U(5)), P(rad * 0.88f, U(1.2f)), P(rad * 0.88f, -U(1.2f)), P(rad * 0.50f, -U(5)) });
    }

    void Dial(RectangleF r, string label, string name, float value, float max, string unit, Color c, (string, string, Color)[] stats, string throttle)
    {
        float foot = U(58), rad = Math.Min(r.Width / 2 - U(20), (r.Height - foot) / 2 - U(6)), cx = r.X + r.Width / 2, cy = r.Y + rad + U(6);
        Gauge(cx, cy, rad, value, max, c, 5);
        Say(N0(value), Num(76), T.Ink, cx, cy + U(20), 1);
        Say(label + " " + unit, Strong(16), T.Label, cx, cy + U(48), 1);
        Say(throttle.Length > 0 ? "SLOWING DOWN" : "", Strong(15), T.Hot, cx, cy - U(56), 1);
        Say(name, Body(15), T.Soft, cx, cy + rad * 0.80f, 1, rad * 0.95f);
        float w = Math.Min(r.Width, U(430)) / 3, x0 = cx - w * 1.5f;
        for (int i = 0; i < stats.Length; i++)
        {
            Say(stats[i].Item1, Strong(13), T.Soft, x0 + (i + 0.5f) * w, r.Bottom - U(34), 1);
            Say(stats[i].Item2, Num(27), stats[i].Item3, x0 + (i + 0.5f) * w, r.Bottom - U(7), 1);
        }
    }

    float _tach = 120;

    void HeroCluster(RectangleF r, CockpitData d)
    {
        float foot = U(62), rad = Math.Min(r.Width / 2 - U(30), (r.Height - foot) / 2 - U(6)), cx = r.X + r.Width / 2, cy = r.Y + rad + U(6);
        if (Sings(d))
        {
            if (!d.InGame) _tach = 0;
            HeroLyrics(new RectangleF(r.X + U(10), r.Y, r.Width - U(20), r.Height - U(72)), d);
        }
        else if (d.InGame)
        {
            // The scale grows with the game and never shrinks while it runs, so the needle means the same all along.
            float need = Math.Max(d.Avg, d.Fps) * 1.15f;
            foreach (float m in new[] { 60f, 80, 120, 160, 240, 320, 400, 600, 800, 1200 }) if (need <= m) { need = m; break; }
            _tach = Math.Max(need, d.PlayedSec < 5 ? 0 : _tach);
            Gauge(cx, cy, rad, d.Fps, _tach, T.Accent, _tach is 60 or 120 or 240 or 600 or 1200 ? 6 : 8, d.UsualLo > 0 ? d.UsualLo * 0.8f : 30);
            Say(Fps(d.Fps), Num(128), T.Ink, cx, cy + U(38), 1);
            Say($"FPS  ·  {d.Median:0.0} ms", Strong(21), T.Accent, cx, cy + U(76), 1);
            if (d.Score >= 0) Say($"{Advisor.Quality(d.Score)} {d.Score}", Strong(18), ScoreColor(d.Score), cx, cy - U(88), 1);
            if (d.Limit.Length > 0) Tag(d.Limit, T.Accent2, cx, cy + rad * 0.62f, 1);
        }
        else
        {
            _tach = 0;
            Watch(cx, cy, rad, d.Now);
        }
        var plate = new RectangleF(cx - r.Width * 0.46f, r.Bottom - U(62), r.Width * 0.92f, U(62));
        using (var p = Round(plate, U(16))) using (var b = new SolidBrush(A(Color.Black, 205))) _g.FillPath(b, p);
        StatRow(new RectangleF(plate.X, plate.Y + U(6), plate.Width, U(54)), d, 34, 1);
    }

    /// <summary>Without a game the middle dial is a clock.</summary>
    void Watch(float cx, float cy, float rad, DateTime now)
    {
        using (var face = new GraphicsPath())
        {
            face.AddEllipse(cx - rad, cy - rad, rad * 2, rad * 2);
            using var b = new PathGradientBrush(face) { CenterColor = Mix(T.BodyTop, Color.Black, 0.2f), SurroundColors = new[] { Mix(T.BodyBottom, Color.Black, 0.45f) } };
            _g.FillPath(b, face);
        }
        using (var p = new Pen(Mix(T.Accent, Color.Black, 0.2f), U(5))) _g.DrawEllipse(p, cx - rad, cy - rad, rad * 2, rad * 2);
        PointF At(float turn, float r) { float a = turn * MathF.Tau - MathF.PI / 2; return new(cx + MathF.Cos(a) * r, cy + MathF.Sin(a) * r); }
        for (int i = 0; i < 60; i++)
        {
            bool hour = i % 5 == 0;
            PointF a = At(i / 60f, rad * 0.93f), b = At(i / 60f, rad * (hour ? 0.86f : 0.90f));
            Line(hour ? T.Accent : T.Faint, a.X, a.Y, b.X, b.Y, hour ? 4 : 1.5f);
            if (hour) { var q = At(i / 60f, rad * 0.75f); var f = NumThin(30); Say((i == 0 ? 12 : i / 5).ToString(), f, T.Soft, q.X, q.Y + f.Size * 0.36f, 1); }
        }
        Say(now.ToString("ddd d MMM", L.Dates).ToUpperInvariant(), Strong(19), T.Label, cx, cy + rad * 0.40f, 1);
        void Hand(float turn, float len, float w, Color c) { var tip = At(turn, rad * len); var back = At(turn + 0.5f, rad * 0.08f); using var p = new Pen(c, U(w)) { StartCap = LineCap.Round, EndCap = LineCap.Round }; _g.DrawLine(p, back, tip); }
        Hand((now.Hour % 12 + now.Minute / 60f) / 12f, 0.48f, 11, T.Ink);
        Hand((now.Minute + now.Second / 60f) / 60f, 0.68f, 7, T.Ink);
        Hand(now.Second / 60f, 0.72f, 3, T.Accent);
        using (var b = new SolidBrush(T.Accent)) _g.FillEllipse(b, cx - U(10), cy - U(10), U(20), U(20));
    }

    void HeroOrbit(RectangleF r, CockpitData d)
    {
        float foot = U(76), rad = Math.Min(r.Width / 2 - U(24), (r.Height - foot) / 2 - U(24)), cx = r.X + r.Width / 2, cy = r.Y + (r.Height - foot) / 2 + U(4), w = U(15), gap = U(12);
        var rings = new (string name, float pct, string text, Color c)[]
        {
            ("GPU", d.GpuLoad, N0(d.GpuLoad, "%"), GpuColor),
            ("CPU", d.CpuLoad, N0(d.CpuLoad, "%"), CpuColor),
            ("VRAM", d.VramTotal > 0 ? d.VramUsed / d.VramTotal * 100 : float.NaN, d.VramTotal > 0 ? $"{d.VramUsed / 1024:0.0} GB" : "–", Mix(GpuColor, T.Accent3, 0.6f)),
            ("RAM", d.RamTotal > 0 ? d.RamUsed / d.RamTotal * 100 : float.NaN, d.RamTotal > 0 ? $"{d.RamUsed:0} GB" : "–", Mix(CpuColor, T.Accent3, 0.6f)),
        };
        // Three quarters of a circle each; the open quarter at the upper left holds the names. Faint behind lyrics.
        bool sings = Sings(d);
        for (int i = 0; i < rings.Length; i++)
        {
            float q = rad - i * (w + gap);
            Ring(cx, cy, q, w, rings[i].pct, sings ? A(rings[i].c, 70) : rings[i].c, -90, 270, !sings);
            float n = Say(rings[i].text, Num(18), T.Ink, cx - U(14), cy - q + U(6), 2);
            Say(rings[i].name, Strong(14), T.Label, cx - U(22) - Math.Max(n, U(56)), cy - q + U(5), 2);
        }
        float inner = rad - 4 * (w + gap);
        if (sings)
        {
            HeroLyrics(new RectangleF(r.X + U(20), r.Y + U(70), r.Width - U(40), r.Height - foot - U(80)), d);
            StatRow(new RectangleF(r.X + U(20), r.Bottom - U(58), r.Width - U(40), U(56)), d, 34, 1);
            return;
        }
        string text = d.InGame ? Fps(d.Fps) : d.Now.ToString("HH:mm");
        var f = FitNum(d.InGame ? "888" : "88:88", inner * 1.72f, inner * 1.0f);
        Say(text, f, T.Ink, cx, cy + f.Size * 0.32f, 1);
        float y = cy + f.Size * 0.32f + U(32);
        if (d.InGame)
        {
            Say($"FPS  ·  {d.Median:0.0} ms", Strong(20), T.Accent, cx, y, 1);
            if (d.Limit.Length > 0) Tag(d.Limit, T.Accent2, cx, y + U(16), 1);
            if (d.Score >= 0) Say($"{Advisor.Quality(d.Score)} {d.Score}", Strong(18), ScoreColor(d.Score), cx, cy - f.Size * 0.42f - U(14), 1);
        }
        else Say(IdleLine(d), Body(18), T.Soft, cx, y, 1, inner * 1.5f);
        StatRow(new RectangleF(r.X + U(20), r.Bottom - U(58), r.Width - U(40), U(56)), d, 34, 1);
    }

    void HeroPrint(RectangleF r, CockpitData d)
    {
        if (Sings(d)) { HeroLyrics(new RectangleF(r.X, r.Y, r.Width, r.Height - U(80)), d); StatRow(new RectangleF(r.X, r.Bottom - U(58), r.Width, U(58)), d, 38); return; }
        string text = d.InGame ? Fps(d.Fps) : d.Now.ToString("HH:mm");
        float foot = U(76), h = r.Height - foot - U(10);
        var f = FitNum(text, r.Width * (d.InGame ? 0.62f : 0.80f), h * 1.22f, thin: true);
        float w = Say(text, f, T.Ink, r.X - f.Size * 0.04f, r.Y + h * 0.5f + f.Size * 0.36f);
        float x = r.X + w + U(30), room = r.Right - x, y = r.Y + h * 0.5f + f.Size * 0.36f;
        if (d.InGame)
        {
            // Beside the number, what it means in a sentence.
            Say("frames a second", F(T.TitleFont, 30), T.Accent, x, y - U(112), 0, room);
            string how = d.Score >= 0 ? $"{Advisor.Quality(d.Score)} ({d.Score} of 100). " : "";
            Tell($"{how}{LimitText(d)}. A frame takes {d.Median:0.0} ms.", F(T.TextFont, 21), T.Soft, new RectangleF(x, y - U(96), room, U(104)));
        }
        else Tell(IdleLine(d), F(T.TitleFont, 26), T.Soft, new RectangleF(x, y - U(70), room, U(80)));
        StatRow(new RectangleF(r.X, r.Bottom - U(58), r.Width, U(58)), d, 38);
    }
}
