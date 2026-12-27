using System.Drawing.Drawing2D;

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
        // The cover at the top left, as high as the title and the artist; beside them the rest of the width.
        float art = U(54), lx = r.X + art + U(14), line = Math.Max(U(40), text - art - U(14));
        Cover(new RectangleF(r.X, r.Y + U(2), art, art), d.Cover);
        Raw(t.Title, Strong(22), T.Ink, lx, r.Y + U(20), line);
        float y = r.Y + U(62), bottom = wide ? r.Bottom : r.Bottom - U(44);
        bool bar = t.Length > 0 && y + U(26) < r.Bottom;
        // Lyrics were asked for, so on a short card they come before the progress bar, the buttons and the artist;
        // unless the main card sings them in place of the clock.
        if (d.Lyrics is { Lines.Count: > 0 } lyrics && !Sings(d))
        {
            if (!wide && bottom - y < LyricOne) bottom = r.Bottom;
            float room = bottom - y;
            bar &= room >= LyricBar + (room >= LyricThree ? LyricThree : LyricOne);
            if (room < LyricOne)
            {
                LyricBand(new RectangleF(lx, r.Y + U(28), line, U(26)), d, 1);
                y = bottom = r.Bottom;
            }
        }
        if (y < r.Bottom) Raw(t.Artist.Length > 0 && t.App.Length > 0 ? $"{t.Artist} · {t.App}" : t.Artist + t.App, Body(17), T.Soft, lx, r.Y + U(46), line);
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

    Bitmap? _cover;
    byte[]? _coverOf;

    /// <summary>The cover with rounded corners; a note in its place while there is none, so that the text stays where it is.</summary>
    void Cover(RectangleF box, byte[]? bytes)
    {
        if (!ReferenceEquals(bytes, _coverOf))
        {
            _coverOf = bytes;
            _cover?.Dispose();
            _cover = Picture(bytes, (int)Math.Ceiling(box.Width * 2));
        }
        using var p = Round(box, U(8));
        if (_cover is { } pic)
        {
            var state = _g.Save();
            _g.SetClip(p, CombineMode.Intersect);
            _g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            // Not square, as video pictures are: filled from the middle.
            float k = Math.Max(box.Width / pic.Width, box.Height / pic.Height), w = pic.Width * k, h = pic.Height * k;
            _g.DrawImage(pic, box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
            _g.Restore(state);
            using var edge = new Pen(Rule(30), 1);
            _g.DrawPath(edge, p);
            return;
        }
        using (var b = new SolidBrush(Rule(16))) _g.FillPath(b, p);
        var f = Strong(24);
        SayOn(_g, "♪", f, T.Accent, box.X + box.Width / 2 - _g.MeasureString("♪", f, PointF.Empty, _line).Width / 2, box.Y + box.Height / 2 + Ascent(f) / 2 - U(2));
    }

    /// <summary>A picture from a player's bytes, made small once. Null when they are not a picture.</summary>
    internal static Bitmap? Picture(byte[]? bytes, int size)
    {
        if (bytes is not { Length: > 0 }) return null;
        try
        {
            using var ms = new MemoryStream(bytes);
            using var img = Image.FromStream(ms, false, true);
            float k = Math.Min(1, size / (float)Math.Max(img.Width, img.Height));
            int w = Math.Max(1, (int)(img.Width * k)), h = Math.Max(1, (int)(img.Height * k));
            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(bmp);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, 0, 0, w, h);
            return bmp;
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException) { return null; }
    }

    float LyricThree => U(4) + U(26) * 3;
    float LyricOne => U(4) + U(26);
    float LyricBar => U(32);

    /// <summary>The line before, the one sung now and the next; only the one sung now when there is less room. Returns where the card goes on.</summary>
    float LyricLines(RectangleF r, CockpitData d, float y, float bottom, float width)
    {
        if (d.Lyrics is not { Lines.Count: > 0 } || Sings(d)) return y;
        float gap = U(26), top = y + U(4);
        if (top + gap * 3 <= bottom) { LyricBand(new RectangleF(r.X, top, width, gap * 3), d, 3); return top + gap * 3; }
        if (top + gap <= bottom) { LyricBand(new RectangleF(r.X, top, width, gap), d, 1); return top + gap; }
        return y;
    }

    // Where the line sung now was drawn last, so that the card knows whether it has to move.
    float _lyricRoom;
    int _lyricRows; // 0 before the first picture; the font itself is not kept, as a new layout disposes of it
    StringFormat? _trail;

    static float Ease(float t) => 1 - (1 - t) * (1 - t) * (1 - t);
    static float Smooth(float t) => t * t * (3 - 2 * t);
    const float Change = 0.4f; // seconds a new line takes to slide in

    static string LyricText(Lyrics ly, int n) => n >= 0 && n < ly.Lines.Count ? (ly.Lines[n].Text.Length > 0 ? ly.Lines[n].Text : "♪") : n == -1 ? "♪" : "";

    /// <summary>
    /// Lines of lyrics in a box: three (before, now, next) or only the one sung now. A new line slides in from
    /// below; a line too long for the box scrolls along while it is sung; timed words light up one by one.
    /// </summary>
    void LyricBand(RectangleF box, CockpitData d, int rows)
    {
        var ly = d.Lyrics!;
        float pos = d.Track.PositionAt(NowOf(d)), gap = U(26), first = box.Y + U(18);
        int i = ly.Index(pos);
        var font = Strong(rows == 3 ? 18 : 19);
        (_lyricRoom, _lyricRows) = (box.Width, rows);
        // How far the change to this line has gone: 0 just now, 1 settled.
        float k = Lively && i >= 0 ? Ease(Math.Clamp((pos - ly.Lines[i].At) / Change, 0, 1)) : 1, slide = (1 - k) * gap;
        var state = _g.Save();
        _g.SetClip(RectangleF.Inflate(box, 0, U(3)), CombineMode.Intersect);
        void Other(int n, float baseline, Color c) { if (c.A > 4) Raw(LyricText(ly, n), font, c, box.X, baseline, box.Width); }
        if (rows == 3)
        {
            Other(i - 2, first - gap + slide, A(T.Label, (int)(255 * (1 - k))));
            Other(i - 1, first + slide, Mix(T.Ink, T.Label, k));
            Sung(ly, i, pos, font, box, first + gap + slide, Mix(T.Label, T.Ink, k));
            Other(i + 1, first + gap * 2 + slide, A(T.Label, (int)(255 * k)));
        }
        else
        {
            Other(i - 1, first - gap * k, A(T.Ink, (int)(255 * (1 - k))));
            Sung(ly, i, pos, font, box, first + slide, A(T.Ink, (int)(255 * k)));
        }
        _g.Restore(state);
    }

    /// <summary>How far a line has to be moved to the left now, so that what is sung can be seen. 0 when it fits.</summary>
    float LyricShift(Lyrics ly, int n, float pos, Font font, float room)
    {
        if (n < 0 || n >= ly.Lines.Count) return 0;
        string s = LyricText(ly, n);
        float w = _g.MeasureString(s, font, PointF.Empty, _line).Width;
        if (w <= room) return 0;
        float sung = ly.Sung(n, pos);
        if (!float.IsNaN(sung)) return Math.Clamp(SungX(s, sung, font) - room * 0.45f, 0, w - room);
        // Without timed words: wait a moment, go along evenly while it is sung, and rest at the end.
        float at = ly.Lines[n].At, u = Math.Clamp((pos - at - 0.8f) / Math.Max(0.5f, ly.EndOf(n) - at - 1.8f), 0, 1);
        return (w - room) * (Lively ? Smooth(u) : u < 0.5f ? 0 : 1);
    }

    float SungX(string s, float sung, Font font)
    {
        _trail ??= new StringFormat(_line) { FormatFlags = _line.FormatFlags | StringFormatFlags.MeasureTrailingSpaces };
        int whole = Math.Clamp((int)sung, 0, s.Length);
        float a = whole == 0 ? 0 : _g.MeasureString(s[..whole], font, PointF.Empty, _trail).Width;
        if (whole >= s.Length) return a;
        float b = _g.MeasureString(s[..(whole + 1)], font, PointF.Empty, _trail).Width;
        return a + (b - a) * (sung - whole);
    }

    /// <summary>The line sung now: moved along when it is long, and with timed words lit up to where the singing is.</summary>
    void Sung(Lyrics ly, int n, float pos, Font font, RectangleF box, float baseline, Color c)
    {
        string s = LyricText(ly, n);
        if (s.Length == 0 || c.A <= 4) return;
        float w = _g.MeasureString(s, font, PointF.Empty, _line).Width, sung = ly.Sung(n, pos);
        if (w <= box.Width) { Paint(_g, box.X, baseline); return; }
        // Too long: drawn on its own, so that it can fade out where the card cuts it.
        float shift = LyricShift(ly, n, pos, font, box.Width), top = baseline - Ascent(font) - U(4);
        int bw = (int)Math.Ceiling(box.Width), bh = (int)Math.Ceiling(font.Height + U(10));
        if (_lineBmp is not { } bmp || bmp.Width != bw || bmp.Height != bh)
        {
            _lineBmp?.Dispose();
            _lineBmp = bmp = new Bitmap(bw, bh, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        }
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Paint(g, -shift, baseline - top);
        }
        Fade(bmp, shift > 0.5f, w - shift > box.Width + 0.5f, Math.Min(U(36), bw / 4f));
        _g.DrawImage(bmp, new RectangleF(box.X, top, bw, bh), new RectangleF(0, 0, bw, bh), GraphicsUnit.Pixel);

        void Paint(Graphics g, float x, float bl)
        {
            if (float.IsNaN(sung)) { SayOn(g, s, font, c, x, bl); return; }
            // Timed words: what is still to come is dim, and the light sweeps over each word while it is sung.
            SayOn(g, s, font, A(T.Label, c.A), x, bl);
            float to = SungX(s, sung, font);
            var state = g.Save();
            g.SetClip(new RectangleF(x - U(2), bl - font.Height * 1.5f, to + U(2), font.Height * 2), CombineMode.Intersect);
            SayOn(g, s, font, A(T.Accent, c.A), x, bl);
            g.Restore(state);
            // And a line grows under the word being sung.
            if (ly.Lines[n].Words!.FirstOrDefault(wd => sung >= wd.Start && sung < wd.Start + wd.Length) is { } word)
            {
                float from = SungX(s, word.Start, font);
                using var b = new SolidBrush(A(T.Accent, c.A * 3 / 4));
                g.FillRectangle(b, x + from, bl + U(4), Math.Max(0, to - from), Math.Max(1, U(2)));
            }
        }
    }

    Bitmap? _lineBmp;

    /// <summary>Lets the ends of a line drawn on its own fade away, where it goes on beyond the card.</summary>
    static void Fade(Bitmap bmp, bool left, bool right, float width)
    {
        if (!left && !right || width < 2) return;
        var rect = new Rectangle(0, 0, bmp.Width, bmp.Height);
        var data = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        try
        {
            var px = new byte[data.Stride * bmp.Height];
            System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
            int f = (int)width;
            for (int x = 0; x < bmp.Width; x++)
            {
                float m = 1;
                if (left && x < f) m = x / (float)f;
                if (right && x >= bmp.Width - f) m = Math.Min(m, (bmp.Width - 1 - x) / (float)f);
                if (m >= 1) continue;
                m = Smooth(Math.Clamp(m, 0, 1));
                for (int y = 0; y < bmp.Height; y++)
                {
                    int i = y * data.Stride + x * 4; // premultiplied: every part goes down together
                    for (int k = 0; k < 4; k++) px[i + k] = (byte)(px[i + k] * m);
                }
            }
            System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
        }
        finally { bmp.UnlockBits(data); }
    }

    void SayOn(Graphics g, string s, Font f, Color c, float x, float baseline)
    {
        using var b = new SolidBrush(c);
        g.DrawString(s, f, b, x, baseline - Ascent(f), _line);
    }

    /// <summary>A number that changes with every picture while the lyrics move, and only with the line when they rest.</summary>
    int LyricFrame(CockpitData d)
    {
        if (d.Lyrics is not { Lines.Count: > 0 } ly || Sings(d)) return 0;
        float pos = d.Track.PositionAt(NowOf(d));
        int i = ly.Index(pos);
        if (i < 0) return -1;
        float since = pos - ly.Lines[i].At, sung = ly.Sung(i, pos);
        var font = _lyricRows == 0 ? null : Strong(_lyricRows == 3 ? 18 : 19);
        float shift = font == null ? 0 : LyricShift(ly, i, pos, font, _lyricRoom);
        if (!Lively) return HashCode.Combine(i, (int)shift, float.IsNaN(sung) ? -1 : (int)sung);
        bool moving = since < Change + 0.05f || !float.IsNaN(sung) && sung < ly.Lines[i].Text.Length
            || shift > 0 && shift < _g.MeasureString(LyricText(ly, i), font!, PointF.Empty, _line).Width - _lyricRoom - 0.5f;
        return moving ? HashCode.Combine(i, (int)(pos * 60)) : HashCode.Combine(i, (int)shift);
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
