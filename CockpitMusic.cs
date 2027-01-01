using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace NotchHUD;

/// <summary>
/// The Cockpit moving with the music. Everything is drawn in the room around the cards (the gaps between them and
/// the edges of the screen), never on a card, so no card is drawn again for it and its numbers stay as they are.
/// Six effects at once, from the design canvas "Cockpit music effects":
/// aurora (soft light drifting behind the cards, breathing with the bass), glow (the edges of the cards with the
/// bass), rings (thin rings spreading from the music card on each beat), embers (sparks rising through the gaps, a
/// burst on each kick), horizon (the sound as a glowing wave along the bottom, with its reflection) and orbit (a light
/// running around each card, one lap a bar).
/// </summary>
sealed partial class CockpitView
{
    Region? _air;
    readonly List<(GraphicsPath Path, PointF Centre, bool Music)> _halos = new();
    readonly List<(PointF[] Points, float[] At, float Length)> _tracks = new();
    PointF _origin;
    float _reach, _floor, _f;
    public bool MusicShown { get; private set; }

    // What moves from one frame to the next.
    readonly Stopwatch _clock = Stopwatch.StartNew();
    double _was, _lap, _sparksDue;
    int _beatsSeen = -1;
    readonly List<double> _rings = new();
    struct Spark { public float X, Y, Vx, Vy, Life, Max, R, Phase; public bool Second; }
    readonly List<Spark> _sparks = new();
    Random _luck = new(7);

    // Drawn once for each theme and strength: soft lights, in eight steps of brightness, and the aurora's small canvas.
    const int Steps = 8;
    Bitmap[]? _embers, _heads;
    (string Theme, float Strength) _spritesFor;
    Bitmap? _haze;
    readonly ImageAttributes _stretch = new();

    /// <summary>The room around the cards, where the music is drawn. Null before the first layout.</summary>
    public Region? Air => _air;

    /// <summary>Cards that stand free, without a frame: a glow around an invisible box would look wrong.</summary>
    bool Bare(Card c) => Style == Look.Cluster && c.Id is "cpu" or "gpu" || c.Id == "hero" && Style is Look.Cluster or Look.Orbit;

    void SetupMusic()
    {
        foreach (var h in _halos) h.Path.Dispose();
        _halos.Clear();
        _tracks.Clear();
        _air?.Dispose();
        MusicShown = false;
        Forget();
        var all = new Rectangle(Point.Empty, Size);
        _air = new Region(new Rectangle(0, (int)MathF.Ceiling(HeadHeight), Size.Width, Size.Height - (int)MathF.Ceiling(HeadHeight)));
        foreach (var c in _cards)
        {
            // Exactly what a card restores when it is drawn again, so the two never paint over each other.
            _air.Exclude(Rectangle.Intersect(Rectangle.Ceiling(RectangleF.Inflate(c.Outer, 1, 1)), all));
            if (Bare(c) || Style == Look.Editorial) continue;
            var r = c.Outer;
            float corner = Style switch { Look.Terminal or Look.Hud => 0, Look.Cluster => U(16), _ => U(Style == Look.Orbit ? 24 : 18) };
            var p = Style switch
            {
                Look.Terminal => Box(r),
                Look.Hud when T.Name == "Cyberpunk" => Cut(r, 0, U(22)),
                Look.Hud => Box(r),
                _ => Round(r, corner),
            };
            _halos.Add((p, new PointF(r.X + r.Width / 2, r.Y + r.Height / 2), c.Id == "media"));

            // The way the orbit's light runs: just outside the card, in the gap.
            float off = Math.Clamp(_gap * 0.35f, 2, U(6));
            using var way = corner > 0 ? Round(RectangleF.Inflate(r, off, off), corner + off) : Box(RectangleF.Inflate(r, off, off));
            way.Flatten(null, 0.5f);
            var pts = way.PathPoints;
            if (pts.Length < 3) continue;
            pts = [.. pts, pts[0]];
            var at = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++) at[i] = at[i - 1] + Dist(pts[i - 1], pts[i]);
            if (at[^1] > 1) _tracks.Add((pts, at, at[^1]));
        }
        var media = _cards.FirstOrDefault(c => c.Id == "media") ?? _cards.FirstOrDefault(c => c.Id == "hero");
        _origin = media != null ? new PointF(media.Outer.X + media.Outer.Width / 2, media.Outer.Y + media.Outer.Height / 2) : new PointF(Size.Width / 2f, Size.Height / 2f);
        _reach = MathF.Sqrt(Size.Width * (float)Size.Width + Size.Height * (float)Size.Height);
        _floor = _cards.Count > 0 ? _cards.Max(c => c.Outer.Bottom) + 1 : Size.Height;
        _f = Math.Min(Size.Width, Size.Height) / 585f; // the design canvas was 1040 by 585
        _haze?.Dispose();
        _haze = new Bitmap(Math.Max(8, Size.Width / 8), Math.Max(8, Size.Height / 8), PixelFormat.Format32bppPArgb);
        _stretch.SetWrapMode(WrapMode.TileFlipXY);

        static GraphicsPath Box(RectangleF r) { var p = new GraphicsPath(); p.AddRectangle(r); return p; }
        static float Dist(PointF a, PointF b) => MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
    }

    /// <summary>The rings and sparks of the last music, gone when it stops.</summary>
    void Forget()
    {
        _rings.Clear();
        _sparks.Clear();
        _beatsSeen = -1;
        _sparksDue = 0;
        _luck = new Random(7);
    }

    void DisposeMusic()
    {
        _haze?.Dispose();
        _stretch.Dispose();
        foreach (var b in _embers ?? []) b.Dispose();
        foreach (var b in _heads ?? []) b.Dispose();
    }

    /// <summary>
    /// Draws the music into the room around the cards. Returns whether anything changed there, so the window
    /// knows to show <see cref="Air"/> again. <paramref name="strength"/> is 0 to 1.
    /// </summary>
    public bool DrawMusic(Bitmap target, Pulse p, float strength)
    {
        if (_still == null || _air == null) return false;
        bool show = strength > 0 && !p.Quiet;
        if (!show && !MusicShown) return false;
        using var g = Graphics.FromImage(target);
        Prepare(g);
        var state = g.Save();
        g.Clip = _air;
        Copy(_air);
        MusicShown = show;
        double now = _clock.Elapsed.TotalSeconds;
        float dt = (float)Math.Clamp(now - _was, 0, 0.05);
        _was = now;
        if (!show) Forget();
        else
        {
            float k = strength, bass = Math.Clamp(p.Bass, 0, 1), hit = Math.Clamp(p.Kick, 0, 1), level = Math.Clamp(p.Level, 0, 1);
            Color a1 = T.Accent, a2 = T.Accent2;
            Sprites(a1, a2, k);

            // A new beat: a ring from the music card and a burst of sparks. The first frame starts with sparks already on their way.
            bool first = _beatsSeen < 0;
            if (p.Beats != _beatsSeen && p.SinceBeat < 0.5)
            {
                _rings.Add(now - p.SinceBeat);
                if (!first) for (int i = 0; i < Math.Round(12 * k); i++) Ember(true);
            }
            _beatsSeen = p.Beats;
            if (first)
                for (int i = 0; i < 40 * k; i++)
                {
                    Ember(false);
                    var s = _sparks[^1];
                    s.Life = (float)_luck.NextDouble() * s.Max * 0.8f;
                    s.Y += s.Vy * s.Life;
                    _sparks[^1] = s;
                }

            Aurora(g, now, bass, hit, k, a1, a2);
            Glow(g, bass, hit, k, a1, a2);
            Rings(g, now, k, a1, a2);
            Embers(g, now, dt, level, hit, k);
            Horizon(g, p.Bands, hit, k, a1, a2);
            double period = p.Period is > 0.25 and < 1.5 ? p.Period : 0.55;
            _lap = (_lap + dt / (4 * period)) % 1;
            Orbit(g, hit, k, a1, a2);
        }
        g.Restore(state);
        return true;
    }

    /// <summary>Three soft lights drifting slowly, drawn small and stretched: the gaps show them as light behind the cards.</summary>
    void Aurora(Graphics g, double now, float bass, float hit, float k, Color a1, Color a2)
    {
        var haze = _haze!;
        float sx = haze.Width / (float)Size.Width, sy = haze.Height / (float)Size.Height;
        using (var h = Graphics.FromImage(haze))
        {
            h.Clear(Color.Transparent);
            h.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < 3; i++)
            {
                float cx = Size.Width * (0.15f + 0.7f * (0.5f + 0.5f * MathF.Sin((float)now * 0.06f + i * 2.1f)));
                float cy = Size.Height * (0.25f + 0.5f * (0.5f + 0.5f * MathF.Sin((float)now * 0.045f + i * 1.7f)));
                float r = _reach * (0.277f + 0.126f * bass + 0.05f * i);
                float a = Math.Clamp((0.07f + 0.32f * bass + 0.12f * hit) * k, 0, 0.6f);
                var c = i == 1 ? a2 : a1;
                using var path = new GraphicsPath();
                path.AddEllipse((cx - r) * sx, (cy - r) * sy, 2 * r * sx, 2 * r * sy);
                using var brush = new PathGradientBrush(path)
                {
                    CenterPoint = new PointF(cx * sx, cy * sy),
                    InterpolationColors = new ColorBlend
                    {
                        Colors = [A(c, 0), A(c, (int)(a * 0.35f * 255)), A(c, (int)(a * 255))],
                        Positions = [0, 0.5f, 1],
                    },
                };
                h.FillPath(brush, path);
            }
        }
        var mode = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.DrawImage(haze, new Rectangle(Point.Empty, Size), 0, 0, haze.Width, haze.Height, GraphicsUnit.Pixel, _stretch);
        g.InterpolationMode = mode;
    }

    /// <summary>The edges of the cards glow in the theme's two colours with the bass; the music card most on a kick.</summary>
    void Glow(Graphics g, float bass, float hit, float k, Color a1, Color a2)
    {
        int i = 0;
        using var pen = new Pen(Color.Black) { LineJoin = LineJoin.Round };
        foreach (var (path, _, music) in _halos)
        {
            float glow = Math.Clamp(0.18f + 0.55f * bass + (music ? 0.35f : 0.12f) * hit, 0, 1) * k;
            var c = i++ % 2 == 1 ? a2 : a1;
            foreach (var (wide, share) in new[] { (_gap * (1.4f + 1.2f * bass), 0.2f), (_gap * 0.8f, 0.4f), (Math.Max(2, U(2.5f)), 0.9f) })
            {
                pen.Color = A(c, (int)(glow * share * 255));
                pen.Width = wide;
                g.DrawPath(pen, path);
            }
        }
    }

    /// <summary>Thin rings spreading from the music card on each beat, for 1.4 seconds.</summary>
    void Rings(Graphics g, double now, float k, Color a1, Color a2)
    {
        _rings.RemoveAll(t => now - t >= 1.4);
        using var pen = new Pen(Color.Black, Math.Max(1.2f, U(1.6f)));
        foreach (double t in _rings)
        {
            float e = (float)(now - t), r = _reach * (0.035f + e * 0.69f), a = (1 - e / 1.4f) * 0.55f * k;
            pen.Color = A(a1, (int)(a * 255));
            g.DrawEllipse(pen, _origin.X - r, _origin.Y - r, 2 * r, 2 * r);
            if (e <= 0.12f) continue;
            float r2 = r * 0.82f;
            pen.Color = A(a2, (int)(a * 0.6f * 255));
            g.DrawEllipse(pen, _origin.X - r2, _origin.Y - r2, 2 * r2, 2 * r2);
        }
    }

    /// <summary>A new spark somewhere in the room around the cards; a burst starts along the bottom.</summary>
    void Ember(bool burst)
    {
        float x = 0, y = 0;
        for (int tries = 0; tries < 8; tries++)
        {
            x = (float)_luck.NextDouble() * Size.Width;
            y = burst && Size.Height - _floor > U(6)
                ? _floor + (float)_luck.NextDouble() * (Size.Height - _floor)
                : HeadHeight + (float)_luck.NextDouble() * (Size.Height - HeadHeight);
            if (_air!.IsVisible(x, y)) break;
        }
        _sparks.Add(new Spark
        {
            X = x, Y = y,
            Vx = ((float)_luck.NextDouble() - 0.5f) * 14 * _f,
            Vy = -(28 + (float)_luck.NextDouble() * 60) * (burst ? 1.8f : 1) * _f,
            Max = 2.2f + (float)_luck.NextDouble() * 1.8f,
            R = (0.8f + (float)_luck.NextDouble() * 1.6f) * _f * 0.6f,
            Phase = (float)_luck.NextDouble() * 6.28f,
            Second = _luck.NextDouble() >= 0.6,
        });
        if (_sparks.Count > 300) _sparks.RemoveAt(0);
    }

    /// <summary>Sparks rising through the gaps, more and faster when it gets loud.</summary>
    void Embers(Graphics g, double now, float dt, float level, float hit, float k)
    {
        _sparksDue += dt * (3 + level * 40) * k;
        while (_sparksDue > 1) { _sparksDue--; Ember(false); }
        float speed = 1 + level * 1.5f;
        _sparks.RemoveAll(s => s.Life >= s.Max);
        for (int i = 0; i < _sparks.Count; i++)
        {
            var s = _sparks[i];
            s.Life += dt;
            s.X += (s.Vx + MathF.Sin((float)now * 2 + s.Phase) * 10 * _f) * dt;
            s.Y += s.Vy * dt * speed;
            _sparks[i] = s;
            float fade = MathF.Sin(MathF.PI * Math.Min(1, s.Life / s.Max));
            if (fade < 0.04f) continue;
            int step = Math.Clamp((int)(fade * Steps), 0, Steps - 1);
            float r = s.R * (1 + hit * 0.6f) * 5;
            g.DrawImage(_embers![(s.Second ? Steps : 0) + step], s.X - r, s.Y - r, 2 * r, 2 * r);
        }
    }

    /// <summary>The sound as a glowing wave along the bottom, the low end on the left, with its reflection under it.</summary>
    void Horizon(Graphics g, float[] bands, float hit, float k, Color a1, Color a2)
    {
        float room = Size.Height - _floor;
        if (room < U(8) || bands.Length == 0) return;
        float y0 = Size.Height - room * 0.4f, amp = room * 0.55f * (0.5f + 0.5f * k);
        float x0 = Math.Max(_edge, U(8)), x1 = Size.Width - x0;
        int n = bands.Length * 2;
        var up = new PointF[n + 1];
        var down = new PointF[n + 1];
        for (int i = 0; i <= n; i++)
        {
            float v = MathF.Pow(Math.Clamp(bands[Math.Min(i / 2, bands.Length - 1)], 0, 1), 1.4f) * amp * (0.35f + 0.65f * MathF.Sin(MathF.PI * i / n));
            float x = x0 + (x1 - x0) * i / n;
            up[i] = new PointF(x, y0 - v);
            down[i] = new PointF(x, y0 + v * 0.6f);
        }
        using (var wave = Shape(up))
        using (var fill = new LinearGradientBrush(new RectangleF(0, y0 - amp - 1, Size.Width, amp + 2), A(a1, (int)(0.5f * k * 255)), A(a2, (int)(0.25f * k * 255)), 90f))
            g.FillPath(fill, wave);
        using (var mirror = Shape(down))
        using (var b = new SolidBrush(A(a2, (int)(0.12f * k * 255))))
            g.FillPath(b, mirror);
        using var line = new GraphicsPath();
        line.AddCurve(up, 0.5f);
        using (var wide = new Pen(A(a1, (int)((0.18f + 0.2f * hit) * k * 255)), Math.Max(3, U(7))) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawPath(wide, line);
        using (var thin = new Pen(A(a1, (int)(0.95f * (0.5f + 0.5f * k) * 255)), Math.Max(1.2f, U(1.6f))) { LineJoin = LineJoin.Round })
            g.DrawPath(thin, line);

        GraphicsPath Shape(PointF[] pts)
        {
            var p = new GraphicsPath();
            p.AddCurve(pts, 0.5f);
            p.AddLine(pts[^1], new PointF(x1, y0));
            p.AddLine(new PointF(x1, y0), new PointF(x0, y0));
            p.CloseFigure();
            return p;
        }
    }

    /// <summary>A light running around each card just outside it, one lap a bar, with a tail, brighter on the beat.</summary>
    void Orbit(Graphics g, float hit, float k, Color a1, Color a2)
    {
        const int Pieces = 20;
        const float Tail = 0.16f;
        using var pen = new Pen(Color.Black) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        var piece = new List<PointF>(8);
        for (int i = 0; i < _tracks.Count; i++)
        {
            var track = _tracks[i];
            var c = i % 2 == 1 ? a2 : a1;
            float head = (float)_lap + i * 0.17f;
            for (int s = 0; s < Pieces; s++)
            {
                float w = (s + 1) / (float)Pieces;
                Along(track, head - Tail * (1 - s / (float)Pieces), head - Tail * (1 - (s + 1) / (float)Pieces), piece);
                pen.Color = A(c, (int)(w * w * (0.55f + 0.45f * hit) * k * 255));
                pen.Width = Math.Max(1, U(1)) * (1 + w * (1.5f + 2 * hit));
                g.DrawLines(pen, piece.ToArray());
            }
            var at = At(track, head);
            float r = (2.2f + 3.5f * hit) * 6 * Math.Max(1, U(1));
            g.DrawImage(_heads![i % 2], at.X - r, at.Y - r, 2 * r, 2 * r);
        }
    }

    /// <summary>The point a share <paramref name="u"/> of the way around a track.</summary>
    static PointF At((PointF[] Points, float[] At, float Length) t, float u)
    {
        float d = (u - MathF.Floor(u)) * t.Length;
        int i = Array.BinarySearch(t.At, d);
        if (i < 0) i = ~i;
        i = Math.Clamp(i, 1, t.Points.Length - 1);
        float span = t.At[i] - t.At[i - 1], f = span > 0 ? Math.Clamp((d - t.At[i - 1]) / span, 0, 1) : 0;
        var a = t.Points[i - 1]; var b = t.Points[i];
        return new PointF(a.X + (b.X - a.X) * f, a.Y + (b.Y - a.Y) * f);
    }

    /// <summary>The track from <paramref name="u0"/> to <paramref name="u1"/>, corners included.</summary>
    static void Along((PointF[] Points, float[] At, float Length) t, float u0, float u1, List<PointF> into)
    {
        into.Clear();
        into.Add(At(t, u0));
        float d0 = (u0 - MathF.Floor(u0)) * t.Length, d1 = d0 + (u1 - u0) * t.Length;
        for (int pass = 0; pass < 2; pass++)
        {
            float shift = pass * t.Length;
            for (int i = 0; i < t.Points.Length; i++)
            {
                float d = t.At[i] + shift;
                if (d > d0 && d < d1) into.Add(t.Points[i]);
            }
        }
        into.Add(At(t, u1));
    }

    /// <summary>The soft lights of the sparks and of the orbit's head, drawn again only when the theme or strength changes.</summary>
    void Sprites(Color a1, Color a2, float k)
    {
        if (_embers != null && _spritesFor == (T.Name, k)) return;
        foreach (var b in _embers ?? []) b.Dispose();
        foreach (var b in _heads ?? []) b.Dispose();
        _spritesFor = (T.Name, k);
        _embers = new Bitmap[2 * Steps];
        for (int c = 0; c < 2; c++)
            for (int s = 0; s < Steps; s++)
            {
                float fade = (s + 1) / (float)Steps;
                var colour = c == 0 ? a1 : a2;
                // A bright core a fifth as wide, in a glow five times as wide (positions run from the edge to the centre).
                _embers[c * Steps + s] = Light(32, [A(colour, 0), A(colour, (int)(0.10f * fade * k * 255)), A(colour, (int)(0.9f * fade * 255)), A(colour, (int)(0.9f * fade * 255))], [0, 0.78f, 0.8f, 1]);
            }
        _heads = [Light(64, [A(a1, 0), A(a1, (int)(0.6f * k * 255)), A(Color.White, (int)(0.9f * k * 255))], [0, 0.75f, 1]),
                  Light(64, [A(a2, 0), A(a2, (int)(0.6f * k * 255)), A(Color.White, (int)(0.9f * k * 255))], [0, 0.75f, 1])];

        static Bitmap Light(int size, Color[] colours, float[] at)
        {
            var b = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using var g = Graphics.FromImage(b);
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var path = new GraphicsPath();
            path.AddEllipse(0, 0, size, size);
            using var brush = new PathGradientBrush(path) { CenterPoint = new PointF(size / 2f, size / 2f), InterpolationColors = new ColorBlend { Colors = colours, Positions = at } };
            g.FillPath(brush, path);
            return b;
        }
    }

    void Copy(Region r)
    {
        var mode = _g.CompositingMode;
        var offset = _g.PixelOffsetMode;
        _g.CompositingMode = CompositingMode.SourceCopy;
        _g.PixelOffsetMode = PixelOffsetMode.None;
        _g.InterpolationMode = InterpolationMode.NearestNeighbor;
        var whole = new Rectangle(Point.Empty, Size);
        var state = _g.Save();
        _g.Clip = r;
        _g.DrawImage(_still!, whole, whole, GraphicsUnit.Pixel);
        _g.Restore(state);
        _g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        _g.PixelOffsetMode = offset;
        _g.CompositingMode = mode;
    }
}
