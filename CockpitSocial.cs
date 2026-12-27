namespace NotchHUD;

/// <summary>The Cockpit's cards for music, voice chat and streams.</summary>
sealed partial class CockpitView
{
    readonly List<(RectangleF box, string action)> _spots = new();

    /// <summary>The button under a point, such as "media next". "" when there is none.</summary>
    public string SpotAt(Point p) => _spots.FirstOrDefault(s => s.box.Contains(p)).action ?? "";

    void Media(RectangleF r, CockpitData d)
    {
        _spots.RemoveAll(s => s.action.StartsWith("media "));
        var t = d.Track;
        if (t.Title.Length == 0) { Tell("Play something in Spotify, a browser or any player, and it shows up here.", Body(17), T.Label, r); return; }
        bool wide = r.Width > U(420) && r.Height < U(150);
        float buttons = U(132), text = wide ? r.Width - buttons - U(24) : r.Width;
        Raw(t.Title, Strong(22), T.Ink, r.X, r.Y + U(20), text);
        float y = r.Y + U(62), bottom = wide ? r.Bottom : r.Bottom - U(44);
        bool bar = t.Length > 0 && y + U(26) < r.Bottom;
        // Lyrics were asked for, so on a short card they come before the progress bar, the buttons and the artist.
        if (d.Lyrics is { Lines.Count: > 0 } lyrics)
        {
            if (!wide && bottom - y < LyricOne) bottom = r.Bottom;
            float room = bottom - y;
            bar &= room >= LyricBar + (room >= LyricThree ? LyricThree : LyricOne);
            if (room < LyricOne)
            {
                Raw(lyrics.Around(t.PositionAt(d.Now)).Now, Strong(19), T.Ink, r.X, r.Y + U(46), text);
                y = bottom = r.Bottom;
            }
        }
        if (y < r.Bottom) Raw(t.Artist.Length > 0 && t.App.Length > 0 ? $"{t.Artist} · {t.App}" : t.Artist + t.App, Body(17), T.Soft, r.X, r.Y + U(46), text);
        if (bar)
        {
            int at = t.PositionNow(d.Now);
            Meter(new RectangleF(r.X, y, text, U(6)), at * 100f / t.Length, T.Accent);
            Say(Clock(at), NumThin(14), T.Label, r.X, y + U(23));
            Say(Clock(t.Length), NumThin(14), T.Label, r.X + text, y + U(23), 2);
            y += U(32);
        }
        if (y < r.Bottom) y = LyricLines(r, d, y, bottom, text);
        float cx = wide ? r.Right - buttons / 2 : r.X + r.Width / 2, cy = wide ? r.Y + r.Height / 2 : Math.Min(r.Bottom - U(20), y + U(24)), k = U(10);
        if (!wide && cy < y + U(8)) return;
        void Spot(float x, string action) => _spots.Add((new RectangleF(x - U(20), cy - U(20), U(40), U(40)), "media " + action));
        using var b = new SolidBrush(T.Ink); using var a = new SolidBrush(T.Accent);
        // Previous, play or pause, next.
        _g.FillPolygon(b, new PointF[] { new(cx - U(38), cy - k), new(cx - U(38), cy + k), new(cx - U(38) - k * 1.4f, cy) });
        _g.FillRectangle(b, cx - U(38) - k * 1.8f, cy - k, U(3), k * 2);
        if (t.Playing) { _g.FillRectangle(a, cx - U(9), cy - k * 1.2f, U(6), k * 2.4f); _g.FillRectangle(a, cx + U(3), cy - k * 1.2f, U(6), k * 2.4f); }
        else _g.FillPolygon(a, new PointF[] { new(cx - k * 0.8f, cy - k * 1.3f), new(cx - k * 0.8f, cy + k * 1.3f), new(cx + k * 1.3f, cy) });
        _g.FillPolygon(b, new PointF[] { new(cx + U(38), cy - k), new(cx + U(38), cy + k), new(cx + U(38) + k * 1.4f, cy) });
        _g.FillRectangle(b, cx + U(38) + k * 1.5f, cy - k, U(3), k * 2);
        Spot(cx - U(46), "previous"); Spot(cx, "toggle"); Spot(cx + U(46), "next");
    }

    /// <summary>The line before, the one sung now and the next; only the one sung now when there is less room. Returns where the card goes on.</summary>
    float LyricThree => U(4) + U(26) * 3;
    float LyricOne => U(4) + U(26);
    float LyricBar => U(32);

    float LyricLines(RectangleF r, CockpitData d, float y, float bottom, float width)
    {
        if (d.Lyrics is not { Lines.Count: > 0 } lyrics) return y;
        var (before, now, after) = lyrics.Around(d.Track.PositionAt(d.Now));
        float gap = U(26), top = y + U(4);
        if (top + gap * 3 <= bottom)
        {
            Raw(before, Body(16), T.Label, r.X, top + U(18), width);
            Raw(now, Strong(19), T.Ink, r.X, top + U(18) + gap, width);
            Raw(after, Body(16), T.Label, r.X, top + U(18) + gap * 2, width);
            return top + gap * 3;
        }
        if (top + gap <= bottom)
        {
            Raw(now, Strong(19), T.Ink, r.X, top + U(18), width);
            return top + gap;
        }
        return y;
    }

    void VoiceCard(RectangleF r, CockpitData d)
    {
        var v = d.Voice;
        if (v.People.Count == 0) { Tell(v.Note.Length > 0 ? v.Note : "Join a voice channel in Discord or TeamSpeak. They are switched on in Settings, Connections.", Body(17), T.Label, r); return; }
        Raw($"{v.Channel} · {v.Source}", Body(16), T.Label, r.X, r.Y + U(14), r.Width);
        float top = r.Y + U(26), row = U(31);
        int rows = Math.Max(1, (int)((r.Bottom - top) / row)), cols = v.People.Count > rows && r.Width > U(320) ? 2 : 1;
        // Whoever speaks is always in sight, whatever the size of the channel.
        var people = v.People.Count <= rows * cols ? v.People : v.People.OrderByDescending(p => p.Talking).ThenByDescending(p => p.Me).Take(rows * cols - 1).ToList();
        float w = r.Width / cols;
        for (int i = 0; i < people.Count; i++)
        {
            var p = people[i];
            float x = r.X + i / rows * w, y = top + i % rows * row + row / 2;
            float size = U(p.Talking ? 15 : 10);
            using (var b = new SolidBrush(p.Talking ? T.Good : p.Muted || p.Deaf ? A(T.Hot, 150) : Rule(70))) _g.FillEllipse(b, x + U(8) - size / 2, y - size / 2, size, size);
            if (p.Talking) using (var pen = new Pen(A(T.Good, 110), U(2))) _g.DrawEllipse(pen, x + U(8) - size * 0.8f, y - size * 0.8f, size * 1.6f, size * 1.6f);
            float right = w - U(12);
            if (p.Deaf || p.Muted) right -= Say(p.Deaf ? "deaf" : "muted", Body(14), T.Label, x + right, y + U(5), 2) + U(10);
            Raw(p.Name, p.Talking ? Strong(18) : Body(18), p.Talking ? T.Ink : p.Muted ? T.Label : T.Soft, x + U(26), y + U(6), right - U(26));
        }
        if (people.Count < v.People.Count) Say($"and {v.People.Count - people.Count} more", Body(15), T.Label, r.Right, r.Y + U(14), 2);
    }

    void StreamCard(RectangleF r, CockpitData d)
    {
        var s = d.Stream;
        if (!s.Obs && s.Channel.Length == 0) { Tell(s.Note.Length > 0 ? s.Note : "Shows OBS and your Twitch chat. They are switched on in Settings, Connections.", Body(17), T.Label, r); return; }
        float y = r.Y;
        if (s.Obs)
        {
            float x = r.X;
            if (s.Live) x += Tag("LIVE", T.Hot, x, y) + U(12);
            if (s.Recording) x += Tag("REC", T.Warn, x, y) + U(12);
            if (!s.Live && !s.Recording) x += Say("OBS is ready", Strong(18), T.Soft, x, y + U(19)) + U(12);
            else x += Say(Clock(s.Live ? s.LiveSec : s.RecordSec), Num(22), T.Ink, x, y + U(20)) + U(16);
            string more = s.Live ? $"{s.Kbps:0} kbit/s · {s.Fps:0} FPS" : $"{s.Fps:0} FPS";
            Say(more, Body(16), T.Soft, x, y + U(19), 0, r.Right - x);
            y += U(34);
            if (s.SkippedPct >= 0.5f) { Say($"{s.SkippedPct:0.0}% of the frames did not get out: the connection is too slow", Body(15), s.SkippedPct >= 3 ? T.Hot : T.Warn, r.X, y + U(14), 0, r.Width); y += U(26); }
        }
        else if (s.Note.Length > 0 && s.Channel.Length == 0) { Tell(s.Note, Body(16), T.Label, new RectangleF(r.X, y, r.Width, r.Bottom - y)); return; }
        if (s.Channel.Length == 0) return;
        Say($"Chat of {s.Channel}", Strong(14), T.Label, r.X, y + U(14), 0, r.Width * 0.6f);
        Say($"{s.ChatPerMin:0} a minute", Body(14), T.Label, r.Right, y + U(14), 2);
        y += U(24);
        // The newest at the bottom, as in every chat.
        var f = Body(16);
        float h = f.Height * 1.12f;
        int fit = Math.Max(0, (int)((r.Bottom - y) / h));
        var lines = s.Chat.TakeLast(fit).ToList();
        if (s.Chat.Count == 0 && fit > 0) Say("No messages yet", f, T.Faint, r.X, y + U(16));
        foreach (var l in lines)
        {
            float w = Raw(l.Name, Strong(16), T.Accent, r.X, y + U(16), r.Width * 0.4f);
            Raw(l.Text, f, T.Ink, r.X + w + U(10), y + U(16), r.Width - w - U(10));
            y += h;
        }
    }

    /// <summary>What other people wrote, exactly as they wrote it.</summary>
    float Raw(string text, Font f, Color c, float x, float baseline, float max)
    {
        float w = _g.MeasureString(text, f, PointF.Empty, _line).Width;
        // Every round is at least one letter shorter, so this always ends.
        for (int keep = text.Length; w > max && keep > 1; w = _g.MeasureString(text, f, PointF.Empty, _line).Width)
        {
            keep = Math.Clamp((int)(keep * max / w), 1, keep - 1);
            text = text[..keep].TrimEnd('…', ' ') + "…";
        }
        using var b = new SolidBrush(c);
        _g.DrawString(text, f, b, x, baseline - Ascent(f), _line);
        return w;
    }
}
