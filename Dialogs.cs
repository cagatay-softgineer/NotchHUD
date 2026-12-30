namespace NotchHUD;

static class Dark
{
    // One set of colours for every window, from the design of the menus: a window, the panels on it, the fields and
    // lines in them, and two kinds of text. Warning, problem and link are the same in every theme; the accent is not.
    public static readonly Color Back = Color.FromArgb(17, 17, 20);
    public static readonly Color Panel = Color.FromArgb(24, 24, 28);
    public static readonly Color Field = Color.FromArgb(35, 35, 41);
    public static readonly Color Line = Color.FromArgb(46, 46, 53);
    public static readonly Color Edge = Color.FromArgb(58, 58, 66);
    public static readonly Color Hover = Color.FromArgb(42, 42, 49);
    public static readonly Color Text = Color.FromArgb(236, 236, 240);
    public static readonly Color Dim = Color.FromArgb(166, 166, 176);
    public static readonly Color Warning = Color.FromArgb(245, 179, 66);
    public static readonly Color Problem = Color.FromArgb(255, 107, 107);
    public static readonly Color Link = Color.FromArgb(92, 200, 255);

    /// <summary>
    /// The one colour of the windows: the accent of the theme in use. A theme whose accent is nearly white or grey
    /// (White, Stealth) gives its second one, so that what is chosen still stands out.
    /// </summary>
    public static Color Accent
    {
        get
        {
            var t = Theme.Current;
            return t.Accent.GetSaturation() < .25f || t.Accent.GetBrightness() < .2f ? t.Accent2 : t.Accent;
        }
    }

    /// <summary>Text that can be read on the accent: dark on a light one, white on a dark one.</summary>
    public static Color OnAccent => Bright(Accent) > .55f ? Color.FromArgb(12, 18, 16) : Color.White;

    static float Bright(Color c) => (.2126f * c.R + .7152f * c.G + .0722f * c.B) / 255f;

    /// <summary>"19 Dec, 21:10": one way of writing a moment in every window, the year only when it is another one.</summary>
    public static string When(DateTime t) => t.Year == DateTime.Now.Year ? t.ToString("d MMM, HH:mm", L.Dates) : t.ToString("d MMM yyyy, HH:mm", L.Dates);

    /// <summary>"19 Dec", or "19 Dec 2025" in another year.</summary>
    public static string Day(DateTime t) => t.Year == DateTime.Now.Year ? t.ToString("d MMM", L.Dates) : t.ToString("d MMM yyyy", L.Dates);

    // The exe's own icon, for the taskbar button of every window.
    static readonly Icon? AppIcon = LoadIcon();

    static Icon? LoadIcon()
    {
        try { return Icon.ExtractAssociatedIcon(Environment.ProcessPath ?? Application.ExecutablePath); } catch { return null; }
    }

    public static void Apply(Form f, string title, Size size)
    {
        if (AppIcon != null) f.Icon = AppIcon;
        f.Text = title;
        f.ClientSize = size;
        f.BackColor = Back;
        f.ForeColor = Text;
        f.Font = new Font("Segoe UI", 9.5f);
        f.StartPosition = FormStartPosition.CenterScreen;
        f.ShowIcon = false;
        f.AutoScaleMode = AutoScaleMode.None;
        f.Load += (_, _) => Fit(f);
        f.TopMost = true; // stays visible over a borderless game while you adjust things
        Dress.Watch(f);
    }

    /// <summary>
    /// Every number in these windows is meant for a screen without scaling; here the finished window grows to what the screen
    /// has. Windows Forms would do that as soon as the first control is added, and leave out all that come later: only the
    /// letters grew and no longer fitted their places.
    /// </summary>
    static void Fit(Form f)
    {
        var before = f.Size;
        f.AutoScaleMode = AutoScaleMode.Dpi;
        f.AutoScaleDimensions = new SizeF(Base, Base);
        f.PerformAutoScale();
        // It can become larger than the screen: then it takes what there is.
        var room = Screen.FromControl(f).WorkingArea;
        if (f.Width > room.Width || f.Height > room.Height)
        {
            f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, room.Width), Math.Min(f.MinimumSize.Height, room.Height));
            f.Size = new Size(Math.Min(f.Width, room.Width), Math.Min(f.Height, room.Height));
        }
        if (f.Size == before || f.StartPosition is not (FormStartPosition.CenterScreen or FormStartPosition.CenterParent)) return;
        // It grew to the right and down; back to the middle of where it was, and not over the edge.
        f.Location = new Point(Math.Clamp(f.Left - (f.Width - before.Width) / 2, room.Left, Math.Max(room.Left, room.Right - f.Width)), Math.Clamp(f.Top - (f.Height - before.Height) / 2, room.Top, Math.Max(room.Top, room.Bottom - f.Height)));
    }

    /// <summary>Dots per inch the numbers are meant for. A test sets it lower to see windows grow on any screen.</summary>
    internal static float Base = 96;

    /// <summary>How many times as large as in its numbers the window is by now: 1 until it has been scaled.</summary>
    internal static float Grown(Control c) => c.FindForm() is { AutoScaleMode: AutoScaleMode.Dpi } f ? f.AutoScaleDimensions.Width / Base : 1;
}

/// <summary>Live hardware health: temperatures, clocks, throttling, drives, fans and battery.</summary>
sealed class HealthForm : Form
{
    readonly Sensors _sensors;
    readonly ListView _list;
    readonly Label _summary;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };

    readonly WinEvents _events;
    readonly ListView _eventList;

    /// <param name="explain">Opens the explanation of an entry in the guide.</param>
    public HealthForm(Sensors sensors, WinEvents events, Action<string>? explain = null)
    {
        _sensors = sensors;
        _events = events;
        Dark.Apply(this, "NotchHUD hardware health", new Size(980, 700));

        _eventList = new ListView
        {
            Dock = DockStyle.Bottom, Height = 220, View = System.Windows.Forms.View.Details, FullRowSelect = true,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None,
        };
        _eventList.Columns.Add("Windows events, last 24 h", 220);
        _eventList.Columns.Add("When", 110);
        _eventList.Columns.Add("Why, and what to do (double-click for more)", 520);
        _eventList.ShowItemToolTips = true;
        _eventList.DoubleClick += (_, _) => { if (_eventList.SelectedItems is [{ Tag: string id }]) explain?.Invoke(id); };
        Controls.Add(_eventList);

        _summary = new Label
        {
            Dock = DockStyle.Top, Height = 54, Padding = new Padding(14, 12, 0, 0),
            Font = new Font("Segoe UI Semibold", 11f),
        };
        _list = new ListView
        {
            Dock = DockStyle.Fill, View = System.Windows.Forms.View.Details, FullRowSelect = true,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };
        _list.Columns.Add("Part", 110);
        _list.Columns.Add("Reading", 460);
        _list.Columns.Add("Status (double-click for why and how to fix it)", 380);
        _list.ShowItemToolTips = true;
        _list.DoubleClick += (_, _) => { if (_list.SelectedItems is [{ Tag: string id }]) explain?.Invoke(id); };
        Controls.Add(_list);
        Controls.Add(_summary);
        _list.BringToFront();

        Fill();
        _timer.Tick += (_, _) => Fill();
        _timer.Start();
        _sensors.Watching = true; // read the drives often while someone is looking
        FormClosed += (_, _) => { _sensors.Watching = false; _timer.Dispose(); };
    }

    void Fill()
    {
        var items = _sensors.Health;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var i in items.OrderByDescending(x => x.Level))
        {
            var row = new ListViewItem(new[]
            {
                i.Group, $"{i.Name}: {i.Value}",
                i.Group == "This PC" ? "" : i.Level == 0 ? "OK" : (i.Level == 1 ? "Worth a look: " : "Act now: ") + i.Advice,
            })
            {
                ForeColor = i.Level == 2 ? Theme.Hot : i.Level == 1 ? Theme.Warn : Dark.Text,
                Tag = i.Level > 0 ? i.Key : null, ToolTipText = i.Level > 0 ? Guide.Find(i.Key)?.Why ?? "" : "",
            };
            _list.Items.Add(row);
        }
        _list.EndUpdate();

        _eventList.BeginUpdate();
        _eventList.Items.Clear();
        foreach (var e in _events.Recent)
            _eventList.Items.Add(new ListViewItem(new[]
            {
                e.Title + (e.Count > 1 ? $" (×{e.Count})" : ""),
                e.Time.Date == DateTime.Today ? e.Time.ToString("HH:mm:ss") : Dark.When(e.Time),
                e.Detail,
            }) { ForeColor = e.Severity >= 2 ? Theme.Hot : Theme.Warn, Tag = e.Help, ToolTipText = e.Why.Length > 0 ? e.Why : Guide.Find(e.Help)?.Why ?? "" });
        if (_eventList.Items.Count == 0)
            _eventList.Items.Add(new ListViewItem(new[] { "No important errors", "", "" }) { ForeColor = Theme.Good });
        _eventList.EndUpdate();

        int bad = items.Count(x => x.Level == 2), warn = items.Count(x => x.Level == 1);
        if (items.Count == 0)
        {
            _summary.Text = Problems.Snapshot().Any(p => p.Id == "own-sensors" && p.Open) ? "The sensors do not answer. Problems and fixes in the tray menu says why" : "Reading sensors…";
            _summary.ForeColor = Dark.Dim;
        }
        else if (bad > 0)
        {
            _summary.Text = $"{bad} problem{(bad == 1 ? "" : "s")} need attention";
            _summary.ForeColor = Theme.Hot;
        }
        else if (warn > 0)
        {
            _summary.Text = $"{warn} thing{(warn == 1 ? "" : "s")} worth a look";
            _summary.ForeColor = Theme.Warn;
        }
        else
        {
            _summary.Text = "All hardware looks healthy, no throttling";
            _summary.ForeColor = Theme.Good;
        }
    }
}

/// <summary>One session explained: the numbers, why it went the way it did, and a timeline of what happened.</summary>
sealed class ReportForm : Form
{
    public ReportForm(SessionRecord r)
    {
        Dark.Apply(this, $"NotchHUD report: {r.Game}", new Size(820, 760));
        MinimumSize = new Size(620, 480);

        var head = new ReportHead(r) { Dock = DockStyle.Top };
        head.Height = head.Wanted;
        var box = new RichTextBox
        {
            Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None,
            BackColor = Dark.Back, ForeColor = Dark.Text, Font = new Font("Segoe UI", 10f),
            DetectUrls = false,
        };
        var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 4, 6, 0) }; // in line with the numbers above
        pad.Controls.Add(box);
        Controls.Add(pad);

        using var plain = new Font("Segoe UI", 10f); using var strong = new Font("Segoe UI Semibold", 8.5f);
        void Piece(string text, Color color, Font font)
        {
            box.SelectionStart = box.TextLength;
            box.SelectionColor = color;
            box.SelectionFont = font;
            box.AppendText(text);
        }
        void Line(string text, Color color, bool head = false) => Piece(L.T(text) + Environment.NewLine, color, head ? strong : plain);

        Line("WHAT HAPPENED AND WHY", Dark.Dim, true);
        // Only the sign has the colour: whole paragraphs in red are hard to read. What cost frames comes first.
        foreach (var (text, level) in SessionReport.Explain(r).OrderByDescending(x => x.level))
        {
            Piece(level == 2 ? "▲  " : level == 1 ? "●  " : "✓  ", level == 2 ? Theme.Hot : level == 1 ? Theme.Warn : Theme.Good, plain);
            Line(text, level > 0 ? Dark.Text : Dark.Dim);
        }
        Line("", Dark.Text);

        Line("NUMBERS", Dark.Dim, true);
        Line($"CPU up to {r.MaxCpuTemp:0}°" + (r.MaxCpuClockMHz > 0 ? $" at {r.MaxCpuClockMHz / 1000:0.00} GHz" : "") +
             $" · GPU up to {r.MaxGpuTemp:0}° · {r.AvgGpuLoad:0}% GPU load · {r.PeakVramMB / 1024:0.0} GB video memory at peak", Dark.Text);
        if (r.Cpu.Length > 0 || r.Gpu.Length > 0) Line("Played on " + string.Join(" · ", new[] { r.Cpu, r.Gpu }.Where(x => x.Length > 0)), Dark.Dim);
        if (r.AvgPing > 0) Line($"Ping {r.AvgPing:0} ms average, {r.MaxPing:0} ms worst, {r.PingLoss:0.#}% lost", Dark.Text);
        Line("", Dark.Text);

        Line("TIMELINE", Dark.Dim, true);
        if (r.Events.Count == 0)
            Line("Nothing notable was recorded: no alerts, throttling or Windows errors. (Sessions from before this update have no timeline.)", Dark.Dim);
        foreach (string e in r.Events)
        {
            var m = ReportHead.Parse(e);
            if (m.Text.Length > 0) Piece(e[..e.IndexOf(' ')].PadLeft(6) + "   ", Dark.Dim, plain);
            Line(m.Text.Length > 0 ? m.Text : e, m.Kind == 2 ? Theme.Hot : m.Kind == 1 ? Theme.Warn : Theme.Soft);
        }

        box.SelectionStart = 0;
        Controls.Add(head);
        pad.BringToFront();

        if (!Recording.Has(r.Start)) return;
        var bar = new Panel { Dock = DockStyle.Bottom, Height = 48 };
        var play = new Button { Text = "Stutter replay…", Left = 8, Top = 8, Width = 180, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        play.FlatAppearance.BorderSize = 0;
        play.Click += (_, _) => new ReplayForm(new() { r }, r).Show();
        bar.Controls.Add(play);
        Controls.Add(bar);
        pad.BringToFront();
    }
}
