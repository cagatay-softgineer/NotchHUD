using System.Drawing.Drawing2D;

namespace NotchHUD;

/// <summary>
/// The Cockpit moving with the music. Everything is drawn in the room around the cards (the gaps between them and
/// the edges of the screen), never on a card, so no card is drawn again for it and its numbers stay as they are.
/// On each beat the edges of the cards flash and a wave runs across the screen from the music card; the low end
/// lights the screen's edges, and the sound shows as bars along the bottom.
/// </summary>
sealed partial class CockpitView
{
    Region? _air;
    RectangleF _airBox;
    readonly List<(GraphicsPath Path, PointF Centre, bool Music)> _halos = new();
    PointF _origin;
    float _reach, _floor;
    public bool MusicShown { get; private set; }

    /// <summary>The room around the cards, where the music is drawn. Null before the first layout.</summary>
    public Region? Air => _air;

    /// <summary>Cards that stand free, without a frame: a glow around an invisible box would look wrong.</summary>
    bool Bare(Card c) => Style == Look.Cluster && c.Id is "cpu" or "gpu" || c.Id == "hero" && Style is Look.Cluster or Look.Orbit;

    void SetupMusic()
    {
        foreach (var h in _halos) h.Path.Dispose();
        _halos.Clear();
        _air?.Dispose();
        MusicShown = false;
        var all = new Rectangle(Point.Empty, Size);
        _air = new Region(new Rectangle(0, (int)MathF.Ceiling(HeadHeight), Size.Width, Size.Height - (int)MathF.Ceiling(HeadHeight)));
        foreach (var c in _cards)
        {
            // Exactly what a card restores when it is drawn again, so the two never paint over each other.
            _air.Exclude(Rectangle.Intersect(Rectangle.Ceiling(RectangleF.Inflate(c.Outer, 1, 1)), all));
            if (Bare(c) || Style == Look.Editorial) continue;
            var r = c.Outer;
            var p = Style switch
            {
                Look.Terminal => Box(r),
                Look.Hud when T.Name == "Cyberpunk" => Cut(r, 0, U(22)),
                Look.Hud => Box(r),
                Look.Cluster => Round(r, U(16)),
                _ => Round(r, U(Style == Look.Orbit ? 24 : 18)),
            };
            _halos.Add((p, new PointF(r.X + r.Width / 2, r.Y + r.Height / 2), c.Id == "media"));
        }
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) _airBox = _air.GetBounds(g);
        var media = _cards.FirstOrDefault(c => c.Id == "media") ?? _cards.FirstOrDefault(c => c.Id == "hero");
        _origin = media != null ? new PointF(media.Outer.X + media.Outer.Width / 2, media.Outer.Y + media.Outer.Height / 2) : new PointF(Size.Width / 2f, Size.Height / 2f);
        _reach = MathF.Sqrt(Size.Width * (float)Size.Width + Size.Height * (float)Size.Height);
        _floor = _cards.Count > 0 ? _cards.Max(c => c.Outer.Bottom) + 1 : Size.Height;

        static GraphicsPath Box(RectangleF r) { var p = new GraphicsPath(); p.AddRectangle(r); return p; }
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
        if (show)
        {
            Color low = T.Accent, high = T.Name == "Dracula" ? T.Accent2 : Mix(T.Accent, T.Accent2, Math.Clamp(p.High * 1.4f, 0, 1));
            float k = strength;

            // A flash of the whole room on the beat, and the low end breathing at the screen's edges.
            int flash = (int)(p.Kick * 26 * k);
            if (flash > 1) using (var b = new SolidBrush(A(low, flash))) g.FillRectangle(b, _airBox);
            int side = (int)((p.Bass * 60 + p.Kick * 90) * k);
            if (side > 2)
            {
                float reach = Math.Max(_edge * 3, U(60));
                foreach (var (r, angle) in new[] { (new RectangleF(0, 0, reach, Size.Height), 0f), (new RectangleF(Size.Width - reach, 0, reach, Size.Height), 180f), (new RectangleF(0, Size.Height - reach, Size.Width, reach), 270f) })
                {
                    using var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), A(low, side), A(low, 0), angle);
                    g.FillRectangle(b, r);
                }
            }

            // The edges of the cards: a glow that rises with the music, and a wave from the music card on each beat.
            float front = (float)p.SinceBeat * _reach / 0.6f, width = _reach * 0.14f, fade = (float)Math.Exp(-p.SinceBeat / 0.55);
            foreach (var (path, centre, music) in _halos)
            {
                float dx = centre.X - _origin.X, dy = centre.Y - _origin.Y, d = MathF.Sqrt(dx * dx + dy * dy), off = (d - front) / width;
                float wave = MathF.Exp(-off * off) * fade, glow = Math.Clamp(p.Level * 0.25f + wave * 0.85f + (music ? p.Kick * 0.8f : 0), 0, 1) * k;
                if (glow < 0.03f) continue;
                Color c = Mix(low, high, Math.Clamp(d / _reach * 1.6f, 0, 1));
                foreach (var (wide, share) in new[] { (_gap * 2.2f, 0.22f), (_gap * 1.2f, 0.45f), (Math.Max(2, U(3)), 1f) })
                {
                    using var pen = new Pen(A(c, (int)(glow * share * 230)), wide) { LineJoin = LineJoin.Round };
                    g.DrawPath(pen, path);
                }
            }

            // The sound as bars along the bottom, the lowest in the middle.
            float room = Size.Height - _floor;
            if (room >= U(8))
            {
                int n = p.Bands.Length;
                float span = Size.Width * 0.7f, step = span / (2 * n), bar = Math.Max(1, step * 0.62f), x0 = Size.Width / 2f;
                using var brush = new LinearGradientBrush(new RectangleF(0, _floor - 1, Size.Width, room + 2), A(high, (int)(200 * k)), A(low, (int)(120 * k)), 90f);
                for (int i = 0; i < n; i++)
                {
                    float h = Math.Max(1, room * 0.85f * p.Bands[i]);
                    foreach (int side2 in new[] { -1, 1 })
                        g.FillRectangle(brush, x0 + side2 * (i + 0.5f) * step - bar / 2, Size.Height - h, bar, h);
                }
            }
        }
        g.Restore(state);
        return true;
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
