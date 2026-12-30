using System.Drawing.Drawing2D;
using System.Globalization;
using System.Text;

namespace NotchHUD;

/// <summary>
/// Every recorded session and benchmark, newest first: totals and playtime for
/// all games, or how one game's frame rate developed. Two rows can be compared.
/// </summary>
sealed class HistoryForm : Form
{
    const string AllGames = "All games";

    readonly List<SessionRecord> _records;
    readonly ComboBox _games;
    readonly Label _totals;
    readonly HistoryChart _chart = new() { Dock = DockStyle.Top, Height = 210 };
    readonly ListView _list;
    readonly Button _report, _compare, _export, _delete;
    readonly bool _sample;

    /// <param name="records">Sample records for a preview; null shows the real history.</param>
    public HistoryForm(List<SessionRecord>? records = null)
    {
        _sample = records != null;
        _records = records ?? History.All();
        Dark.Apply(this, "NotchHUD history", new Size(1320, 720));
        MinimumSize = new Size(1000, 480);

        var bar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Dark.Back };
        _games = new ComboBox
        {
            Left = 14, Top = 13, Width = 290, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = Dark.Field, ForeColor = Dark.Text, MaxDropDownItems = 20,
        };
        _totals = new Label { Left = 320, Top = 17, AutoSize = true, ForeColor = Dark.Dim };
        bar.Controls.Add(_games);
        bar.Controls.Add(_totals);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, Width = 440, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 9, 8, 0), WrapContents = false };
        _delete = Dress.Danger(Btn("Delete…", 80, DeleteSelected));
        _export = Btn("Export CSV…", 100, Export);
        _compare = Btn("Compare two", 100, Compare);
        _report = Dress.Primary(Btn("Report", 80, OpenReport));
        buttons.Controls.AddRange(new Control[] { _delete, _export, _compare, _report });
        bar.Controls.Add(buttons);

        _list = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None,
        };
        (string, int, HorizontalAlignment)[] cols =
        {
            ("Date", 130, HorizontalAlignment.Left), ("Game", 210, HorizontalAlignment.Left),
            ("Type", 80, HorizontalAlignment.Left), ("Time", 65, HorizontalAlignment.Right),
            ("Avg", 50, HorizontalAlignment.Right), ("1% low", 60, HorizontalAlignment.Right),
            ("0.1% low", 65, HorizontalAlignment.Right), ("Stutters", 65, HorizontalAlignment.Right),
            ("CPU max", 65, HorizontalAlignment.Right), ("GPU max", 65, HorizontalAlignment.Right),
            ("Limit", 55, HorizontalAlignment.Left), ("Smooth", 60, HorizontalAlignment.Right),
            ("Throttled", 120, HorizontalAlignment.Left), ("Summary", 520, HorizontalAlignment.Left),
        };
        foreach (var (name, width, align) in cols) _list.Columns.Add(name, width, align);
        _list.DoubleClick += (_, _) => OpenReport();
        _list.SelectedIndexChanged += (_, _) => UpdateButtons();
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) DeleteSelected(); else if (e.KeyCode == Keys.Enter) OpenReport(); };

        Controls.Add(_list);
        Controls.Add(_chart);
        Controls.Add(bar);
        _list.BringToFront();
        SettingsForm.DarkCombo(_games);
        FillGames(AllGames);
        _games.SelectedIndexChanged += (_, _) => Fill();
        Fill();
    }

    /// <summary>One entry of the game list: a history key and the newest name seen for it.</summary>
    sealed record Game(string Key, string Name)
    {
        public override string ToString() => Name;
    }

    void FillGames(string select)
    {
        _games.Items.Clear();
        _games.Items.Add(new Game("", AllGames));
        foreach (var g in _records.GroupBy(r => r.Exe, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Sum(r => (long)r.Seconds)))
            _games.Items.Add(new Game(g.Key, NameOf(g)));
        int i = _games.Items.Cast<Game>().ToList().FindIndex(g => g.Name == select);
        _games.SelectedIndex = Math.Max(0, i);
    }

    static string NameOf(IGrouping<string, SessionRecord> g) =>
        g.Key == "Minecraft" ? "Minecraft" : g.Last().Game; // modpacks rename the window; the history is one game

    internal void Select(string game)
    {
        for (int i = 0; i < _games.Items.Count; i++)
            if (((Game)_games.Items[i]!).Name == game) _games.SelectedIndex = i;
    }

    List<SessionRecord> Filtered()
    {
        string key = (_games.SelectedItem as Game)?.Key ?? "";
        return key.Length == 0 ? _records.ToList() : _records.Where(r => string.Equals(r.Exe, key, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    void Fill()
    {
        var shown = Filtered();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var r in Enumerable.Reverse(shown))
            _list.Items.Add(new ListViewItem(new[]
            {
                Dark.When(r.Start), r.Game, r.Kind == "benchmark" ? "Benchmark" : "Session", Clock(r.Seconds),
                r.Avg.ToString("0"), r.Low1.ToString("0"), r.Low01.ToString("0"), r.Stutters.ToString(),
                r.MaxCpuTemp > 0 ? r.MaxCpuTemp.ToString("0") + "°" : "–", r.MaxGpuTemp > 0 ? r.MaxGpuTemp.ToString("0") + "°" : "–",
                r.Limit, r.Smoothness.ToString(), r.ThrottleSeconds >= 10 ? $"{r.ThrottleSeconds}s {r.ThrottleWhat}" : "–", r.Note,
            }) { Tag = r });
        _list.EndUpdate();
        Dress.Refit(_list);

        bool all = _games.SelectedIndex <= 0;
        long sec = shown.Sum(r => (long)r.Seconds);
        int sessions = shown.Count(r => r.Kind == "session");
        _totals.Text = shown.Count == 0
            ? "Nothing recorded yet. Sessions longer than a minute and every benchmark run appear here."
            : $"{sessions} session{(sessions == 1 ? "" : "s")} · {sec / 3600.0:0.#} hours played" + (all ? $" · {_games.Items.Count - 1} games" : "");

        if (all)
            _chart.ShowPlaytime(_records.GroupBy(r => r.Exe, StringComparer.OrdinalIgnoreCase)
                .Select(g => (NameOf(g), g.Sum(r => (long)r.Seconds) / 3600.0)).OrderByDescending(x => x.Item2).ToList());
        else
            _chart.ShowTrend(shown.Where(r => r.Kind == "session" && r.Avg > 0).TakeLast(60).ToList());
        UpdateButtons();
    }

    List<SessionRecord> Selected() => _list.SelectedItems.Cast<ListViewItem>().Select(i => (SessionRecord)i.Tag!).ToList();

    void UpdateButtons()
    {
        int n = _list.SelectedItems.Count;
        _report.Enabled = n == 1;
        _compare.Enabled = n == 2;
        _delete.Enabled = n > 0;
        _export.Enabled = _list.Items.Count > 0;
    }

    void OpenReport()
    {
        if (Selected() is [var one]) new ReportForm(one).Show();
    }

    void Compare()
    {
        if (Selected() is [var a, var b]) (a.Start <= b.Start ? new CompareForm(a, b) : new CompareForm(b, a)).Show();
    }

    void DeleteSelected()
    {
        var gone = Selected();
        if (gone.Count == 0 || _sample) return;
        string what = gone.Count == 1 ? $"the {gone[0].Game} {gone[0].Kind} of {Dark.When(gone[0].Start)}" : $"{gone.Count} records";
        if (MessageBox.Show(this, $"Delete {what}? This cannot be undone.", "Delete from history",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        string game = _games.Text;
        History.Remove(gone);
        FillGames(game); // selects a game, which refills the list unless the index stayed the same
        Fill();
    }

    void Export()
    {
        using var dlg = new SaveFileDialog { Title = "Export history", Filter = "Spreadsheet (*.csv)|*.csv", FileName = "NotchHUD history.csv" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try { File.WriteAllText(dlg.FileName, Csv(Filtered()), new UTF8Encoding(true)); }
        catch (Exception ex) { SettingsForm.FileError(this, "The history could not be saved", ex, "Export history"); }
    }

    internal static string Csv(IEnumerable<SessionRecord> records)
    {
        static string Q(string s)
        {
            // A name starting with one of these would run as a formula in a spreadsheet.
            if (s.Length > 0 && s[0] is '=' or '+' or '-' or '@') s = "'" + s;
            return s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
        static string N(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var sb = new StringBuilder("Start,Type,Game,Seconds,Average FPS,1% low,0.1% low,Stutters,Smoothness,Max CPU C,Max GPU C,Average GPU load,Peak VRAM MB,Limit,Throttled s,Average ping,Freezes,CPU,GPU,Summary\r\n");
        foreach (var r in records)
            sb.Append(string.Join(",", r.Start.ToString("yyyy-MM-dd HH:mm:ss"), r.Kind, Q(r.Game), r.Seconds, N(r.Avg), N(r.Low1), N(r.Low01), r.Stutters,
                r.Smoothness, N(r.MaxCpuTemp), N(r.MaxGpuTemp), N(r.AvgGpuLoad), N(r.PeakVramMB), r.Limit, r.ThrottleSeconds, N(r.AvgPing), r.Freezes,
                Q(r.Cpu), Q(r.Gpu), Q(r.Note))).Append("\r\n");
        return sb.ToString();
    }

    internal static string Clock(int s) => s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60}:{s % 60:00}";

    static Button Btn(string text, int width, Action click)
    {
        var b = new Button { Text = text, Width = width, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text, Margin = new Padding(6, 2, 0, 0) };
        b.FlatAppearance.BorderColor = Color.FromArgb(70, 70, 78);
        b.Width = Math.Max(width, (int)(TextRenderer.MeasureText(b.Text, b.Font).Width * 96f / b.DeviceDpi) + 22); // other languages need more room
        b.Click += (_, _) => click();
        return b;
    }
}

/// <summary>Playtime per game, or the average and 1% low of one game session by session.</summary>
sealed class HistoryChart : Control
{
    // Colours checked for colour-blind separation and contrast on this background.
    static readonly Color AvgColor = Color.FromArgb(0x39, 0x87, 0xE5), LowColor = Color.FromArgb(0xD9, 0x59, 0x26);
    static readonly Color Grid = Color.FromArgb(44, 44, 49);

    List<(string name, double hours)> _bars = new();
    List<SessionRecord> _trend = new();
    bool _showTrend;
    int _hover = -1;

    public HistoryChart()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Dark.Back;
        ForeColor = Dark.Text;
    }

    public void ShowPlaytime(List<(string, double)> bars)
    {
        // The rest is added together, so the bars always account for every hour.
        if (bars.Count > 8) bars = bars.Take(7).Append(($"{bars.Count - 7} other games", bars.Skip(7).Sum(b => b.Item2))).ToList();
        _bars = bars;
        _showTrend = false;
        _hover = -1;
        Invalidate();
    }

    public void ShowTrend(List<SessionRecord> sessions)
    {
        _trend = sessions;
        _showTrend = true;
        _hover = -1;
        Invalidate();
    }

    float Px(float v) => v * DeviceDpi / 96f;
    RectangleF Plot => new(Px(52), Px(40), Math.Max(1, Width - Px(52 + 96)), Math.Max(1, Height - Px(40 + 28)));
    float X(int i) => Plot.Left + (_trend.Count < 2 ? Plot.Width / 2 : Plot.Width * i / (_trend.Count - 1));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int hover = -1;
        if (_showTrend && _trend.Count >= 2)
            hover = Math.Clamp((int)Math.Round((e.X - Plot.Left) / Plot.Width * (_trend.Count - 1)), 0, _trend.Count - 1);
        if (hover != _hover) { _hover = hover; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = -1; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using var title = new Font("Segoe UI Semibold", 9.5f);
        using var small = new Font("Segoe UI", 8.5f);
        using var ink = new SolidBrush(Dark.Text);
        using var dim = new SolidBrush(Dark.Dim);
        if (_showTrend) PaintTrend(g, title, small, ink, dim); else PaintPlaytime(g, title, small, ink, dim);
    }

    void PaintPlaytime(Graphics g, Font title, Font small, Brush ink, Brush dim)
    {
        if (_bars.Count == 0) return;
        g.DrawString(L.T("Hours played"), title, ink, Px(14), Px(8));
        float top = Px(34), row = (Height - top - Px(8)) / Math.Max(_bars.Count, 5), label = Px(230);
        double max = Math.Max(0.01, _bars.Max(b => b.hours));
        using var fill = new SolidBrush(Dark.Accent); // hours are no frame rate: the colour of the windows
        using var fmt = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        for (int i = 0; i < _bars.Count; i++)
        {
            float y = top + i * row, h = Math.Min(row - Px(4), Px(14)), w = (float)(_bars[i].hours / max) * (Width - label - Px(110));
            g.DrawString(L.T(_bars[i].name), small, ink, new RectangleF(Px(14), y, label - Px(24), row), fmt);
            var bar = new RectangleF(label, y + (row - h) / 2, Math.Max(Px(2), w), h);
            using (var path = RightRounded(bar, Px(4))) g.FillPath(fill, path);
            float hours = (float)_bars[i].hours;
            g.DrawString(L.T(hours >= 1 ? $"{hours:0.0} h" : $"{hours * 60:0} min"), small, dim, bar.Right + Px(6), y + (row - small.GetHeight(g)) / 2);
        }
    }

    /// <summary>Square at the baseline, rounded at the end that carries the value.</summary>
    static GraphicsPath RightRounded(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Height, r.Width));
        var p = new GraphicsPath();
        p.AddLine(r.Left, r.Bottom, r.Left, r.Top);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.CloseFigure();
        return p;
    }

    void PaintTrend(Graphics g, Font title, Font small, Brush ink, Brush dim)
    {
        g.DrawString(L.T("Frame rate, session by session (FPS)"), title, ink, Px(14), Px(8));
        if (_trend.Count < 2)
        {
            g.DrawString(L.T("A trend appears after the second session."), small, dim, Px(14), Px(40));
            return;
        }
        var plot = Plot;
        float max = _trend.Max(r => r.Avg), step = NiceStep(max / 4), top = MathF.Ceiling(max / step) * step;
        float Y(float v) => plot.Bottom - v / top * plot.Height;

        // Legend, right of the title.
        float lx = Px(14) + g.MeasureString(L.T("Frame rate, session by session (FPS)"), title).Width + Px(18);
        foreach (var (name, color) in new[] { ("Average", AvgColor), ("1% low", LowColor) })
        {
            using var key = new Pen(color, Px(2));
            g.DrawLine(key, lx, Px(17), lx + Px(14), Px(17));
            g.DrawString(L.T(name), small, dim, lx + Px(18), Px(9));
            lx += Px(18) + g.MeasureString(L.T(name), small).Width + Px(12);
        }

        using (var grid = new Pen(Grid, 1f))
        using (var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
            for (float v = 0; v <= top + 0.01f; v += step)
            {
                g.DrawLine(grid, plot.Left, Y(v), plot.Right, Y(v));
                g.DrawString(v.ToString("0"), small, dim, plot.Left - Px(6), Y(v), right);
            }
        g.DrawString(_trend[0].Start.ToString("d MMM"), small, dim, plot.Left - Px(4), plot.Bottom + Px(6));
        using (var far = new StringFormat { Alignment = StringAlignment.Far })
            g.DrawString(_trend[^1].Start.ToString("d MMM"), small, dim, plot.Right + Px(4), plot.Bottom + Px(6), far);

        // New parts in the PC explain a jump better than anything else.
        for (int i = 1; i < _trend.Count; i++)
        {
            var (a, b) = (_trend[i - 1], _trend[i]);
            string part = a.Gpu.Length > 0 && b.Gpu.Length > 0 && a.Gpu != b.Gpu ? b.Gpu : a.Cpu.Length > 0 && b.Cpu.Length > 0 && a.Cpu != b.Cpu ? b.Cpu : "";
            if (part.Length == 0) continue;
            float cx = (X(i - 1) + X(i)) / 2;
            using var dash = new Pen(Dark.Dim, 1f) { DashStyle = DashStyle.Dash };
            g.DrawLine(dash, cx, plot.Top, cx, plot.Bottom);
            g.DrawString(L.T(part), small, dim, cx + Px(3), plot.Top - Px(2));
        }

        foreach (var (color, pick) in new (Color, Func<SessionRecord, float>)[] { (LowColor, r => r.Low1), (AvgColor, r => r.Avg) })
        {
            var pts = _trend.Select((r, i) => new PointF(X(i), Y(pick(r)))).ToArray();
            using var pen = new Pen(color, Px(2)) { LineJoin = LineJoin.Round };
            g.DrawLines(pen, pts);
            using var fill = new SolidBrush(color);
            float last = Px(4);
            g.FillEllipse(fill, pts[^1].X - last, pts[^1].Y - last, last * 2, last * 2);
        }
        // Current values at the line ends, kept apart when the lines meet.
        float ya = Y(_trend[^1].Avg) - small.GetHeight(g) / 2, yl = Y(_trend[^1].Low1) - small.GetHeight(g) / 2;
        if (yl - ya < small.GetHeight(g)) yl = ya + small.GetHeight(g);
        g.DrawString(L.T($"{_trend[^1].Avg:0} avg"), small, ink, plot.Right + Px(10), ya);
        g.DrawString(L.T($"{_trend[^1].Low1:0} 1% low"), small, ink, plot.Right + Px(10), yl);

        if (_hover < 0 || _hover >= _trend.Count) return;
        var s = _trend[_hover];
        float hx = X(_hover);
        using (var cross = new Pen(Dark.Dim, 1f)) g.DrawLine(cross, hx, plot.Top, hx, plot.Bottom);
        foreach (var (v, color) in new[] { (s.Avg, AvgColor), (s.Low1, LowColor) })
        {
            using var ring = new SolidBrush(BackColor);
            using var fill = new SolidBrush(color);
            g.FillEllipse(ring, hx - Px(6), Y(v) - Px(6), Px(12), Px(12));
            g.FillEllipse(fill, hx - Px(4), Y(v) - Px(4), Px(8), Px(8));
        }
        string tip = $"{s.Start:d MMM yyyy, HH:mm}\n{s.Avg:0} average · {s.Low1:0} 1% low\n{HistoryForm.Clock(s.Seconds)} · {s.Stutters} stutters · smoothness {s.Smoothness}";
        var size = g.MeasureString(L.T(tip), small);
        var box = new RectangleF(hx + Px(12), plot.Top, size.Width + Px(14), size.Height + Px(10));
        if (box.Right > Width - Px(4)) box.X = hx - Px(12) - box.Width;
        using (var back = new SolidBrush(Dark.Field)) g.FillRectangle(back, box);
        using (var edge = new Pen(Color.FromArgb(80, 80, 88))) g.DrawRectangle(edge, box.X, box.Y, box.Width, box.Height);
        g.DrawString(L.T(tip), small, ink, box.X + Px(7), box.Y + Px(5));
    }

    static float NiceStep(float raw)
    {
        float p = MathF.Pow(10, MathF.Floor(MathF.Log10(Math.Max(raw, 1)))), n = raw / p;
        return (n <= 1 ? 1 : n <= 2 ? 2 : n <= 5 ? 5 : 10) * p;
    }
}

/// <summary>Two sessions or benchmarks side by side, with what got better and what got worse.</summary>
sealed class CompareForm : Form
{
    public CompareForm(SessionRecord a, SessionRecord b)
    {
        Dark.Apply(this, "NotchHUD: compare", new Size(760, 520));
        var head = new Label { Dock = DockStyle.Top, Height = 54, Padding = new Padding(14, 14, 0, 0), Font = new Font("Segoe UI Semibold", 11f) };
        float d = a.Avg > 0 ? (b.Avg - a.Avg) / a.Avg * 100 : 0;
        head.Text = Math.Abs(d) < 3 ? "Average FPS is about the same in both" : $"The later one ran {Math.Abs(d):0}% {(d > 0 ? "faster" : "slower")} on average";
        head.ForeColor = Math.Abs(d) < 3 ? Dark.Text : d > 0 ? Theme.Good : Theme.Warn;

        var list = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None,
        };
        list.Columns.Add("", 170);
        list.Columns.Add($"{a.Start:d MMM yyyy, HH:mm}", 200);
        list.Columns.Add($"{b.Start:d MMM yyyy, HH:mm}", 200);
        list.Columns.Add("Change", 150);

        foreach (var (name, x, y, change, better) in Rows(a, b))
            list.Items.Add(new ListViewItem(new[] { name, x, y, change }) { ForeColor = better > 0 ? Theme.Good : better < 0 ? Theme.Warn : Dark.Text });
        Controls.Add(list);
        Controls.Add(head);
        list.BringToFront();
    }

    /// <summary>Better: 1 improved, -1 got worse, 0 no real difference or neither good nor bad.</summary>
    internal static List<(string name, string a, string b, string change, int better)> Rows(SessionRecord a, SessionRecord b)
    {
        var rows = new List<(string, string, string, string, int)>();
        void Text(string name, string x, string y) => rows.Add((name, x.Length > 0 ? x : "–", y.Length > 0 ? y : "–", x != y && x.Length > 0 && y.Length > 0 ? "different" : "", 0));
        // tolerance: a smaller difference is noise. sign: +1 higher is better, -1 lower is better.
        void Num(string name, float x, float y, string unit, float tolerance, int sign, bool percent, string format = "0")
        {
            float diff = y - x;
            bool real = percent ? x > 0 && Math.Abs(diff) / x * 100 >= tolerance : Math.Abs(diff) >= tolerance;
            string by = percent ? (x > 0 ? $"{(diff < 0 ? "−" : "+")}{Math.Abs(diff) / x * 100:0}%" : "") : (diff < 0 ? "−" : "+") + Math.Abs(diff).ToString(format) + unit;
            rows.Add((name, x.ToString(format) + unit, y.ToString(format) + unit, real ? by : "same", real ? Math.Sign(diff) * sign : 0));
        }
        static float PerMin(SessionRecord r) => r.Seconds > 0 ? r.Stutters / (r.Seconds / 60f) : 0;

        Text("Game", a.Game, b.Game);
        Text("Length", HistoryForm.Clock(a.Seconds), HistoryForm.Clock(b.Seconds));
        Num("Average FPS", a.Avg, b.Avg, "", 3, 1, true);
        int lows = rows.Count;
        Num("1% low", a.Low1, b.Low1, "", 3, 1, true);
        Num("0.1% low", a.Low01, b.Low01, "", 5, 1, true);
        Num("Smoothness", a.Smoothness, b.Smoothness, "", 3, 1, false);
        // Before 3.4.4 long stutters pulled the lows down too far. Without any stutter both ways of measuring agree.
        if (a.TrueLows != b.TrueLows && (a.TrueLows ? b : a).Stutters > 0)
            for (int i = lows; i < rows.Count; i++)
                if (rows[i].Item4 != "same") rows[i] = (rows[i].Item1, rows[i].Item2, rows[i].Item3, "measured differently", 0);
        Num("Stutters per minute", PerMin(a), PerMin(b), "", 0.2f, -1, false, "0.0");
        Num("Freezes", a.Freezes, b.Freezes, "", 1, -1, false);
        Num("CPU peak", a.MaxCpuTemp, b.MaxCpuTemp, "°", 2, -1, false);
        Num("GPU peak", a.MaxGpuTemp, b.MaxGpuTemp, "°", 2, -1, false);
        Num("GPU load", a.AvgGpuLoad, b.AvgGpuLoad, "%", 3, 0, false);
        Num("Video memory at peak", a.PeakVramMB / 1024, b.PeakVramMB / 1024, " GB", 0.2f, 0, false, "0.0");
        Num("Throttled", a.ThrottleSeconds, b.ThrottleSeconds, " s", 10, -1, false);
        if (a.AvgPing > 0 && b.AvgPing > 0) Num("Ping", a.AvgPing, b.AvgPing, " ms", 5, -1, false);
        Text("Limited by", a.Limit, b.Limit);
        Text("Processor", a.Cpu, b.Cpu);
        Text("Graphics card", a.Gpu, b.Gpu);
        return rows;
    }
}
