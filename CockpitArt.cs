using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace NotchHUD;

/// <summary>The Cockpit's scenery: a backdrop for every theme, the frames of the cards, and what moves.</summary>
sealed partial class CockpitView
{
    // ------------------------------------------------------------ backdrops

    void Backdrop()
    {
        float w = Size.Width, h = Size.Height;
        var all = new RectangleF(0, 0, w, h);
        var rnd = new Random(7);
        void Ground(Color a, Color b, float angle = 90) { using var br = new LinearGradientBrush(RectangleF.Inflate(all, 2, 2), a, b, angle); _g.FillRectangle(br, all); }
        Color top = Mix(T.BodyTop, Color.Black, 0.15f), low = Mix(T.BodyBottom, T.BodyTop, 0.25f);

        switch (T.Name)
        {
            case "Ice": // light through a sheet of ice
                Ground(Color.FromArgb(9, 20, 30), Color.FromArgb(3, 6, 12));
                Glow(w * 0.18f, h * 0.25f, w * 0.42f, T.Accent, 40); Glow(w * 0.95f, h * 0.9f, w * 0.4f, T.Accent2, 26);
                for (int i = 0; i < 26; i++)
                {
                    float cx = (float)rnd.NextDouble() * w, cy = (float)rnd.NextDouble() * h, s = U(120 + rnd.Next(420));
                    var p = Enumerable.Range(0, 3).Select(k => { double a = rnd.NextDouble() * Math.Tau; return new PointF(cx + (float)Math.Cos(a) * s, cy + (float)Math.Sin(a) * s); }).ToArray();
                    using (var b = new LinearGradientBrush(RectangleF.Inflate(Bounds(p), 1, 1), A(T.Accent, 14), A(Color.White, 0), rnd.Next(360))) _g.FillPolygon(b, p);
                    using var pen = new Pen(A(Color.White, 12)); _g.DrawPolygon(pen, p);
                }
                break;
            case "Mint": // long, soft waves
                Ground(Color.FromArgb(8, 26, 24), Color.FromArgb(2, 9, 9));
                Glow(w * 0.8f, h * 0.05f, w * 0.45f, T.Accent2, 34);
                for (int i = 0; i < 6; i++) Wave(h * (0.45f + i * 0.09f), U(90 - i * 6), 0.9f + i * 0.13f, i * 1.3f, A(Mix(T.Accent, T.Accent2, i / 6f), 13), A(T.Accent, 26));
                break;
            case "Violet": // circles drifting outwards
                Ground(Color.FromArgb(24, 15, 42), Color.FromArgb(8, 5, 16), 60);
                Glow(w * 0.1f, h * 0.9f, w * 0.4f, T.Accent2, 40); Glow(w * 0.85f, h * 0.15f, w * 0.45f, T.Accent, 48);
                for (int i = 1; i < 16; i++) { using var p = new Pen(A(T.Accent, Math.Max(3, 26 - i)), U(1.5f)); float q = U(110) * i; _g.DrawEllipse(p, w * 0.85f - q, h * 0.15f - q, q * 2, q * 2); }
                break;
            case "Rose": // petals opening from a corner
                Ground(Color.FromArgb(38, 15, 26), Color.FromArgb(11, 4, 9), 60);
                Glow(w, h, w * 0.55f, T.Accent, 46); Glow(0, 0, w * 0.35f, T.Accent2, 34);
                for (int ring = 0; ring < 3; ring++)
                    for (int i = 0; i < 12; i++)
                    {
                        var s = _g.Save();
                        _g.TranslateTransform(w * 0.98f, h * 0.98f); _g.RotateTransform(180 + i * 12 + ring * 5);
                        float len = h * (0.45f + ring * 0.24f), fat = h * (0.10f + ring * 0.04f);
                        using (var b = new SolidBrush(A(Mix(T.Accent, T.Accent2, ring / 2f), 9))) _g.FillEllipse(b, 0, -fat / 2, len, fat);
                        using (var p = new Pen(A(T.Accent, 18), 1)) _g.DrawEllipse(p, 0, -fat / 2, len, fat);
                        _g.Restore(s);
                    }
                break;
            case "Amber": // night drive: lamps along a road
                Ground(Color.FromArgb(20, 13, 6), Color.FromArgb(6, 4, 2));
                Glow(w * 0.5f, h * 0.35f, w * 0.38f, T.Accent, 40);
                for (int i = 0; i < 46; i++) { float t = (float)rnd.NextDouble(), s = U(10 + rnd.Next(60)); using var b = new SolidBrush(A(i % 4 == 0 ? T.Accent2 : T.Accent, 5 + rnd.Next(12))); _g.FillEllipse(b, t * w, h * 0.62f + (float)rnd.NextDouble() * h * 0.38f, s, s); }
                for (int i = -14; i <= 14; i++) Line(A(T.Accent, 12), w / 2, h * 0.3f, w / 2 + i * w * 0.09f, h, 1);
                break;
            case "White": // a sheet of drawing dots
                Ground(Color.FromArgb(20, 21, 24), Color.FromArgb(9, 10, 12));
                Glow(w * 0.3f, 0, w * 0.5f, T.Accent2, 20);
                using (var b = new SolidBrush(A(Color.White, 15)))
                    for (float y = U(24); y < h; y += U(32)) for (float x = U(24); x < w; x += U(32)) _g.FillEllipse(b, x, y, U(2.4f), U(2.4f));
                break;
            case "Synthwave": Sunset(w, h); break;
            case "Matrix":
                Ground(Color.FromArgb(0, 12, 5), Color.FromArgb(0, 3, 1));
                Glyphs(rnd, w, h);
                Glow(w * 0.5f, h * 0.4f, w * 0.6f, T.Accent2, 24);
                break;
            case "Phosphor": // the curved glass of an old tube
                Ground(Color.FromArgb(18, 10, 0), Color.FromArgb(8, 4, 0));
                Glow(w * 0.5f, h * 0.45f, w * 0.62f, T.Accent2, 44);
                using (var p = new Pen(Color.FromArgb(60, 0, 0, 0), 1)) for (float y = 0; y < h; y += 3) _g.DrawLine(p, 0, y, w, y);
                Vignette(150);
                break;
            case "Stealth": // brushed dark metal
                Ground(Color.FromArgb(17, 17, 19), Color.FromArgb(9, 9, 10));
                using (var p = new Pen(Color.FromArgb(5, 255, 255, 255), 1)) for (float x = -h; x < w; x += U(9)) _g.DrawLine(p, x, h, x + h, 0);
                break;
            case "Cyberpunk": NightCity(rnd, w, h); break;
            case "Aurora": NorthernLights(rnd, w, h, 1); break;
            case "Holo": // foil that breaks the light
                Ground(Color.FromArgb(17, 13, 32), Color.FromArgb(6, 4, 14), 60);
                for (int i = 0; i < 9; i++)
                {
                    var c = new[] { T.Accent, T.Accent3, T.Accent2 }[i % 3];
                    float x = w * (i / 8f) - w * 0.1f, d = w * 0.13f;
                    var p = new PointF[] { new(x, -2), new(x + d, -2), new(x + d - h * 0.5f, h + 2), new(x - h * 0.5f, h + 2) };
                    using var b = new LinearGradientBrush(RectangleF.Inflate(Bounds(p), 1, 1), A(c, 0), A(c, 0), 0f) { InterpolationColors = new ColorBlend { Colors = new[] { A(c, 0), A(c, 24), A(c, 0) }, Positions = new[] { 0f, 0.5f, 1f } } };
                    _g.FillPolygon(b, p);
                }
                Glow(w * 0.2f, h * 0.35f, w * 0.3f, T.Accent2, 26);
                break;
            case "Tactical": Map(w, h); break;
            case "Glass": // coloured light behind frosted panes
                Ground(Color.FromArgb(46, 54, 76), Color.FromArgb(22, 24, 36), 45);
                Glow(w * 0.12f, h * 0.2f, w * 0.36f, Color.FromArgb(90, 150, 255), 100); Glow(w * 0.62f, h * 0.95f, w * 0.4f, Color.FromArgb(190, 110, 235), 84);
                Glow(w * 0.95f, h * 0.15f, w * 0.34f, Color.FromArgb(70, 200, 205), 76); Glow(w * 0.4f, h * 0.45f, w * 0.26f, Color.FromArgb(255, 150, 130), 50);
                break;
            case "Daylight": // morning sky over hills
                Ground(Color.FromArgb(206, 224, 246), Color.FromArgb(246, 247, 250));
                Glow(w * 0.86f, h * 0.10f, w * 0.26f, Color.FromArgb(255, 244, 205), 230);
                for (int i = 0; i < 4; i++) Wave(h * (0.74f + i * 0.075f), U(60 - i * 8), 0.8f + i * 0.3f, i * 2.1f, A(Mix(Color.FromArgb(150, 190, 230), Color.FromArgb(190, 215, 215), i / 3f), 60), Color.Transparent);
                break;
            case "Nebula":
                Ground(Color.FromArgb(13, 7, 27), Color.FromArgb(3, 2, 9), 60);
                Glow(w * 0.22f, h * 0.35f, w * 0.34f, T.Accent, 58); Glow(w * 0.34f, h * 0.62f, w * 0.26f, T.Accent3, 40); Glow(w * 0.85f, h * 0.25f, w * 0.32f, T.Accent2, 34); Glow(w * 0.7f, h * 0.9f, w * 0.3f, T.Accent, 30);
                Stars(rnd, 900, h);
                break;
            case "Inferno": // cracks in cooling lava
                Ground(Color.FromArgb(14, 4, 2), Color.FromArgb(52, 12, 3));
                Glow(w * 0.5f, h * 1.1f, w * 0.7f, T.Accent, 80); Glow(w * 0.1f, h, w * 0.3f, T.Accent2, 50);
                for (int i = 0; i < 22; i++)
                {
                    float x = (float)rnd.NextDouble() * w, y = h + 4;
                    var p = new List<PointF> { new(x, y) };
                    for (int k = 0; k < 9 && y > h * 0.35f; k++) { x += (float)(rnd.NextDouble() - 0.5) * U(170); y -= U(30 + rnd.Next(90)); p.Add(new(x, y)); }
                    using (var wide = new Pen(A(T.Accent2, 20), U(9)) { LineJoin = LineJoin.Round }) _g.DrawLines(wide, p.ToArray());
                    using var thin = new Pen(A(T.Accent3, 44), U(1.6f)); _g.DrawLines(thin, p.ToArray());
                }
                break;
            case "Luxe": // gilt fans, as on a lobby wall of the twenties
                Ground(Color.FromArgb(17, 14, 10), Color.FromArgb(7, 6, 4));
                float fan = U(128);
                using (var p = new Pen(A(T.Accent, 15), U(1.4f)))
                    for (int j = 0; j * fan / 2 < h + fan; j++)
                        for (float x = j % 2 == 0 ? 0 : fan; x < w + fan; x += fan * 2)
                            for (int k = 1; k <= 4; k++) { float q = fan * k / 4; _g.DrawArc(p, x - q, j * fan / 2 - q + fan / 2, q * 2, q * 2, 180, 180); }
                Glow(w * 0.25f, h * 0.2f, w * 0.4f, T.Accent, 26);
                Vignette(120);
                break;
            case "Dracula": // full moon over the hills
                Ground(Color.FromArgb(36, 37, 52), Color.FromArgb(22, 22, 32));
                float moon = U(210), mx = w * 0.80f, my = h * 0.20f;
                Glow(mx, my, moon * 3.4f, T.Accent, 50);
                using (var b = new SolidBrush(Color.FromArgb(76, 248, 248, 242))) _g.FillEllipse(b, mx - moon, my - moon, moon * 2, moon * 2);
                foreach (var (dx, dy, q) in new[] { (-0.4f, -0.2f, 0.24f), (0.3f, 0.35f, 0.17f), (0.1f, -0.5f, 0.12f), (-0.2f, 0.45f, 0.1f) }) { using var b = new SolidBrush(Color.FromArgb(26, 20, 20, 34)); _g.FillEllipse(b, mx + (dx - q) * moon, my + (dy - q) * moon, q * 2 * moon, q * 2 * moon); }
                for (int i = 0; i < 3; i++) Ridge(rnd, h * (0.70f + i * 0.10f), U(150 - i * 30), Mix(Color.FromArgb(32, 33, 46), Color.FromArgb(19, 19, 28), i / 2f));
                break;
            case "Nord": // fjord mountains in winter light
                Ground(Color.FromArgb(50, 58, 74), Color.FromArgb(32, 37, 48));
                Glow(w * 0.3f, h * 0.05f, w * 0.4f, T.Accent, 44);
                for (int i = 0; i < 4; i++) Ridge(rnd, h * (0.55f + i * 0.12f), U(250 - i * 50), Mix(Color.FromArgb(57, 66, 84), Color.FromArgb(33, 38, 50), i / 3f));
                using (var b = new SolidBrush(Color.FromArgb(30, 236, 239, 244))) for (int i = 0; i < 260; i++) { float s = U(1.5f + (float)rnd.NextDouble() * 3); _g.FillEllipse(b, (float)rnd.NextDouble() * w, (float)rnd.NextDouble() * h, s, s); }
                break;
            default:
                Ground(top, low);
                Glow(w * 0.2f, h * 0.2f, w * 0.4f, T.Accent, 30);
                break;
        }
        Grain(rnd);
    }

    static RectangleF Bounds(PointF[] p) => RectangleF.FromLTRB(p.Min(q => q.X), p.Min(q => q.Y), p.Max(q => q.X), p.Max(q => q.Y));

    /// <summary>A soft patch of light.</summary>
    void Glow(float cx, float cy, float r, Color c, int alpha)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(cx - r, cy - r, r * 2, r * 2);
        using var b = new PathGradientBrush(path)
        {
            InterpolationColors = new ColorBlend { Colors = new[] { A(c, 0), A(c, alpha / 6), A(c, alpha / 2), A(c, alpha) }, Positions = new[] { 0f, 0.35f, 0.7f, 1f } },
        };
        _g.FillPath(b, path);
    }

    void Vignette(int alpha)
    {
        float w = Size.Width, h = Size.Height;
        using var path = new GraphicsPath();
        path.AddEllipse(-w * 0.25f, -h * 0.25f, w * 1.5f, h * 1.5f);
        using var b = new PathGradientBrush(path) { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(alpha, 0, 0, 0), Color.FromArgb(alpha / 3, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0, 0, 0, 0) }, Positions = new[] { 0f, 0.3f, 0.55f, 1f } } };
        _g.FillRectangle(b, 0, 0, w, h);
    }

    void Wave(float y, float amp, float freq, float phase, Color fill, Color edge)
    {
        float w = Size.Width;
        var p = new List<PointF>();
        for (float x = -8; x <= w + 8; x += Math.Max(6, U(12))) p.Add(new(x, y + MathF.Sin(x / w * MathF.Tau * freq + phase) * amp + MathF.Sin(x / w * MathF.Tau * freq * 2.3f + phase * 1.7f) * amp * 0.3f));
        using var path = new GraphicsPath();
        path.AddLines(p.ToArray());
        path.AddLine(w + 8, Size.Height + 4, -8, Size.Height + 4);
        using (var b = new SolidBrush(fill)) _g.FillPath(b, path);
        if (edge.A > 0) using (var pen = new Pen(edge, U(1.5f))) _g.DrawLines(pen, p.ToArray());
    }

    void Ridge(Random rnd, float y, float amp, Color c)
    {
        float w = Size.Width;
        var p = new List<PointF> { new(-4, Size.Height + 4) };
        bool up = rnd.Next(2) == 0;
        for (float x = -4; x < w + U(200); x += U(70 + rnd.Next(150))) { p.Add(new(x, y - (up ? 0.45f + (float)rnd.NextDouble() * 0.55f : (float)rnd.NextDouble() * 0.3f) * amp)); up = !up; }
        p.Add(new(w + U(220), Size.Height + 4));
        using var b = new SolidBrush(c);
        _g.FillPolygon(b, p.ToArray());
        using var pen = new Pen(A(Color.White, 12), U(1.5f));
        _g.DrawLines(pen, p.Skip(1).SkipLast(1).ToArray());
    }

    void Stars(Random rnd, int n, float to)
    {
        for (int i = 0; i < n; i++)
        {
            float s = U(1 + (float)Math.Pow(rnd.NextDouble(), 5) * 4), x = (float)rnd.NextDouble() * Size.Width, y = (float)rnd.NextDouble() * to;
            using var b = new SolidBrush(A(rnd.Next(5) == 0 ? T.Accent2 : Color.White, 40 + rnd.Next(150)));
            _g.FillEllipse(b, x, y, s, s);
        }
    }

    void Sunset(float w, float h)
    {
        float line = h * 0.60f;
        using (var sky = new LinearGradientBrush(new RectangleF(0, -2, w, line + 4), Color.FromArgb(14, 5, 34), Color.FromArgb(92, 22, 92), 90f)) _g.FillRectangle(sky, 0, 0, w, line);
        Stars(new Random(3), 260, line * 0.6f);
        float r = h * 0.30f, cx = w / 2, cy = line - r * 0.42f;
        Glow(cx, cy, r * 2.1f, T.Accent, 80);
        var state = _g.Save();
        using (var disc = new GraphicsPath())
        {
            disc.AddEllipse(cx - r, cy - r, r * 2, r * 2);
            // Cut into stripes that get thicker towards the horizon.
            using var region = new Region(disc);
            for (int i = 0; i < 9; i++) region.Exclude(new RectangleF(cx - r, cy - r * 0.05f + i * r * 0.115f, r * 2, U(3 + i * 2.2f)));
            region.Intersect(new RectangleF(0, 0, w, line));
            using var b = new LinearGradientBrush(new RectangleF(cx - r, cy - r - 1, r * 2, r * 2 + 2), T.Accent3, T.Accent, 90f);
            _g.FillRegion(b, region);
        }
        _g.Restore(state);
        using (var floor = new LinearGradientBrush(new RectangleF(0, line - 1, w, h - line + 2), Color.FromArgb(44, 10, 58), Color.FromArgb(12, 3, 24), 90f)) _g.FillRectangle(floor, 0, line, w, h - line);
        for (int i = -26; i <= 26; i++) Line(A(T.Accent, 70), cx + i * w * 0.022f, line, cx + i * w * 0.13f, h, 1.3f);
        for (int i = 0; i < 16; i++) { float t = i / 15f, y = line + (h - line) * t * t; Line(A(T.Accent, 40 + (int)(t * 60)), 0, y, w, y, 1.3f); }
        Line(A(T.Accent2, 200), 0, line, w, line, 2.5f);
    }

    void Glyphs(Random rnd, float w, float h)
    {
        const string Set = "0123456789ABCDEF<>[]{}/\\|=+*:;#$%&ZXKVTY";
        float cell = U(24);
        var f = Body(20);
        for (float x = U(6); x < w; x += cell)
        {
            int len = 6 + rnd.Next(26);
            float y0 = (float)rnd.NextDouble() * h * 1.2f - h * 0.2f;
            for (int k = 0; k < len; k++)
            {
                int a = (int)(56 * MathF.Pow(k / (float)len, 1.6f)) + 4;
                using var b = new SolidBrush(k == len - 1 ? A(T.Ink, 90) : A(T.Accent, a));
                _g.DrawString(Set[rnd.Next(Set.Length)].ToString(), f, b, x, y0 + k * cell, _line);
            }
        }
    }

    void NightCity(Random rnd, float w, float h)
    {
        using (var b = new LinearGradientBrush(new RectangleF(-1, -1, w + 2, h + 2), Color.FromArgb(16, 15, 7), Color.FromArgb(5, 8, 10), 60f)) _g.FillRectangle(b, 0, 0, w, h);
        Glow(w * 0.5f, h * 0.3f, w * 0.4f, T.Accent, 24); Glow(w * 0.95f, h, w * 0.35f, T.Accent2, 36); Glow(0, h * 0.9f, w * 0.25f, T.Hot, 26);
        // Circuit traces: right angles with a chamfer, ending in a pad.
        for (int i = 0; i < 70; i++)
        {
            float x = (float)rnd.NextDouble() * w, y = (float)rnd.NextDouble() * h, a = U(40 + rnd.Next(220)), c = U(14 + rnd.Next(40)), d = U(30 + rnd.Next(140)) * (rnd.Next(2) * 2 - 1);
            var col = A(i % 3 == 0 ? T.Accent2 : T.Accent, 18);
            using var p = new Pen(col, U(1.5f));
            _g.DrawLines(p, new PointF[] { new(x, y), new(x + a, y), new(x + a + c, y + c * Math.Sign(d)), new(x + a + c, y + c * Math.Sign(d) + d) });
            using var b = new SolidBrush(col);
            _g.FillRectangle(b, x - U(3), y - U(3), U(6), U(6));
        }
        // Hazard tape along the bottom edge.
        float tape = U(12), step = U(34);
        using var yellow = new SolidBrush(A(T.Accent, 150));
        for (float x = -step; x < w + step; x += step) _g.FillPolygon(yellow, new PointF[] { new(x + tape, h - tape), new(x + tape + step / 2, h - tape), new(x + step / 2, h), new(x, h) });
    }

    void NorthernLights(Random rnd, float w, float h, float strength)
    {
        using (var b = new LinearGradientBrush(new RectangleF(-1, -1, w + 2, h + 2), Color.FromArgb(5, 11, 26), Color.FromArgb(6, 18, 28), 90f)) _g.FillRectangle(b, 0, 0, w, h);
        Stars(rnd, 420, h * 0.75f);
        // Curtains: thin upright strips along a slow curve, fading upwards.
        foreach (var (y0, c, ph, tall) in new[] { (0.42f, T.Accent, 0.3f, 0.40f), (0.34f, T.Accent3, 2.2f, 0.32f), (0.52f, T.Accent2, 4.1f, 0.44f) })
        {
            float step = Math.Max(4, U(9));
            for (float x = 0; x < w; x += step)
            {
                float t = x / w, y = h * (y0 + 0.08f * MathF.Sin(t * 7 + ph) + 0.04f * MathF.Sin(t * 17 + ph * 2)), len = h * tall * (0.55f + 0.45f * MathF.Sin(t * 23 + ph * 3) * MathF.Sin(t * 5 + ph));
                int a = (int)(46 * strength * (0.5f + 0.5f * MathF.Sin(t * 9 + ph * 1.4f)));
                if (len < 4 || a < 2) continue;
                var r = new RectangleF(x, y - len, step + 1, len + h * 0.05f);
                using var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), A(c, 0), A(c, a), 90f) { InterpolationColors = new ColorBlend { Colors = new[] { A(c, 0), A(c, a / 2), A(c, a), A(c, 0) }, Positions = new[] { 0f, 0.55f, 0.86f, 1f } } };
                _g.FillRectangle(b, r);
            }
        }
        Ridge(new Random(5), h * 0.93f, U(150), Color.FromArgb(4, 9, 16));
    }

    /// <summary>A field map: grid, height lines and crosses.</summary>
    void Map(float w, float h)
    {
        using (var b = new LinearGradientBrush(new RectangleF(-1, -1, w + 2, h + 2), Color.FromArgb(17, 22, 12), Color.FromArgb(8, 11, 6), 90f)) _g.FillRectangle(b, 0, 0, w, h);
        using (var fine = new Pen(A(T.Accent, 9), 1)) { for (float x = 0; x < w; x += U(32)) _g.DrawLine(fine, x, 0, x, h); for (float y = 0; y < h; y += U(32)) _g.DrawLine(fine, 0, y, w, y); }
        foreach (var (cx, cy, seed) in new[] { (0.16f, 0.72f, 1f), (0.80f, 0.34f, 2.4f), (0.52f, 0.98f, 4f) })
            for (int i = 1; i < 12; i++)
            {
                var p = new PointF[72];
                for (int k = 0; k < p.Length; k++)
                {
                    float a = k * MathF.Tau / p.Length, q = U(58) * i * (1 + 0.16f * MathF.Sin(a * 3 + seed) + 0.09f * MathF.Sin(a * 5 + seed * 2 + i * 0.25f));
                    p[k] = new(cx * w + MathF.Cos(a) * q * 1.35f, cy * h + MathF.Sin(a) * q);
                }
                using var pen = new Pen(A(T.Accent, i % 4 == 0 ? 34 : 17), U(i % 4 == 0 ? 1.6f : 1));
                _g.DrawClosedCurve(pen, p);
            }
        for (float x = U(128); x < w; x += U(256)) for (float y = U(128); y < h; y += U(256)) { Line(A(T.Accent, 50), x - U(7), y, x + U(7), y); Line(A(T.Accent, 50), x, y - U(7), x, y + U(7)); }
    }

    /// <summary>A trace of noise, which keeps dark gradients from showing steps.</summary>
    void Grain(Random rnd)
    {
        using var tile = new Bitmap(128, 128, PixelFormat.Format32bppArgb);
        int most = T.Texture == Texture.Grain ? 12 : 6;
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++) { int v = rnd.Next(2) * 255; tile.SetPixel(x, y, Color.FromArgb(rnd.Next(most), v, v, v)); }
        using var b = new TextureBrush(tile);
        _g.FillRectangle(b, 0, 0, Size.Width, Size.Height);
    }

    // ------------------------------------------------------------ frames

    void Frame(Card c)
    {
        var r = c.Outer;
        r.Width -= 1; r.Height -= 1;
        bool hero = c.Id == "hero";
        string title = TitleOf(c.Id);
        if (Style == Look.Cluster && c.Id is "cpu" or "gpu" || hero && Style is Look.Cluster or Look.Orbit)
        {
            // Dials and rings stand free, on a pool of shade that keeps them readable.
            if (Style == Look.Orbit || T.Name == "Synthwave") Glow(r.X + r.Width / 2, r.Y + r.Height * 0.46f, Math.Min(r.Width, r.Height) * 0.75f, Mix(T.BodyBottom, Color.Black, 0.4f), 150);
            return;
        }
        switch (Style)
        {
            case Look.Terminal:
            {
                using (var b = new SolidBrush(A(Mix(T.BodyBottom, Color.Black, 0.4f), 190))) _g.FillRectangle(b, r);
                float y = r.Y + U(10);
                using var pen = new Pen(A(T.Accent2, 190), Math.Max(1, U(1.5f)));
                float tx = r.X + U(14), tw = title.Length > 0 ? Wide(title.ToLowerInvariant(), Strong(17)) + U(20) : 0;
                _g.DrawLines(pen, new PointF[] { new(tx, y), new(r.X + 1, y), new(r.X + 1, r.Bottom - 1), new(r.Right - 1, r.Bottom - 1), new(r.Right - 1, y), new(tx + tw, y) });
                if (title.Length > 0) Say(title.ToLowerInvariant(), Strong(17), T.Accent, tx + U(10), y + U(6));
                break;
            }
            case Look.Hud when T.Name == "Cyberpunk":
            {
                using var p = Cut(r, 0, U(22));
                using (var b = new SolidBrush(Color.FromArgb(hero ? 110 : 178, 8, 9, 7))) _g.FillPath(b, p);
                using (var pen = new Pen(A(hero ? T.Accent2 : T.Accent, 90), Math.Max(1, U(1.5f)))) _g.DrawPath(pen, p);
                if (hero)
                {
                    using var fat = new Pen(T.Accent2, U(4)); float k = U(54);
                    _g.DrawLines(fat, new PointF[] { new(r.X, r.Y + k), new(r.X, r.Y), new(r.X + k, r.Y) });
                    _g.DrawLines(fat, new PointF[] { new(r.Right, r.Bottom - k), new(r.Right, r.Bottom), new(r.Right - k, r.Bottom) });
                    break;
                }
                float w = Wide(title.ToUpperInvariant(), Strong(17)) + U(34);
                using (var tag = new GraphicsPath())
                {
                    tag.AddPolygon(new PointF[] { new(r.X, r.Y), new(r.X + w, r.Y), new(r.X + w - U(16), r.Y + U(28)), new(r.X, r.Y + U(28)) });
                    using var b = new SolidBrush(T.Accent); _g.FillPath(b, tag);
                }
                Say(title.ToUpperInvariant(), Strong(17), T.OnAccent, r.X + U(12), r.Y + U(20));
                break;
            }
            case Look.Hud:
            {
                using (var b = new SolidBrush(A(Mix(T.BodyBottom, Color.Black, 0.2f), hero ? 90 : 175))) _g.FillRectangle(b, r);
                bool plain = T.Name == "Stealth";
                using (var thin = new Pen(plain ? Rule(26) : A(T.Accent, 44), 1)) _g.DrawRectangle(thin, r.X, r.Y, r.Width, r.Height);
                if (!plain)
                {
                    using var pen = new Pen(T.Accent, U(2.5f)); float k = U(hero ? 44 : 18);
                    foreach (var (x, y, dx, dy) in new[] { (r.X, r.Y, 1, 1), (r.Right, r.Y, -1, 1), (r.X, r.Bottom, 1, -1), (r.Right, r.Bottom, -1, -1) })
                        _g.DrawLines(pen, new PointF[] { new(x + dx * k, y), new(x, y), new(x, y + dy * k) });
                }
                if (hero)
                {
                    // A reticle behind the number.
                    float cx = r.X + r.Width / 2, cy = r.Y + r.Height * 0.42f, q = r.Height * 0.36f;
                    using var ring = new Pen(plain ? Rule(16) : A(T.Accent, 34), U(1.5f));
                    foreach (float k in new[] { 1f, 0.8f }) for (int i = 0; i < 4; i++) _g.DrawArc(ring, cx - q * k, cy - q * k, q * 2 * k, q * 2 * k, i * 90 + 14, 62);
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }) _g.DrawLine(ring, cx + dx * q * 0.9f, cy + dy * q * 0.9f, cx + dx * q * 1.12f, cy + dy * q * 1.12f);
                    break;
                }
                float ty = r.Y + U(28);
                if (!plain) { Fill(T.Accent, new RectangleF(r.X + U(18), ty - U(13), U(4), U(15))); }
                float end = Say(title.ToUpperInvariant(), Strong(16), plain ? T.Label : T.Accent, r.X + U(plain ? 18 : 30), ty);
                Line(plain ? Rule(20) : A(T.Accent, 40), r.X + U(plain ? 32 : 44) + end, ty - U(5), r.Right - U(18), ty - U(5));
                break;
            }
            case Look.Editorial:
                if (hero) break;
                Line(T.Name == "Luxe" ? T.Accent : A(T.Ink, 150), r.X, r.Y, r.Right, r.Y, T.Name == "Luxe" ? 1.2f : 2);
                if (T.Name == "Luxe") Line(A(T.Accent, 90), r.X, r.Y + U(5), r.Right, r.Y + U(5));
                Say(title, T.Name == "Luxe" ? F(T.TitleFont, 20, FontStyle.Italic) : Strong(18), T.Name == "Luxe" ? T.Accent : T.Ink, r.X, r.Y + U(28));
                break;
            case Look.Cluster:
            {
                using var p = Round(r, U(16));
                using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), A(Mix(T.BodyTop, Color.Black, 0.35f), 222), A(Color.Black, 214), 90f)) _g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(120, 0, 0, 0), U(3))) _g.DrawPath(pen, p);
                using (var inner = Round(RectangleF.Inflate(r, -U(2), -U(2)), U(14))) using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), A(T.Accent, 90), A(T.Accent2, 30), 90f)) using (var pen = new Pen(b, Math.Max(1, U(1.3f)))) _g.DrawPath(pen, inner);
                Dot(T.Accent, r.X + U(20), r.Y + U(26), 7);
                Say(title.ToUpperInvariant(), Strong(15), T.Label, r.X + U(38), r.Y + U(31));
                break;
            }
            default:
            {
                float rad = U(Style == Look.Orbit ? 24 : 18);
                using var p = Round(r, rad);
                Color pane = T.Name switch { "Glass" => Color.FromArgb(44, 255, 255, 255), "Dracula" => Color.FromArgb(198, 40, 42, 54), _ => A(Mix(T.BodyTop, T.BodyBottom, 0.45f), Style == Look.Orbit ? 168 : 186) };
                using (var b = new SolidBrush(pane)) _g.FillPath(b, p);
                if (T.Name != "Dracula")
                {
                    // Light falling on the upper edge.
                    var state = _g.Save();
                    _g.SetClip(p);
                    using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, U(90) + 2), Color.FromArgb(T.Name == "Glass" ? 44 : 18, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f)) _g.FillRectangle(b, r.X, r.Y, r.Width, U(90));
                    _g.Restore(state);
                }
                Color e1 = Style == Look.Orbit ? A(T.Accent, 120) : T.Name == "Dracula" ? A(T.Faint, 90) : A(Mix(T.Accent, Color.White, 0.3f), 70), e2 = T.Name == "Dracula" ? A(T.Faint, 90) : A(T.Accent2, 26);
                using (var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), e1, e2, T.Edge == Edge.Shimmer ? 20f : 90f))
                {
                    if (T.Edge == Edge.Shimmer) b.InterpolationColors = new ColorBlend { Colors = new[] { A(T.Accent, 170), A(T.Accent3, 170), A(T.Accent2, 170), A(T.Accent, 170) }, Positions = new[] { 0f, 0.33f, 0.66f, 1f } };
                    using var pen = new Pen(b, Math.Max(1, U(1.4f)));
                    _g.DrawPath(pen, p);
                }
                if (!hero) Say(title, Strong(18), T.Name == "Dracula" ? T.Accent2 : T.Accent, r.X + U(20), r.Y + U(32));
                break;
            }
        }
    }

    void HeadStill()
    {
        float h = HeadHeight, w = Size.Width;
        if (Style == Look.Editorial) Line(T.Name == "Luxe" ? T.Accent : A(T.Ink, 60), U(56), h - U(14), w - U(56), h - U(14), 1);
        else if (Style == Look.Hud && T.Name == "Cyberpunk") Fill(A(T.Accent, 90), new RectangleF(U(26), h - U(8), w * 0.12f, U(3)));
    }

    // ------------------------------------------------------------ motion

    /// <summary>Living themes move a little behind the main display. Everything is worked out from the time, so nothing piles up.</summary>
    void Motion(RectangleF r, float t)
    {
        if (t <= 0) return;
        static float Hash(int n) { float s = MathF.Sin(n * 127.1f) * 43758.547f; return s - MathF.Floor(s); }
        switch (T.Texture)
        {
            case Texture.Stars:
                for (int i = 0; i < 46; i++)
                {
                    float a = 0.5f + 0.5f * MathF.Sin(t * (0.6f + Hash(i + 50) * 1.6f) + i), s = U(2 + Hash(i + 90) * 3);
                    using var b = new SolidBrush(A(i % 4 == 0 ? T.Accent2 : Color.White, (int)(a * a * 220)));
                    _g.FillEllipse(b, r.X + Hash(i) * r.Width, r.Y + Hash(i + 20) * r.Height, s, s);
                }
                break;
            case Texture.Embers:
                for (int i = 0; i < 40; i++)
                {
                    float life = (t * (0.05f + Hash(i + 9) * 0.10f) + Hash(i)) % 1f, s = U(2 + Hash(i + 3) * 4) * (1 - life * 0.6f);
                    float x = r.X + Hash(i + 31) * r.Width + MathF.Sin(t * 0.9f + i) * U(16), y = r.Bottom - life * r.Height;
                    using var b = new SolidBrush(A(Mix(T.Accent3, T.Accent2, life), (int)(200 * MathF.Sin(life * MathF.PI))));
                    _g.FillEllipse(b, x, y, s, s);
                }
                break;
            case Texture.Aurora:
                for (int k = 0; k < 2; k++)
                {
                    // The light has to end inside the card, or its edge would show.
                    float q = Math.Min(r.Width, r.Height) * 0.36f, x = r.X + r.Width / 2 + (r.Width / 2 - q) * MathF.Sin(t * 0.13f + k * 2.4f);
                    Glow(x, r.Y + r.Height / 2 + (r.Height / 2 - q) * MathF.Sin(t * 0.09f + k * 3.6f), q, k == 0 ? T.Accent : T.Accent2, 30);
                }
                break;
            case Texture.Horizon:
                for (int i = 0; i < 26; i++)
                {
                    float a = 0.5f + 0.5f * MathF.Sin(t * (0.8f + Hash(i) * 1.5f) + i * 2);
                    using var b = new SolidBrush(A(i % 3 == 0 ? T.Accent2 : Color.White, (int)(a * a * 170)));
                    float s = U(2 + Hash(i + 5) * 2.5f);
                    _g.FillEllipse(b, r.X + Hash(i + 11) * r.Width, r.Y + Hash(i + 60) * r.Height * 0.8f, s, s);
                }
                break;
            case Texture.Scanlines:
            {
                float y = r.Y + (t * 0.11f % 1f) * (r.Height * 1.3f) - r.Height * 0.15f, band = r.Height * 0.12f;
                using var b = new LinearGradientBrush(new RectangleF(r.X, y - 1, r.Width, band + 2), A(T.Accent, 0), A(T.Accent, 26), 90f);
                _g.FillRectangle(b, RectangleF.Intersect(new RectangleF(r.X + 2, y, r.Width - 4, band), RectangleF.Inflate(r, -2, -U(12))));
                break;
            }
            default:
                if (T.Edge != Edge.Shimmer) break;
                float half = Math.Min(r.Width, r.Height) * 0.42f;
                Glow(r.X + r.Width / 2 + (r.Width / 2 - half) * MathF.Sin(t * 0.2f), r.Y + r.Height / 2, half, Mix(T.Accent2, T.Accent, 0.5f + 0.5f * MathF.Sin(t * 0.3f)), 34);
                break;
        }
    }
}
