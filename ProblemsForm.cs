using System.Diagnostics;

namespace NotchHUD;

/// <summary>
/// Problems and fixes: what went wrong on this PC, why, and what to do about it. Can also list
/// everything NotchHUD knows how to explain.
/// </summary>
sealed class ProblemsForm : Form
{
    readonly ListView _list;
    readonly RichTextBox _text;
    readonly LinkLabel _link;
    readonly Label _summary;
    readonly CheckBox _all;
    readonly Button _copy;
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 2000 };
    readonly List<Problem>? _sample;
    string _shown = "\n";

    /// <param name="sample">Sample problems for a preview; null shows the real ones.</param>
    public ProblemsForm(List<Problem>? sample = null)
    {
        _sample = sample;
        Dark.Apply(this, "Problems and fixes", new Size(1040, 680));
        MinimumSize = new Size(720, 460);

        _summary = new Label { Dock = DockStyle.Top, Height = 50, Padding = new Padding(14, 12, 0, 0), Font = new Font("Segoe UI Semibold", 11f) };
        _list = new ListView
        {
            OwnWidths = true,
            Dock = DockStyle.Fill, View = System.Windows.Forms.View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, ShowItemToolTips = true,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };
        foreach (string name in new[] { "Last seen", "What happened", "Where", "Times" }) _list.Columns.Add(name, 100);
        _list.SelectedIndexChanged += (_, _) => ShowSelected();
        _list.Resize += (_, _) => Fit();

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 330, Padding = new Padding(16, 12, 12, 8), BackColor = Dark.Field };
        _text = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Dark.Field, ForeColor = Dark.Text, DetectUrls = false, TabStop = false };
        var bar = new Panel { Dock = DockStyle.Bottom, Height = 36 };
        _link = new LinkLabel { Left = 0, Top = 9, AutoSize = true, LinkColor = Dark.Link, ActiveLinkColor = Color.White, Visible = false };
        _link.LinkClicked += (_, _) => Open(_link.Tag as string);
        _copy = new Button { Text = "Copy", Width = 90, Height = 29, Top = 4, Anchor = AnchorStyles.Top | AnchorStyles.Right, FlatStyle = FlatStyle.Flat, BackColor = Dark.Back, ForeColor = Dark.Text };
        _copy.FlatAppearance.BorderColor = Dark.Edge;
        _copy.Click += (_, _) => CopyText();
        bar.Controls.Add(_link);
        bar.Controls.Add(_copy);
        bar.Resize += (_, _) => _copy.Left = bar.Width - _copy.Width - 4;
        bottom.Controls.Add(_text);
        bottom.Controls.Add(bar);

        _all = new CheckBox { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(14, 0, 0, 0), ForeColor = Dark.Dim, Text = "Show everything NotchHUD can explain, not only what happened here" };
        _all.CheckedChanged += (_, _) => { _shown = "\n"; Fill(); };

        Controls.Add(_list);
        Controls.Add(_all);
        Controls.Add(bottom);
        Controls.Add(_summary);
        _list.BringToFront();

        Fill();
        _timer.Tick += (_, _) => Fill();
        _timer.Start();
        Activated += (_, _) => { if (_sample == null) Problems.MarkRead(); };
        FormClosed += (_, _) => { if (_sample == null) Problems.MarkRead(); };
        Disposed += (_, _) => _timer.Dispose(); // also when it is thrown away without being closed
    }

    void Fit()
    {
        int w = _list.ClientSize.Width;
        _list.Columns[0].Width = LogicalToDeviceUnits(120);
        _list.Columns[2].Width = LogicalToDeviceUnits(220);
        _list.Columns[3].Width = LogicalToDeviceUnits(60);
        _list.Columns[1].Width = Math.Max(200, w - LogicalToDeviceUnits(400));
    }

    static string When(DateTime t) => t.Date == DateTime.Today ? t.ToString("HH:mm") : Dark.When(t);

    void Fill()
    {
        var problems = _sample ?? Problems.Snapshot();
        // Redrawn only when something changed, so reading and scrolling are not disturbed.
        string now = _all.Checked + string.Join("\n", problems.Select(p => $"{p.Id}{p.What}{p.Count}{p.Solved}{p.Last.Ticks}"));
        if (now == _shown) return;
        _shown = now;

        string selected = SelectedKey();
        _list.BeginUpdate();
        _list.Items.Clear();
        if (_all.Checked)
            foreach (var h in Guide.All)
                _list.Items.Add(new ListViewItem(new[] { "", h.Title, h.Group, "" }) { Tag = h });
        else
            foreach (var p in problems)
                _list.Items.Add(new ListViewItem(new[]
                {
                    p.Lasting && !p.Solved ? "now" : When(p.Last),
                    p.What + (p.Solved ? "  (solved)" : ""),
                    p.Game.Length > 0 ? p.Game : p.Help?.Group ?? "", p.Count > 1 ? p.Count.ToString() : "",
                })
                {
                    Tag = p, ToolTipText = p.What,
                    ForeColor = p.Solved || p.Level == 0 ? Dark.Dim : p.Level == 2 ? Theme.Hot : Theme.Warn,
                });
        _list.EndUpdate();
        Fit();

        int open = problems.Count(p => p.Lasting && p.Open), past = problems.Count(p => !p.Lasting);
        static string S(int n, string one) => $"{n} {one}{(n == 1 ? "" : "s")}";
        _summary.Text = open > 0 ? $"{S(open, "problem")} now" + (past > 0 ? $", {past} more earlier" : "")
            : past > 0 ? $"Nothing wrong right now. {S(past, "problem")} earlier" : "No problems since NotchHUD started";
        _summary.ForeColor = problems.Any(p => p.Lasting && p.Open && p.Level == 2) ? Theme.Hot : open > 0 ? Theme.Warn : Theme.Good;

        foreach (ListViewItem item in _list.Items)
            if (KeyOf(item.Tag) == selected) { item.Selected = true; item.EnsureVisible(); return; }
        if (_list.Items.Count > 0) _list.Items[0].Selected = true;
        else ShowSelected();
    }

    static string KeyOf(object? tag) => tag switch { Problem p => p.Id + p.First.Ticks, Help h => h.Id, _ => "" };
    string SelectedKey() => _list.SelectedItems.Count > 0 ? KeyOf(_list.SelectedItems[0].Tag) : "";

    /// <summary>Selects the newest entry about something; shows its explanation from the guide when it has not happened.</summary>
    public void Select(string id)
    {
        if (Guide.Find(id) is not { } help) return;
        if (Pick(t => t is Problem p && p.Id == help.Id)) return;
        _all.Checked = true;
        Pick(t => t is Help h && h.Id == help.Id);

        bool Pick(Func<object?, bool> fits)
        {
            foreach (ListViewItem item in _list.Items)
                if (fits(item.Tag)) { item.Selected = true; item.EnsureVisible(); return true; }
            return false;
        }
    }

    void ShowSelected()
    {
        object? tag = _list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag : null;
        var help = (tag as Problem)?.Help ?? tag as Help;
        _text.Clear();
        _copy.Enabled = tag != null;
        _copy.Text = "Copy";
        _link.Visible = help is { Link.Length: > 0 };
        if (help != null) (_link.Text, _link.Tag) = (help.LinkText, help.Link);
        if (tag == null)
        {
            // An empty list between two fills is not worth flashing a text for.
            if (_list.Items.Count == 0) Line("When an alert, a Windows error or a problem in NotchHUD comes up, it is listed here with the reason and what to do.", Dark.Dim);
            return;
        }
        var p = tag as Problem;
        Line(p?.What ?? help!.Title, Dark.Text, 12f, true);
        if (p != null)
            Line((p.Lasting ? p.Solved ? $"Solved at {When(p.Last)}, began at {When(p.First)}" : $"Since {When(p.First)}" : p.Count > 1 ? $"{p.Count} times, last at {When(p.Last)}" : When(p.Last))
                 + (p.Game.Length > 0 ? " · " + p.Game : ""), Dark.Dim, 9f);
        Line("", Dark.Text, 5f);
        Line("WHY", Dark.Dim, 8.5f, true);
        Line(p?.WhyText ?? help!.Why, Dark.Text);
        Line("", Dark.Text, 5f);
        Line("HOW TO FIX IT", Dark.Dim, 8.5f, true);
        var fix = p?.FixText ?? help!.Fix;
        for (int i = 0; i < fix.Length; i++) Line($"{i + 1}.  {fix[i]}", Dark.Text);
        _text.SelectionStart = 0;
        _text.ScrollToCaret();
    }

    void Line(string text, Color color, float size = 10f, bool bold = false)
    {
        _text.SelectionStart = _text.TextLength;
        _text.SelectionColor = color;
        _text.SelectionFont = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size);
        _text.AppendText(L.T(text) + "\n");
    }

    void CopyText()
    {
        // Another program can hold the clipboard for a moment.
        try { Clipboard.SetText(_text.Text.Replace("\n", "\r\n")); }
        catch (System.Runtime.InteropServices.ExternalException) { _copy.Text = "Try again"; return; }
        _copy.Text = "Copied";
    }

    internal string Reading => _text.Text;

    static void Open(string? target)
    {
        if (string.IsNullOrEmpty(target)) return;
        try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        catch (Exception ex) { Log.Write("open failed: " + ex.Message); }
    }
}
