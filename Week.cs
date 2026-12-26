using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace NotchHUD;

/// <summary>One week of play, worked out from the history.</summary>
sealed class Week
{
    public DateTime Monday;
    public float Hours, HoursBefore;
    public float[] Days = new float[7];                 // hours from Monday to Sunday
    public List<(string Game, float Hours, float Fps, float Before)> Games = new(); // Before: FPS in the weeks before, 0 when new
    public SessionRecord? Best, Roughest;
    public float CpuPeak, GpuPeak, CpuPeakBefore, GpuPeakBefore; // the usual peak of a session
    public float StuttersPerHour, StuttersPerHourBefore;
    public int Sessions, Longest;                       // seconds of the longest session
    public string LongestGame = "";

    public static DateTime MondayOf(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    public static Week Of(DateTime day, List<SessionRecord> all)
    {
        var w = new Week { Monday = MondayOf(day) };
        var play = all.Where(r => r.Kind == "session" && r.Seconds >= 60).ToList();
        var now = play.Where(r => r.Start >= w.Monday && r.Start < w.Monday.AddDays(7)).ToList();
        var before = play.Where(r => r.Start >= w.Monday.AddDays(-7) && r.Start < w.Monday).ToList();
        w.Sessions = now.Count;
        w.Hours = now.Sum(r => r.Seconds) / 3600f;
        w.HoursBefore = before.Sum(r => r.Seconds) / 3600f;
        foreach (var r in now)
        {
            // A session over midnight counts for both days.
            float left = r.Seconds;
            for (var at = r.Start; left > 0;)
            {
                float today = (float)Math.Min(left, (at.Date.AddDays(1) - at).TotalSeconds);
                int i = (int)(at.Date - w.Monday).TotalDays;
                if (i is >= 0 and < 7) w.Days[i] += today / 3600f;
                left -= Math.Max(1, today);
                at = at.Date.AddDays(1);
            }
        }
        foreach (var g in now.GroupBy(r => r.Game).OrderByDescending(g => g.Sum(r => r.Seconds)))
        {
            var old = play.Where(r => r.Game == g.Key && r.Start < w.Monday && r.Start >= w.Monday.AddDays(-60) && r.Avg > 0 && r.Seconds >= 300).ToList();
            w.Games.Add((g.Key, g.Sum(r => r.Seconds) / 3600f, Mean(g), old.Count >= 2 ? Mean(old) : 0));
        }
        var fair = now.Where(r => r.Seconds >= 600 && r.Avg > 0).ToList();
        w.Best = fair.MaxBy(r => r.Smoothness);
        w.Roughest = fair.Count > 1 ? fair.MinBy(r => r.Smoothness) : null;
        if (now.MaxBy(r => r.Seconds) is { } longest) (w.Longest, w.LongestGame) = (longest.Seconds, longest.Game);
        (w.CpuPeak, w.GpuPeak) = (Middle(now, r => r.MaxCpuTemp), Middle(now, r => r.MaxGpuTemp));
        (w.CpuPeakBefore, w.GpuPeakBefore) = (Middle(before, r => r.MaxCpuTemp), Middle(before, r => r.MaxGpuTemp));
        w.StuttersPerHour = w.Hours > 0 ? now.Sum(r => r.Stutters) / w.Hours : 0;
        w.StuttersPerHourBefore = w.HoursBefore >= 1 ? before.Sum(r => r.Stutters) / w.HoursBefore : -1;
        return w;

        // Every hour counts the same, so a short visit to a menu does not move it.
        static float Mean(IEnumerable<SessionRecord> r) { float s = 0, t = 0; foreach (var x in r) { s += x.Avg * x.Seconds; t += x.Seconds; } return t > 0 ? s / t : 0; }
        static float Middle(List<SessionRecord> l, Func<SessionRecord, float> pick) { var v = l.Select(pick).Where(x => x > 0).Order().ToList(); return v.Count == 0 ? 0 : v[v.Count / 2]; }
    }

    /// <summary>The week in a sentence, for the pop-up.</summary>
    public string Line => $"{Hours:0.#} hours in {Games.Count} game{(Games.Count == 1 ? "" : "s")}, mostly {(Games.Count > 0 ? Games[0].Game : "nothing")}";

    // ------------------------------------------------------------ the picture

    public const int Width = 1200, Height = 1500;

    /// <summary>The week as a picture in the colours of a theme. It names games and numbers, nothing about the person.</summary>
    public Bitmap Draw(string theme)
    {
        var t = Theme.Get(theme);
        var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;
        using (var back = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), t.BodyTop, t.BodyBottom, 90f)) g.FillRectangle(back, 0, 0, Width, Height);
        using (var glow = new GraphicsPath())
        {
            glow.AddEllipse(560, -520, 1000, 1000);
            using var b = new PathGradientBrush(glow) { CenterColor = Color.FromArgb(t.Light ? 60 : 78, t.Accent), SurroundColors = new[] { Color.FromArgb(0, t.Accent) } };
            g.FillPath(b, glow);
        }
        using var p = new Pencil(g, t);
        const float X = 80, W = Width - 160;
        var culture = L.Dates;
        p.Say("MY WEEK IN GAMES", p.Strong(24), t.Accent, X, 104);
        p.Say($"{Monday.ToString("d MMMM", culture)} – {Monday.AddDays(6).ToString("d MMMM yyyy", culture)}", p.Body(26), t.Soft, X, 146);
        if (Sessions == 0) { p.Say("No games this week", p.Title(54), t.Ink, X, 300); Foot(); return bmp; }

        float w = p.Say($"{Hours:0.0}", p.Number(190), t.Ink, X - 6, 330);
        p.Say("hours", p.Title(44), t.Accent, X + w + 14, 330);
        string versus = HoursBefore < 0.1f ? "" : $"{(Hours >= HoursBefore ? "+" : "−")}{Math.Abs(Hours - HoursBefore):0.0} h against the week before";
        p.Say($"{Sessions} session{(Sessions == 1 ? "" : "s")}" + (versus.Length > 0 ? " · " + versus : ""), p.Body(24), t.Soft, X, 382);

        // The days.
        float top = Math.Max(1, Days.Max()), dx = W / 7;
        for (int i = 0; i < 7; i++)
        {
            float h = Days[i] / top * 190, x = X + i * dx + 8;
            p.Fill(Color.FromArgb(20, t.Ink), new RectangleF(x, 440, dx - 16, 190), 10 * t.Round);
            if (h >= 2) p.Fill(Days[i] == top ? t.Accent : Color.FromArgb(150, t.Accent), new RectangleF(x, 630 - h, dx - 16, h), 10 * t.Round);
            if (Days[i] >= 0.1f) p.Say($"{Days[i]:0.0}", p.Number(22), h > 40 ? t.OnAccent : t.Ink, x + (dx - 16) / 2, h > 40 ? 630 - h + 30 : 630 - h - 10, 1);
            p.Say(Monday.AddDays(i).ToString("ddd", culture), p.Body(20), t.Label, x + (dx - 16) / 2, 660, 1);
        }

        float y = 740;
        p.Say("MOST PLAYED", p.Strong(20), t.Label, X, y);
        p.Say("AVERAGE FPS", p.Strong(20), t.Label, X + W, y, 2);
        y += 20;
        foreach (var (game, hours, fps, old) in Games.Take(5))
        {
            y += 54;
            p.Fill(Color.FromArgb(18, t.Ink), new RectangleF(X, y - 4, W, 6), 3);
            p.Fill(t.Accent, new RectangleF(X, y - 4, Math.Max(6, W * hours / Games[0].Hours), 6), 3);
            float change = old > 0 && fps > 0 ? (fps / old - 1) * 100 : 0;
            float right = X + W - p.Say(fps > 0 ? $"{fps:0}" : "–", p.Number(30), t.Ink, X + W, y - 14, 2) - 16;
            if (Math.Abs(change) >= 5) right -= p.Say($"{(change > 0 ? "+" : "−")}{Math.Abs(change):0}%", p.Strong(20), change > 0 ? t.Good : t.Warn, right, y - 15, 2) + 16;
            right -= p.Say($"{hours:0.0} h", p.Body(24), t.Soft, right - 20, y - 14, 2) + 40;
            p.Say(game, p.Title(28), t.Ink, X, y - 14, 0, right - X);
        }

        y = 1140;
        float half = (W - 24) / 2;
        Card(X, "SMOOTHEST SESSION", Best);
        Card(X + half + 24, Roughest != null ? "ROUGHEST SESSION" : "LONGEST SESSION", Roughest);

        y = 1372;
        Stat(0, "GRAPHICS CARD", GpuPeak, GpuPeakBefore, "°", 3);
        Stat(1, "PROCESSOR", CpuPeak, CpuPeakBefore, "°", 3);
        Stat(2, "STUTTERS AN HOUR", StuttersPerHour, StuttersPerHourBefore, "", Math.Max(5, StuttersPerHour * 0.2f));
        Stat(3, "LONGEST SESSION", Longest / 3600f, -1, " h", 0);
        Foot();
        return bmp;

        void Card(float x, string title, SessionRecord? r)
        {
            p.Fill(Color.FromArgb(t.Light ? 26 : 16, t.Ink), new RectangleF(x, y, half, 176), 18 * t.Round);
            p.Say(title, p.Strong(18), t.Label, x + 26, y + 40);
            string name = r?.Game ?? LongestGame;
            p.Say(name, p.Title(27), t.Ink, x + 26, y + 84, 0, half - 52);
            p.Say(r != null ? $"{r.Avg:0} FPS · 1% low {r.Low1:0}" : L.Span(Longest), p.Body(22), t.Soft, x + 26, y + 118, 0, half - 52);
            if (r != null) p.Say($"{Advisor.Quality(r.Smoothness)} · {r.Smoothness} of 100", p.Strong(20), r.Smoothness >= 80 ? t.Good : r.Smoothness >= 55 ? t.Warn : t.Hot, x + 26, y + 150, 0, half - 52);
        }
        void Stat(int i, string label, float v, float before, string unit, float least)
        {
            float x = X + i * W / 4;
            p.Say(label, p.Strong(16), t.Label, x, y, 0, W / 4 - 12);
            float used = p.Say(v <= 0 && unit == "°" ? "–" : unit == " h" ? $"{v:0.0} h" : $"{v:0}{unit}", p.Number(36), t.Ink, x, y + 42);
            float d = v - before;
            if (before > 0 && v > 0 && Math.Abs(d) >= least) p.Say($"{(d > 0 ? "+" : "−")}{Math.Abs(d):0}{unit}", p.Strong(20), d > 0 ? t.Warn : t.Good, x + used + 12, y + 41);
        }
        void Foot() => p.Say("NotchHUD", p.Strong(20), t.Label, X + W, Height - 40, 2);
    }
}

/// <summary>Text and boxes in a theme's fonts and colours, for pictures.</summary>
sealed class Pencil : IDisposable
{
    readonly Graphics _g;
    readonly ThemeSpec _t;
    readonly Dictionary<(string, float, FontStyle), Font> _fonts = new();
    readonly StringFormat _line;

    public Pencil(Graphics g, ThemeSpec t)
    {
        (_g, _t) = (g, t);
        _line = (StringFormat)StringFormat.GenericTypographic.Clone();
        _line.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
    }

    Font Get(string family, float px, FontStyle style = FontStyle.Regular) =>
        _fonts.TryGetValue((family, px, style), out var f) ? f : _fonts[(family, px, style)] = new Font(Theme.Font(family, "Segoe UI"), px, style, GraphicsUnit.Pixel);

    public Font Number(float px) => Get(_t.NumBold, px * _t.NumScale);
    public Font Title(float px) => Get(_t.TitleFont, px);
    public Font Body(float px) => Get(_t.TextFont.Contains("Mono") ? _t.TextFont : "Segoe UI", px);
    public Font Strong(float px) => Get(_t.TextFont.Contains("Mono") ? _t.TitleFont : "Segoe UI Semibold", px);

    public float Wide(string text, Font f) => _g.MeasureString(L.T(text), f, PointF.Empty, _line).Width;

    /// <summary>Text on a baseline. Align: 0 from x, 1 centred, 2 ending at x. Returns its width.</summary>
    public float Say(string text, Font f, Color c, float x, float baseline, int align = 0, float max = float.MaxValue)
    {
        text = L.T(text);
        float w = _g.MeasureString(text, f, PointF.Empty, _line).Width;
        for (int keep = text.Length - 1; w > max && keep > 0; keep--) { text = text[..keep].TrimEnd('…', ' ') + "…"; w = _g.MeasureString(text, f, PointF.Empty, _line).Width; }
        float ascent = f.Size * f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style);
        using var b = new SolidBrush(c);
        _g.DrawString(text, f, b, x - (align == 1 ? w / 2 : align == 2 ? w : 0), baseline - ascent, _line);
        return w;
    }

    public void Fill(Color c, RectangleF r, float round)
    {
        using var b = new SolidBrush(c);
        round = Math.Min(round, Math.Min(r.Width, r.Height) / 2);
        if (round < 1) { _g.FillRectangle(b, r); return; }
        using var p = new GraphicsPath();
        float d = round * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        _g.FillPath(b, p);
    }

    public void Dispose() { foreach (var f in _fonts.Values) f.Dispose(); _line.Dispose(); }
}

/// <summary>The weekly report: the picture, the weeks before, and saving or copying it.</summary>
sealed class WeekForm : Form
{
    readonly List<SessionRecord> _all;
    readonly PictureBox _picture;
    readonly Button _back, _next, _save, _copy;
    readonly ComboBox _theme;
    DateTime _day;

    public WeekForm(List<SessionRecord> all, DateTime day, string theme)
    {
        _all = all;
        _day = Week.MondayOf(day);
        Dark.Apply(this, "Weekly report", new Size(720, 960));
        MinimumSize = new Size(560, 640);
        var bar = new Panel { Dock = DockStyle.Top, Height = 50 };
        Button Push(string text, int x, int w, Action click)
        {
            var b = new Button { Text = text, Left = x, Top = 10, Width = w, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (_, _) => click();
            bar.Controls.Add(b);
            return b;
        }
        _back = Push("‹  Week before", 12, 120, () => Go(-7));
        _next = Push("Week after  ›", 138, 120, () => Go(7));
        _theme = new ComboBox { Left = 272, Top = 12, Width = 130, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        SettingsForm.DarkCombo(_theme);
        _theme.Items.AddRange(Theme.AccentNames.Cast<object>().ToArray());
        _theme.SelectedItem = Theme.Get(theme).Name;
        _theme.SelectedIndexChanged += (_, _) => Go(0);
        bar.Controls.Add(_theme);
        _copy = Push("Copy picture", 416, 130, () => { try { Clipboard.SetImage(_picture!.Image!); _copy!.Text = "Copied"; } catch { _copy!.Text = "Clipboard is busy"; } });
        _save = Push("Save picture…", 552, 140, SavePicture);
        _picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Dark.Back };
        Controls.Add(_picture);
        Controls.Add(bar);
        _picture.BringToFront();
        Go(0);
        FormClosed += (_, _) => _picture.Image?.Dispose();
    }

    void Go(int days)
    {
        _day = _day.AddDays(days);
        var old = _picture.Image;
        _picture.Image = Week.Of(_day, _all).Draw(_theme.SelectedItem as string ?? "Ice");
        old?.Dispose();
        _copy.Text = "Copy picture";
        _next.Enabled = _day.AddDays(7) <= DateTime.Now;
        _back.Enabled = _all.Any(r => r.Kind == "session" && r.Start < _day);
    }

    void SavePicture()
    {
        using var dlg = new SaveFileDialog { Filter = "PNG|*.png", FileName = $"NotchHUD week {_day:yyyy-MM-dd}.png", InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try { _picture.Image!.Save(dlg.FileName, ImageFormat.Png); }
        catch (Exception ex) { MessageBox.Show(this, "The picture was not saved: " + ex.Message, "Weekly report", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }
}
