using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>The top of a session report: what was played, the four numbers that matter, and the frame rate over the session with what happened when.</summary>
sealed class ReportHead : Control
{
    /// <param name="Kind">2 it cost frames, 1 worth knowing, 0 a note.</param>
    internal readonly record struct Mark(int Sec, string Text, int Kind);

    static readonly Regex Timed = new(@"^(\d+):(\d\d)\s+(.+)$", RegexOptions.Compiled);
    static readonly ThemeSpec T = Theme.Get("Ice");

    readonly SessionRecord _r;
    readonly List<Mark> _marks;
    int _hover = -1;

    bool HasCurve => _r.Curve is { Count: >= 4 } && _r.CurveSec > 0;
    int Total => HasCurve ? _r.Curve!.Count * _r.CurveSec : 0;

    public ReportHead(SessionRecord r)
    {
        _r = r;
        _marks = r.Events.Select(Parse).Where(m => m.Text.Length > 0).ToList();
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        BackColor = Dark.Back;
        AccessibleName = L.T($"{r.Game}: {r.Avg:0} FPS average, {r.Low1:0} 1% low, {r.Low01:0} 0.1% low, smoothness {r.Smoothness}/100");
    }

    /// <summary>How tall it wants to be, in the units of a screen without scaling. Older sessions have no curve.</summary>
    public int Wanted => HasCurve ? 268 : 138;

    internal static Mark Parse(string line)
    {
        var m = Timed.Match(line);
        if (!m.Success || !int.TryParse(m.Groups[1].Value, out int min)) return new(0, "", 0);
        string text = m.Groups[3].Value;
        int kind = text.StartsWith("Stutter") || text.StartsWith("FPS drop") || text.StartsWith("Game froze") || text.Contains("crash") ? 2
            : text.StartsWith("Loading screen") || text.StartsWith("Cutscene") || text.StartsWith("Menu") || text.StartsWith("Throttling stopped") ? 0 : 1;
        return new(min * 60 + int.Parse(m.Groups[2].Value), text, kind);
    }

    /// <summary>Events of one step of the curve.</summary>
    internal List<Mark> At(int step) => _marks.Where(m => Math.Min(m.Sec / _r.CurveSec, _r.Curve!.Count - 1) == step).ToList();

    float Px(float v) => v * DeviceDpi / 96f;
    RectangleF Plot => new(Px(50), Px(142), Math.Max(10, Width - Px(50 + 20)), Px(82));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = -1;
        var p = Plot;
        if (HasCurve && e.Y >= p.Top - Px(6) && e.Y <= p.Bottom + Px(24) && e.X >= p.Left - Px(8) && e.X <= p.Right + Px(8)) h = Math.Clamp((int)((e.X - p.Left) / p.Width * _r.Curve!.Count), 0, _r.Curve.Count - 1);
        if (h != _hover) { _hover = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { if (_hover >= 0) { _hover = -1; Invalidate(); } }

    static string Clock(int sec) => sec >= 3600 ? $"{sec / 3600}:{sec / 60 % 60:00} h" : $"{sec / 60} min";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Dark.Back);
        using var title = new Font("Segoe UI Semibold", 15f); using var small = new Font("Segoe UI", 8.5f); using var text = new Font("Segoe UI", 9.5f); using var number = new Font("Bahnschrift SemiBold", 21f);
        const TextFormatFlags One = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        void Say(string s, Font f, Color c, float x, float y, float w, TextFormatFlags more = 0) => TextRenderer.DrawText(g, s, f, Rectangle.Round(new RectangleF(x, y, w, f.GetHeight(g) + 2)), c, One | more);

        Say(_r.Game, title, Dark.Text, Px(16), Px(10), Width - Px(32));
        Say(L.T($"{_r.Start:dddd d MMMM yyyy, HH:mm} · {Length(_r.Seconds)} · {(_r.Kind == "benchmark" ? "benchmark" : "play session")}"), text, Dark.Dim, Px(17), Px(42), Width - Px(34));

        var tiles = new (string label, string value, string more, Color ink)[]
        {
            ("Average", $"{_r.Avg:0}", "FPS", Dark.Text), ("1% low", $"{_r.Low1:0}", "FPS", Dark.Text), ("0.1% low", $"{_r.Low01:0}", "FPS", Dark.Text),
            ("Smoothness", $"{_r.Smoothness}", Advisor.Quality(_r.Smoothness), _r.Smoothness >= 80 ? Theme.Good : _r.Smoothness >= 55 ? Theme.Warn : Theme.Hot),
            ("Stutters", $"{_r.Stutters}", _r.Seconds >= 60 ? $"{_r.Stutters / (_r.Seconds / 60f):0.0} a minute" : "", Dark.Text),
        };
        float gap = Px(8), w = (Width - Px(32) - gap * (tiles.Length - 1)) / tiles.Length;
        for (int i = 0; i < tiles.Length; i++)
        {
            var (label, value, more, ink) = tiles[i];
            var box = new RectangleF(Px(16) + i * (w + gap), Px(68), w, Px(60));
            using (var b = new SolidBrush(Color.FromArgb(34, 34, 38))) g.FillRectangle(b, box);
            Say(L.T(label), small, Dark.Dim, box.X + Px(10), box.Y + Px(6), box.Width - Px(14));
            Say(value, number, ink, box.X + Px(9), box.Y + Px(22), box.Width - Px(12));
            float after = TextRenderer.MeasureText(g, value, number, Size.Empty, TextFormatFlags.NoPadding).Width + Px(15);
            if (more.Length > 0) Say(L.T(more), small, Dark.Dim, box.X + after, box.Y + Px(36), box.Width - after - Px(4));
        }
        if (HasCurve) Curve(g, small, text);
    }

    static string Length(int s) => s >= 3600 ? $"{s / 3600} h {s / 60 % 60} min" : $"{s / 60} min {s % 60} s";

    void Curve(Graphics g, Font small, Font text)
    {
        var c = _r.Curve!;
        var p = Plot;
        float most = Math.Max(10, c.Max() * 1.03f), step = most > 400 ? 200 : most > 160 ? 100 : most > 70 ? 50 : 20;
        float top = MathF.Ceiling(most / step) * step;
        float X(float sec) => p.Left + p.Width * Math.Clamp(sec / Total, 0, 1);
        float Y(float fps) => p.Bottom - p.Height * Math.Clamp(fps / top, 0, 1);
        const TextFormatFlags Plain = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
        using (var line = new Pen(Color.FromArgb(44, 44, 50)))
            for (float v = 0; v <= top + .1f; v += step)
            {
                g.DrawLine(line, p.Left, Y(v), p.Right, Y(v));
                TextRenderer.DrawText(g, $"{v:0}", small, Rectangle.Round(new RectangleF(0, Y(v) - Px(8), p.Left - Px(6), Px(16))), Dark.Dim, Plain | TextFormatFlags.Right);
            }
        // Whole minutes or hours along the bottom, below the marks.
        int every = new[] { 60, 120, 300, 600, 900, 1800, 3600, 7200, 14400 }.First(s => Total / (double)s <= 8 || s == 14400);
        for (int s = 0; s <= Total; s += every)
        {
            var at = Rectangle.Round(new RectangleF(X(s) - Px(30), p.Bottom + Px(14), Px(60), Px(16)));
            at.X = Math.Clamp(at.X, (int)p.Left - (int)Px(8), Width - at.Width);
            TextRenderer.DrawText(g, L.T(Clock(s)), small, at, Dark.Dim, Plain | (s == 0 ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
        }

        g.SmoothingMode = SmoothingMode.AntiAlias;
        var pts = c.Select((v, i) => new PointF(X((i + .5f) * _r.CurveSec), Y(v))).ToList();
        using (var area = new GraphicsPath())
        {
            area.AddLines(pts.Prepend(new(p.Left, pts[0].Y)).Append(new(p.Right, pts[^1].Y)).Append(new(p.Right, p.Bottom)).Append(new(p.Left, p.Bottom)).ToArray());
            area.CloseFigure();
            using var fill = new SolidBrush(Color.FromArgb(40, T.Accent));
            g.FillPath(fill, area);
        }
        using (var pen = new Pen(T.Accent, Px(1.8f)) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts.Prepend(new(p.Left, pts[0].Y)).Append(new(p.Right, pts[^1].Y)).ToArray());
        // One dot for each step with events, in the colour of the worst.
        float dot = Px(5);
        for (int i = 0; i < c.Count; i++)
        {
            var here = At(i);
            if (here.Count == 0) continue;
            int kind = here.Max(m => m.Kind);
            using var b = new SolidBrush(kind == 2 ? Theme.Hot : kind == 1 ? Theme.Warn : Dark.Dim);
            g.FillEllipse(b, pts[i].X - dot / 2, p.Bottom + Px(5), dot, dot);
        }
        if (_hover < 0 || _hover >= c.Count) return;

        // What it was at that moment.
        var spot = pts[_hover];
        using (var pen = new Pen(Color.FromArgb(120, 255, 255, 255))) g.DrawLine(pen, spot.X, p.Top, spot.X, p.Bottom);
        using (var b = new SolidBrush(T.Accent)) g.FillEllipse(b, spot.X - Px(4), spot.Y - Px(4), Px(8), Px(8));
        var events = At(_hover);
        var lines = new List<(string s, Color c)> { (L.T($"{Clock(_hover * _r.CurveSec)} · {c[_hover]} FPS"), Dark.Text) };
        foreach (var m in events.OrderByDescending(m => m.Kind).ThenBy(m => m.Sec).Take(3)) lines.Add((L.T(m.Text), m.Kind == 2 ? Theme.Hot : m.Kind == 1 ? Theme.Warn : Dark.Dim));
        if (events.Count > 3) lines.Add((L.T(events.Count == 4 ? "and one more event" : $"and {events.Count - 3} more events"), Dark.Dim));
        float wide = Math.Min(Width - Px(40), lines.Max(l => TextRenderer.MeasureText(g, l.s, small, Size.Empty, TextFormatFlags.NoPadding).Width) + Px(18)), high = Px(9) + lines.Count * Px(16);
        float left = spot.X + Px(12) + wide > Width - Px(8) ? Math.Max(Px(8), spot.X - Px(12) - wide) : spot.X + Px(12);
        var card = new RectangleF(left, Math.Max(Px(4), p.Bottom - high), wide, high);
        using (var b = new SolidBrush(Color.FromArgb(246, 46, 46, 52))) g.FillRectangle(b, card);
        using (var pen = new Pen(Color.FromArgb(82, 82, 92))) g.DrawRectangle(pen, card.X, card.Y, card.Width, card.Height);
        for (int i = 0; i < lines.Count; i++)
            TextRenderer.DrawText(g, lines[i].s, small, Rectangle.Round(new RectangleF(card.X + Px(9), card.Y + Px(5) + i * Px(16), card.Width - Px(14), Px(16))), lines[i].c, Plain | TextFormatFlags.EndEllipsis);
    }

    /// <summary>For a preview: as if the pointer were there.</summary>
    internal void Point(int step) { _hover = step; Invalidate(); }
}
