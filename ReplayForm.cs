using System.Drawing.Drawing2D;

namespace NotchHUD;

/// <summary>
/// A session played back second by second: the whole of it along the top, the stutters on the left, and what
/// every reading and program did around the chosen one.
/// </summary>
sealed class ReplayForm : Form
{
    readonly Label _title, _summary;
    readonly ListView _moments, _programs;
    readonly Strip _strip;
    readonly Lanes _lanes;
    readonly Label _why;
    readonly ComboBox _pick;
    readonly Reasons _reasons;
    Recording? _tape;
    List<Moment> _all = new(), _shown = new(); // shown: those of the chosen reason

    /// <param name="sessions">Sessions that can be chosen, newest first.</param>
    /// <param name="sample">A made-up recording for a preview.</param>
    public ReplayForm(List<SessionRecord> sessions, SessionRecord? first, Recording? sample = null)
    {
        Dark.Apply(this, "Stutter replay", new Size(1320, 800));
        MinimumSize = new Size(980, 600);

        var top = new Panel { Dock = DockStyle.Top, Width = 1320, Height = 78 };
        _title = new Label { Left = 16, Top = 10, Width = 620, Height = 32, Font = new Font("Segoe UI Semibold", 15f), AutoEllipsis = true };
        _summary = new Label { Left = 18, Top = 46, Height = 40, Width = 1280, ForeColor = Dark.Dim, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, Font = new Font("Segoe UI", 10.5f) };
        _pick = new ComboBox { Width = 420, Left = 1320 - 436, Top = 12, Anchor = AnchorStyles.Top | AnchorStyles.Right, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        SettingsForm.DarkCombo(_pick);
        foreach (var r in sessions) _pick.Items.Add(new Choice(r));
        top.Controls.AddRange(new Control[] { _title, _summary, _pick });

        _reasons = new Reasons { Dock = DockStyle.Top, Height = 52 };
        _reasons.Chose += Fill;
        _strip = new Strip { Dock = DockStyle.Top, Height = 96 };
        _strip.Clicked += row => Go(row);
        var left = new Panel { Dock = DockStyle.Left, Width = 430, Padding = new Padding(12, 10, 0, 12) };
        _moments = Make(("When", 74), ("Frame", 78), ("Most likely", 255));
        _moments.Dock = DockStyle.Fill;
        _moments.SelectedIndexChanged += (_, _) => { if (_moments.SelectedIndices.Count > 0) Show(_shown[_moments.SelectedIndices[0]]); };
        left.Controls.Add(_moments);

        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 12) };
        _why = new Label { Dock = DockStyle.Top, Height = 104, Font = new Font("Segoe UI", 10.5f) };
        _programs = Make(("Busiest programs at that moment", 330), ("Processor", 110), ("Disk", 120), ("Usually", 160));
        _programs.Dock = DockStyle.Bottom;
        _programs.Height = 168;
        _lanes = new Lanes { Dock = DockStyle.Fill };
        // On a short screen the readings come first.
        right.ClientSizeChanged += (_, _) =>
        {
            if (!Visible) return;
            int room = right.ClientSize.Height;
            (_programs.Height, _why.Height) = (Math.Clamp(room * 28 / 100, LogicalToDeviceUnits(76), LogicalToDeviceUnits(168)), Math.Clamp(room * 17 / 100, LogicalToDeviceUnits(84), LogicalToDeviceUnits(104)));
        };
        right.Controls.Add(_lanes);
        right.Controls.Add(_programs);
        right.Controls.Add(_why);
        _lanes.BringToFront();

        Controls.Add(right);
        Controls.Add(left);
        Controls.Add(_strip);
        Controls.Add(_reasons);
        Controls.Add(top);
        right.BringToFront();

        _pick.SelectedIndexChanged += (_, _) => { if (_pick.SelectedItem is Choice c) Open(c.Record.Start); };
        if (sample != null) { Take(sample); return; }
        int i = first == null ? 0 : sessions.FindIndex(r => r.Start == first.Start);
        if (_pick.Items.Count > 0) _pick.SelectedIndex = Math.Max(0, i);
        else
        {
            _title.Text = "No recordings yet";
            _summary.Text = "Every session of a minute or longer is recorded from now on. The last 20 are kept on this PC.";
        }
    }

    sealed record Choice(SessionRecord Record)
    {
        public override string ToString() => $"{Record.Game} · {Record.Start:yyyy-MM-dd HH:mm} · {Record.Stutters} stutters";
    }

    static ListView Make(params (string name, int width)[] columns)
    {
        var l = new ListView
        {
            View = System.Windows.Forms.View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, ShowItemToolTips = true,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };
        foreach (var (name, width) in columns) l.Columns.Add(name, width);
        return l;
    }

    async void Open(DateTime start)
    {
        _title.Text = "Reading the recording…";
        try
        {
            var t = await Task.Run(() => Recording.Load(start));
            if (IsDisposed) return;
            if (t == null) { Take(new Recording()); _title.Text = "This recording cannot be read"; return; }
            Take(t);
        }
        catch (Exception ex) { Log.Write("replay: " + ex); }
    }

    void Take(Recording t)
    {
        _tape = t;
        _all = Replay.Moments(t);
        _title.Text = t.Game;
        _summary.Text = Replay.Summary(t, _all) + ".";
        _strip.Tape = _lanes.Tape = t;
        _reasons.Take(Replay.Count(_all));
        Fill();
    }

    /// <summary>Lists the stutters, all of them or those of one reason.</summary>
    void Fill()
    {
        if (_tape is not { } t) return;
        _shown = _reasons.Chosen < 0 ? _all : _all.Where(m => Replay.FamilyOf(m) == _reasons.Chosen).ToList();
        _strip.Selected = _lanes.Middle = -1;
        _strip.Only = _reasons.Chosen < 0 ? null : _shown.SelectMany(m => Enumerable.Range(m.Row, m.Rows)).ToHashSet();
        _moments.BeginUpdate();
        _moments.Items.Clear();
        foreach (var m in _shown)
            _moments.Items.Add(new ListViewItem(new[] { Clock(t.At[m.Row]), $"{m.Worst} ms", m.Cause }) { ForeColor = m.Findings.Count > 0 ? Dark.Text : Dark.Dim, ToolTipText = string.Join("\n", m.Findings.Select(f => f.Text)) });
        _moments.EndUpdate();
        _programs.Items.Clear();
        _why.Text = "";
        if (_shown.Count > 0)
        {
            int worst = _shown.IndexOf(_shown.MaxBy(m => m.Worst)!);
            _moments.Items[worst].Selected = true;
            if (IsHandleCreated) _moments.EnsureVisible(worst); else Load += (_, _) => _moments.EnsureVisible(worst);
            Show(_shown[worst]);
        }
        _strip.Invalidate();
        _lanes.Invalidate();
    }

    /// <summary>To the stutter nearest to a place on the strip.</summary>
    void Go(int row)
    {
        if (_shown.Count == 0) { _lanes.Middle = _strip.Selected = row; _lanes.Invalidate(); _strip.Invalidate(); return; }
        int i = _shown.IndexOf(_shown.MinBy(m => Math.Abs(m.Row - row))!);
        _moments.Items[i].Selected = true;
        _moments.EnsureVisible(i);
    }

    void Show(Moment m)
    {
        if (_tape is not { } t) return;
        _strip.Selected = _lanes.Middle = m.Row;
        _lanes.Rows = m.Rows;
        string head = $"{Clock(t.At[m.Row])} · {(m.Stutters == 1 ? "one stutter" : $"{m.Stutters} stutters")}, the longest frame took {m.Worst} ms";
        _why.Text = head + "\n" + (m.Findings.Count > 0 ? string.Join("\n", m.Findings.Select(f => "•  " + f.Text)) : "Programs, drives, drivers and temperatures were as in the calm seconds around it, so it most likely came from the game itself.");
        _programs.BeginUpdate();
        _programs.Items.Clear();
        var here = Enumerable.Range(Math.Max(0, m.Row - 1), Math.Min(t.Count, m.Row + m.Rows) - Math.Max(0, m.Row - 1)).SelectMany(i => t[i].Programs).GroupBy(p => p.Name)
            .Select(g => (name: g.Key, cpu: g.Max(p => p.Cpu), disk: g.Max(p => p.Disk))).OrderByDescending(p => p.cpu + p.disk / 20);
        var around = Enumerable.Range(Math.Max(0, m.Row - 60), Math.Min(t.Count, m.Row + 60) - Math.Max(0, m.Row - 60)).Where(i => t.Value("stutters", i) == 0).Select(i => t[i].Programs).ToList();
        foreach (var (name, cpu, disk) in here)
        {
            float usual = around.Count == 0 ? 0 : around.Average(l => l.Where(p => p.Name == name).Select(p => p.Cpu).FirstOrDefault());
            _programs.Items.Add(new ListViewItem(new[] { name, $"{cpu:0.0}%", disk >= 1 ? $"{disk:0} MB/s" : "", $"{usual:0.0}%" }) { ForeColor = cpu > usual * 2.5f + 2 || disk >= 25 ? Theme.Warn : Dark.Text });
        }
        if (_programs.Items.Count == 0) _programs.Items.Add(new ListViewItem(new[] { "No other program did anything worth listing", "", "", "" }) { ForeColor = Dark.Dim });
        _programs.EndUpdate();
        _strip.Invalidate();
        _lanes.Invalidate();
    }

    internal static string Clock(int sec) => sec >= 3600 ? $"{sec / 3600}:{sec / 60 % 60:00}:{sec % 60:00}" : $"{sec / 60}:{sec % 60:00}";

    static readonly ThemeSpec T = Theme.Get("Ice");

    /// <summary>What the stutters came together with: a bar of shares, and a name for each part that filters the list.</summary>
    internal sealed class Reasons : Control
    {
        // In this order neighbours stay apart for people who see colours differently; every part is named as well.
        static readonly Color[] Hues = { Hex(0x338ced), Hex(0xe76624), Hex(0x00a888), Hex(0xd28e05), Hex(0xe24d8b), Hex(0x0aac23), Hex(0x9887ef), Hex(0x6f7078) };
        static Color Hex(int v) => Color.FromArgb(255, Color.FromArgb(v));

        int[] _n = new int[Replay.Families.Length];
        readonly List<(int family, Rectangle at)> _chips = new();
        int _over = -1, _focus = -1;

        /// <summary>The family the list is limited to, or -1.</summary>
        public int Chosen { get; private set; } = -1;
        public event Action? Chose;

        public Reasons()
        {
            SetStyle(ControlStyles.Selectable | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            TabStop = true;
            AccessibleName = "What the stutters came together with";
        }

        public void Take(int[] n) { (_n, Chosen, _over, _focus) = (n, -1, -1, -1); Invalidate(); }

        public void Choose(int family)
        {
            Chosen = Chosen == family ? -1 : family;
            Invalidate();
            Chose?.Invoke();
        }

        int At(Point p) => _chips.FindIndex(c => c.at.Contains(p)) is >= 0 and var i ? _chips[i].family : -1;
        protected override void OnMouseMove(MouseEventArgs e) { int o = At(e.Location); if (o != _over) { _over = o; Cursor = o < 0 ? Cursors.Default : Cursors.Hand; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { _over = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { if (At(e.Location) is >= 0 and var f) Choose(f); }
        protected override void OnGotFocus(EventArgs e) { if (_focus < 0 && _chips.Count > 0) _focus = 0; Invalidate(); }
        protected override void OnLostFocus(EventArgs e) => Invalidate();
        protected override bool IsInputKey(Keys k) => k is Keys.Left or Keys.Right || base.IsInputKey(k);
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (_chips.Count == 0) return;
            if (e.KeyCode is Keys.Left or Keys.Right) { _focus = Math.Clamp(_focus + (e.KeyCode == Keys.Left ? -1 : 1), 0, _chips.Count - 1); Invalidate(); }
            else if (e.KeyCode is Keys.Space or Keys.Enter && _focus >= 0 && _focus < _chips.Count) Choose(_chips[_focus].family);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Dark.Back);
            _chips.Clear();
            int all = _n.Sum();
            if (all == 0) return;
            int S(int v) => LogicalToDeviceUnits(v);
            float left = S(16), width = Width - S(32), x = left, gap = S(2);
            int parts = _n.Count(v => v > 0);
            for (int i = 0; i < _n.Length; i++)
            {
                if (_n[i] == 0) continue;
                float w = Math.Max(S(2), (width - gap * (parts - 1)) * _n[i] / all);
                bool quiet = Chosen >= 0 && Chosen != i;
                using var b = new SolidBrush(quiet ? Color.FromArgb(70, Hues[i]) : Hues[i]);
                g.FillRectangle(b, x, S(4), w, S(8));
                x += w + gap;
            }
            // The names, as many as fit; the bar above has the rest.
            int at = S(16), y = S(20), h = S(24);
            foreach (int i in Enumerable.Range(0, _n.Length).Where(i => _n[i] > 0))
            {
                string name = L.T(Replay.Families[i]), share = $"{Math.Max(1, Math.Round(_n[i] * 100.0 / all)):0}%";
                int nameW = TextRenderer.MeasureText(g, name, Font, Size.Empty, TextFormatFlags.NoPadding).Width, shareW = TextRenderer.MeasureText(g, share, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                var chip = new Rectangle(at, y, S(8) + S(9) + S(6) + nameW + S(6) + shareW + S(8), h);
                if (chip.Right > Width - S(8)) break;
                _chips.Add((i, chip));
                bool focus = Focused && _focus == _chips.Count - 1;
                if (Chosen == i || _over == i) using (var b = new SolidBrush(Chosen == i ? Color.FromArgb(52, 62, 80) : Color.FromArgb(38, 38, 43))) g.FillRectangle(b, chip);
                if (focus) using (var p = new Pen(Hues[0])) g.DrawRectangle(p, chip.X, chip.Y, chip.Width - 1, chip.Height - 1);
                using (var b = new SolidBrush(Hues[i])) g.FillRectangle(b, chip.X + S(8), chip.Y + (h - S(9)) / 2, S(9), S(9));
                var text = new Rectangle(chip.X + S(23), chip.Y, nameW, h);
                TextRenderer.DrawText(g, name, Font, text, Chosen >= 0 && Chosen != i ? Dark.Dim : Dark.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, share, Font, new Rectangle(text.Right + S(6), chip.Y, shareW, h), Dark.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                at = chip.Right + S(2);
            }
        }
    }

    /// <summary>The whole session: frame rate as an area, stutters as marks.</summary>
    sealed class Strip : Control
    {
        public Recording? Tape;
        public int Selected = -1;
        public HashSet<int>? Only; // the seconds to mark, null for every stutter
        public event Action<int>? Clicked;

        public Strip() { DoubleBuffered = true; ResizeRedraw = true; Cursor = Cursors.Hand; }

        int S(int v) => LogicalToDeviceUnits(v);
        RectangleF Area => new(S(16), S(6), Math.Max(10, Width - S(32)), Height - S(26));

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Tape is { Count: > 0 } t) Clicked?.Invoke(Math.Clamp((int)((e.X - Area.X) / Area.Width * t.Count), 0, t.Count - 1));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Dark.Back);
            var a = Area;
            using (var b = new SolidBrush(Color.FromArgb(32, 32, 36))) g.FillRectangle(b, a);
            if (Tape is not { Count: > 1 } t) return;
            int n = Math.Min((int)a.Width, t.Count);
            float top = 1;
            var fps = new float[n];
            var hit = new int[n];
            for (int k = 0; k < n; k++)
            {
                int from = (int)((long)k * t.Count / n), to = Math.Max(from + 1, (int)((long)(k + 1) * t.Count / n));
                for (int i = from; i < to; i++) { fps[k] += t.Value("fps", i) / (float)(to - from); if (!t.Phases.ContainsKey(i) && Only?.Contains(i) != false) hit[k] = Math.Max(hit[k], t.Value("stutters", i) > 0 ? t.Value("worst", i) : 0); }
                top = Math.Max(top, fps[k]);
            }
            var pts = fps.Select((f, k) => new PointF(a.X + (k + 0.5f) * a.Width / n, a.Bottom - f / top / 1.1f * a.Height)).ToList();
            if (pts.Count > 1)
            {
                using var area = new SolidBrush(Color.FromArgb(46, T.Accent));
                using var line = new Pen(T.Accent, 1.4f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillPolygon(area, pts.Append(new(a.Right, a.Bottom)).Append(new(a.X, a.Bottom)).ToArray());
                g.DrawLines(line, pts.ToArray());
                g.SmoothingMode = SmoothingMode.None;
            }
            using var mark = new SolidBrush(Color.FromArgb(200, Theme.Hot));
            for (int k = 0; k < n; k++)
                if (hit[k] > 0) { float h = 5 + Math.Min(1, hit[k] / 250f) * (a.Height * 0.55f); g.FillRectangle(mark, a.X + k * a.Width / n, a.Bottom - h, Math.Max(1, a.Width / n), h); }
            if (Selected >= 0)
            {
                float x = a.X + (Selected + 0.5f) * a.Width / t.Count;
                using var p = new Pen(Color.White, 1.5f);
                g.DrawLine(p, x, a.Y, x, a.Bottom);
            }
            using var dim = new SolidBrush(Dark.Dim);
            g.DrawString(L.T($"Frame rate, up to {top:0}"), Font, dim, a.X, a.Bottom + 2);
            string end = Clock(t.At[^1]);
            g.DrawString(end, Font, dim, a.Right - g.MeasureString(end, Font).Width, a.Bottom + 2);
        }
    }

    /// <summary>Half a minute on either side of a stutter, one row for each reading.</summary>
    sealed class Lanes : Control
    {
        public Recording? Tape;
        public int Middle = -1, Rows = 1;
        const int Around = 30;

        // Column, name, unit, the value that fills the row (0: the largest seen), from where it counts as too much.
        static readonly (string column, string name, string unit, int full, int much)[] Shown =
        {
            ("worst", "Slowest frame", " ms", 0, 0), ("cpu", "Processor", "%", 100, 95), ("core", "Busiest core", "%", 100, 97), ("gpu", "Graphics card", "%", 100, 101), ("vram", "Video memory", "%", 100, 95),
            ("ram", "Memory", "%", 100, 92), ("disk", "Game reads", " MB/s", 0, 40), ("pause", "Java stands still", " ms", 0, Detective.JavaMs), ("driver", "Drivers, one core", "%", 0, 25),
            ("shaders", "Compiles shaders", " ms", 0, Detective.JavaMs),
        };

        public Lanes() { DoubleBuffered = true; ResizeRedraw = true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Dark.Back);
            if (Tape is not { Count: > 1 } t || Middle < 0) return;
            int from = Math.Max(0, Middle - Around), to = Math.Min(t.Count - 1, Middle + Rows + Around);
            var rows = Shown.Where(s => s.column is not ("pause" or "driver" or "shaders") || Enumerable.Range(from, to - from + 1).Any(i => t.Value(s.column, i) >= 5)).ToArray();
            int S(int v) => LogicalToDeviceUnits(v);
            // Where there is not enough height for all, those that stand out at the stutter stay.
            int fit = Math.Max(3, (Height - S(24)) / (Font.Height + 3));
            if (rows.Length > fit)
            {
                int Peak(string c) => Enumerable.Range(Middle, Math.Max(1, Math.Min(Rows, t.Count - Middle))).Max(i => t.Value(c, i));
                var keep = rows.OrderByDescending(r => r.column == "worst" ? 2 : r.much > 0 && Peak(r.column) >= r.much ? 1 : 0).Take(fit).Select(r => r.column).ToHashSet();
                rows = rows.Where(r => keep.Contains(r.column)).ToArray();
            }
            float name = S(150), value = S(84), w = Width - name - value, h = (Height - S(24)) / (float)rows.Length, dx = w / (to - from + 1);
            using var dim = new SolidBrush(Dark.Dim); using var ink = new SolidBrush(Dark.Text); using var back = new SolidBrush(Color.FromArgb(32, 32, 36));
            using var bar = new SolidBrush(Color.FromArgb(150, T.Accent)); using var hot = new SolidBrush(Theme.Warn); using var bad = new SolidBrush(Theme.Hot);
            using (var here = new SolidBrush(Color.FromArgb(40, Theme.Hot))) g.FillRectangle(here, name + (Middle - from) * dx, 0, Rows * dx, Height - S(22));
            for (int k = 0; k < rows.Length; k++)
            {
                var (column, title, unit, full, much) = rows[k];
                float y = k * h + 3, hh = h - 7;
                using (var b = new SolidBrush(Color.FromArgb(14, 255, 255, 255))) g.FillRectangle(b, name, y, w, hh);
                int most = Math.Max(1, Enumerable.Range(from, to - from + 1).Max(i => t.Value(column, i)));
                float top = full > 0 ? full : Math.Max(most * 1.05f, column == "worst" ? 40 : 10);
                for (int i = from; i <= to; i++)
                {
                    int v = t.Value(column, i);
                    float bh = Math.Clamp(v / top, 0, 1) * hh;
                    if (bh < 1) continue;
                    var c = column == "worst" ? t.Value("stutters", i) > 0 ? bad : bar : v >= much ? hot : bar;
                    g.FillRectangle(c, name + (i - from) * dx + 1, y + hh - bh, Math.Max(1, dx - 2), bh);
                }
                float mid = y + hh / 2 - Font.Height / 2f;
                g.DrawString(L.T(title), Font, dim, 0, mid);
                int peak = Enumerable.Range(Math.Max(from, Middle - 1), Math.Min(to, Middle + Rows - 1) - Math.Max(from, Middle - 1) + 1).Max(i => t.Value(column, i));
                g.DrawString(L.T(peak + unit), Font, ink, name + w + 8, mid);
            }
            foreach (int off in new[] { -Around, -Around / 2, 0, Around / 2, Around })
            {
                float x = name + (Middle - from + off + 0.5f) * dx;
                if (x < name || x > name + w) continue;
                string s = off == 0 ? L.T("stutter") : $"{off:+0;−0} s";
                g.DrawString(s, Font, dim, Math.Clamp(x - g.MeasureString(s, Font).Width / 2, name, name + w - S(40)), Height - S(20));
            }
        }
    }
}
