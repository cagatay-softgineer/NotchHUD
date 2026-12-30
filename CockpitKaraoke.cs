using System.Drawing.Drawing2D;

namespace NotchHUD;

/// <summary>Lyrics on the main card, in place of the clock, the word sung now lit up in the theme's colour.</summary>
sealed partial class CockpitView
{
    /// <summary>
    /// Whether the main card sings: a song with lyrics plays and the card is on the screen. In a game or an app the
    /// frame rate goes small above the words; only a benchmark keeps the big numbers. The clock or the frame rate
    /// comes back when the music pauses, and a little after the last line.
    /// </summary>
    public bool Sings(CockpitData d)
    {
        if (d.Benching || !d.Track.Playing || d.Lyrics is not { Lines.Count: > 0 } ly || !_cards.Any(c => c.Id == "hero")) return false;
        return d.Track.PositionAt(NowOf(d)) < ly.EndOf(ly.Lines.Count - 1) + 2;
    }

    /// <summary>One line laid out in big letters: the size, and for every word its row and where it starts.</summary>
    sealed record Sheet(Lyrics Ly, int Line, SizeF Room, float Size, (int Start, int Length, float X, float W, int Row)[] Words, float[] Rows);

    Sheet? _sheet; // the font is not kept: a new layout disposes of it

    /// <summary>The largest letters at which the line fits in two rows, or in three at the smallest; one row when it is not much smaller.</summary>
    Sheet Lay(Lyrics ly, int i, RectangleF area)
    {
        if (_sheet is { } old && old.Ly == ly && old.Line == i && old.Room == area.Size) return old;
        _trail ??= new StringFormat(_line) { FormatFlags = _line.FormatFlags | StringFormatFlags.MeasureTrailingSpaces };
        string text = LyricText(ly, i);
        var words = Lyrics.Words(text);
        float least = 26, size = Math.Max(least, Math.Min(96, area.Height * 0.30f / U(1)));
        Sheet? two = null;
        while (true)
        {
            var f = Strong(size);
            float space = _g.MeasureString(" ", f, PointF.Empty, _trail).Width;
            var placed = new (int, int, float, float, int)[words.Count];
            var rows = new List<float>();
            float x = 0;
            for (int k = 0; k < words.Count; k++)
            {
                float w = _g.MeasureString(text.Substring(words[k].Start, words[k].Length), f, PointF.Empty, _line).Width;
                if (x > 0 && x + w > area.Width) { rows.Add(x - space); x = 0; }
                placed[k] = (words[k].Start, words[k].Length, x, w, rows.Count);
                x += w + space;
            }
            rows.Add(Math.Max(0, x - space));
            bool fits = rows.Count <= 2 && rows.Max() <= area.Width && rows.Count * f.Height <= area.Height * 0.62f;
            var sheet = new Sheet(ly, i, area.Size, size, placed, rows.ToArray());
            if (fits && rows.Count == 1) return _sheet = two != null && size < two.Size * 0.7f ? two : sheet;
            if (fits) two ??= sheet;
            if (size <= least || two != null && size < two.Size * 0.7f) return _sheet = two ?? sheet;
            size = Math.Max(least, size * 0.9f);
        }
    }

    /// <summary>
    /// The lyrics where the clock was: the line sung now big in the middle, the one before and the next small above
    /// and below. The words sung are bright, the one sung now is in the theme's colour, growing in and lit with a
    /// line under it as it goes; the words still to come are dim. Lines whose words have no times of their own are
    /// guessed, the letters going by evenly.
    /// </summary>
    void HeroLyrics(RectangleF area, CockpitData d)
    {
        float chip = SmallFps(area, d);
        if (chip > 0) area = new RectangleF(area.X, area.Y + chip, area.Width, area.Height - chip);
        var ly = d.Lyrics!;
        float pos = d.Track.PositionAt(NowOf(d));
        int i = ly.Index(pos);
        // An inflating word pushes its row wider: the line is laid out with room for that.
        var sheet = Lay(ly, i, Inflate && Lively ? RectangleF.Inflate(area, -area.Width * 0.06f, 0) : area);
        var font = Strong(sheet.Size);
        var small = Strong(Math.Clamp(sheet.Size * 0.36f, 18, 28));
        float k = Lively && i >= 0 ? Ease(Math.Clamp((pos - ly.Lines[i].At) / Change, 0, 1)) : 1;
        float rowH = font.Height, block = sheet.Rows.Length * rowH, aside = small.Height * 1.5f;
        bool around = area.Height >= block + aside * 2;
        float top = area.Y + (area.Height - block) / 2 + (1 - k) * U(40);
        var state = _g.Save();
        _g.SetClip(area, CombineMode.Intersect);
        float cx = area.X + area.Width / 2;
        if (around)
        {
            Mid(i > 0 ? LyricText(ly, i - 1) : "", small, A(T.Label, (int)(255 * k)), top - aside + small.Height * 0.2f - (1 - k) * U(20));
            Mid(LyricText(ly, i + 1), small, A(T.Label, (int)(200 * k)), top + block + aside - small.Height * 0.2f);
        }
        string text = LyricText(ly, i);
        float sung = i < 0 ? float.NaN : ly.Guess(i, pos);
        int alpha = (int)(255 * k);
        if (float.IsNaN(sung))
        {
            // A pause, or before the first line: a note, gently in the theme's colour.
            foreach (var w in sheet.Words) Word(text.Substring(w.Start, w.Length), font, A(T.Accent, alpha), cx - sheet.Rows[w.Row] / 2 + w.X, Base(w.Row));
        }
        else
        {
            int now = Array.FindIndex(sheet.Words, w => sung < w.Start + w.Length);
            // An inflating word grows wider than its place: the words beside it in its row step aside by half each.
            Swell? swell = null;
            if (now >= 0 && Inflate && Lively && text.Substring(sheet.Words[now].Start, sheet.Words[now].Length) is var cur && Apart(cur))
                swell = Swollen(cur, sheet.Words[now].W, Math.Clamp((sung - sheet.Words[now].Start) / sheet.Words[now].Length, 0, 1));
            float shift = swell == null ? 0 : (swell.Wide - sheet.Words[now].W) / 2;
            for (int j = 0; j < sheet.Words.Length; j++)
            {
                var w = sheet.Words[j];
                string s = text.Substring(w.Start, w.Length);
                float x = cx - sheet.Rows[w.Row] / 2 + w.X, bl = Base(w.Row);
                if (swell != null && w.Row == sheet.Words[now].Row) x += j < now ? -shift : j > now ? shift : 0;
                if (j < now || now < 0) Word(s, font, A(T.Ink, alpha), x, bl);
                else if (j > now) Word(s, font, A(T.Ink, alpha * 45 / 100), x, bl);
                else if (swell != null) Puff(s, x, bl, w.W, swell);
                else Current(s, x, bl, w.W, Math.Clamp((sung - w.Start) / w.Length, 0, 1));
            }
        }
        _g.Restore(state);

        // A soft shadow keeps the words readable over a theme's bright pictures.
        void Word(string s, Font f, Color c, float x, float bl)
        {
            if (c.A <= 4) return;
            SayOn(_g, s, f, T.Light ? A(Color.White, c.A / 2) : A(Color.Black, c.A * 3 / 5), x + U(2), bl + U(2));
            SayOn(_g, s, f, c, x, bl);
        }

        float Base(int row) => top + row * rowH + Ascent(font) + (rowH - font.Height) / 2;

        void Mid(string s, Font f, Color c, float baseline)
        {
            if (s.Length == 0 || c.A <= 4) return;
            float w = _g.MeasureString(s, f, PointF.Empty, _line).Width;
            if (w <= area.Width) Word(s, f, c, cx - w / 2, baseline);
            else Raw(s, f, c, area.X, baseline, area.Width);
        }

        // Inflate: a swell runs through the letters as they are sung, each puffing up and wobbling back as it
        // passes; the whole word breathes in with them and out again by its end, so it meets its neighbours at its
        // own size. The letters fill with the theme's colour as the swell reaches them and push the others aside.
        Swell Swollen(string s, float w, float frac)
        {
            var parts = Letters(s);
            int n = parts.Count;
            var edge = new float[n + 1];
            for (int k = 1; k <= n; k++) edge[k] = k == n ? w : _g.MeasureString(s[..parts[k].Start], font, PointF.Empty, _trail).Width;
            float lead = frac * n, whole = 1 + 0.10f * MathF.Sin(MathF.PI * frac);
            var scale = new float[n];
            float wide = 0;
            for (int k = 0; k < n; k++)
            {
                float dk = lead - (k + 0.5f);
                float puff = 0.42f * MathF.Exp(-dk * dk / 0.6f) * Math.Clamp(lead * 2, 0, 1); // nothing swells before the word begins
                if (dk > 0) puff += 0.07f * MathF.Exp(-1.8f * dk) * MathF.Sin(6 * dk); // a little wobble as it settles
                scale[k] = whole * (1 + puff);
                wide += (edge[k + 1] - edge[k]) * scale[k];
            }
            return new Swell(parts, edge, scale, whole, lead, wide);
        }

        void Puff(string s, float x, float bl, float w, Swell sw)
        {
            var (parts, edge, scale, whole, lead) = (sw.Parts, sw.Edge, sw.Scale, sw.Whole, sw.Lead);
            int n = parts.Count;
            float asc = Ascent(font), at = x + w / 2 - sw.Wide / 2, belly = bl - asc * 0.36f;
            for (int k = 0; k < n; k++)
            {
                float lw = edge[k + 1] - edge[k], sk = scale[k], cxk = at + lw * sk / 2;
                at += lw * sk;
                float dk = lead - (k + 0.5f), lit = Math.Clamp(dk + 0.9f, 0, 1), up = (sk / whole - 1) * asc * 0.18f;
                var c = A(Mix(T.Ink, T.Accent, lit), (int)(alpha * (0.45f + 0.55f * lit)));
                var st = _g.Save();
                _g.TranslateTransform(cxk, belly - up);
                _g.ScaleTransform(sk, sk);
                string ch = s.Substring(parts[k].Start, parts[k].Length);
                float lb = bl - belly;
                if (sk > whole * 1.02f)
                {
                    var soft = A(T.Accent, (int)(alpha / 5f * Math.Min(1, (sk / whole - 1) * 4)));
                    foreach (var (gx, gy) in new[] { (-U(2.5f), 0f), (U(2.5f), 0f), (0f, -U(2.5f)), (0f, U(2.5f)) }) SayOn(_g, ch, font, soft, -lw / 2 + gx, lb + gy);
                }
                Word(ch, font, c, -lw / 2, lb);
                _g.Restore(st);
            }
        }

        void Current(string s, float x, float bl, float w, float frac)
        {
            // It grows in as it begins, and settles.
            float grow = Lively ? 1 + 0.12f * (1 - Ease(Math.Clamp(frac * 2.5f, 0, 1))) : 1, mx = x + w / 2, my = bl - Ascent(font) / 2;
            var st = _g.Save();
            _g.TranslateTransform(mx, my);
            _g.ScaleTransform(grow, grow);
            float lx = -w / 2, lb = bl - my, glow = U(2.5f);
            var soft = A(T.Accent, alpha / 6);
            foreach (var (gx, gy) in new[] { (-glow, 0f), (glow, 0f), (0f, -glow), (0f, glow) }) SayOn(_g, s, font, soft, lx + gx, lb + gy);
            Word(s, font, A(T.Accent, alpha), lx, lb);
            // The line under it shows how far the word has been sung.
            using (var b = new SolidBrush(A(T.Accent, alpha)))
            using (var p = Round(new RectangleF(lx, lb + U(8), Math.Max(U(4), w * (Lively ? frac : 1)), U(5)), U(2.5f))) _g.FillPath(b, p);
            _g.Restore(st);
        }
    }

    /// <summary>
    /// The frame rate, small at the upper right above the lyrics, while a game runs or an app draws. Returns the
    /// height it takes, 0 when there is none.
    /// </summary>
    float SmallFps(RectangleF area, CockpitData d)
    {
        float fps = d.InGame ? d.Fps : d.AppFps;
        if (!(fps > 0)) return 0;
        float bl = area.Y + U(30);
        float w = Say("FPS", Strong(15), T.Accent, area.Right, bl, 2);
        float n = Say(Fps(fps), Num(32), T.Ink, area.Right - w - U(8), bl, 2);
        if (d.InGame && d.Median > 0) Say($"{d.Median:0.0} ms", Body(15), T.Label, area.Right - w - n - U(22), bl, 2);
        return U(44);
    }

    /// <summary>An inflating word at one moment: its letters, where they end unswollen, how big each is now, and how wide it all is.</summary>
    sealed record Swell(List<(int Start, int Length)> Parts, float[] Edge, float[] Scale, float Whole, float Lead, float Wide);

    /// <summary>How the word sung now moves: true to inflate, false to grow in with a line under it.</summary>
    public bool Inflate = true;

    /// <summary>The letters of a word as the eye sees them, a pair of surrogates or an accent with its letter as one.</summary>
    static List<(int Start, int Length)> Letters(string s)
    {
        var list = new List<(int, int)>();
        var e = System.Globalization.StringInfo.GetTextElementEnumerator(s);
        while (e.MoveNext()) list.Add((e.ElementIndex, ((string)e.Current).Length));
        return list;
    }

    /// <summary>Whether a word's letters can be drawn one by one: not in scripts whose letters join or stack.</summary>
    static bool Apart(string s)
    {
        foreach (char c in s)
            if (c is >= '\u0590' and <= '\u08FF' or >= '\u0900' and <= '\u0DFF' or >= '\u0E00' and <= '\u0EFF' or >= '\u1000' and <= '\u109F' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFF') return false;
        return s.Length > 0;
    }

    /// <summary>A number that changes with every picture while the main card's lyrics move, and only with the word when they rest.</summary>
    int KaraokeFrame(CockpitData d)
    {
        if (!Sings(d)) return 0;
        var ly = d.Lyrics!;
        float pos = d.Track.PositionAt(NowOf(d));
        int i = ly.Index(pos);
        if (i < 0) return -1;
        float sung = ly.Guess(i, pos);
        int word = float.IsNaN(sung) ? -1 : Lyrics.Words(ly.Lines[i].Text).Count(w => w.Start <= sung);
        if (!Lively) return HashCode.Combine(i, word);
        bool moving = pos - ly.Lines[i].At < Change + 0.05f || !float.IsNaN(sung) && sung < ly.Lines[i].Text.Length;
        return moving ? HashCode.Combine(i, (int)(pos * 500)) : HashCode.Combine(i, word, -2);
    }
}
