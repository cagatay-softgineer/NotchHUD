using System.Drawing.Drawing2D;

namespace NotchHUD;

/// <summary>NotchHUD's own benchmark, the results so far, and how other PCs do.</summary>
sealed class BenchForm : Form
{
    readonly Config _config;
    readonly string _cpu, _gpu;
    readonly float _ram;
    readonly Func<string> _busy;
    readonly bool _sample;
    readonly Button _run, _share, _what, _forget, _remove;
    readonly List<Friend>? _sampleFriends;
    readonly CheckBox _games, _list;
    readonly Label _status, _note;
    readonly Board _board;
    readonly ListView _old, _others;
    CancellationTokenSource? _stop;
    Others? _all;

    /// <param name="busy">Why the benchmark should wait, such as a running game; "" when it can start.</param>
    public BenchForm(Config config, string cpu, string gpu, float ramGB, Func<string> busy, (List<BenchResult> results, Others others)? sample = null, List<Friend>? friends = null)
    {
        (_config, _cpu, _gpu, _ram, _busy, _sample, _all) = (config, cpu, gpu, ramGB, busy, sample != null, sample?.others);
        _sampleFriends = friends;
        Dark.Apply(this, "Benchmark: this PC and others", new Size(1180, 800));
        MinimumSize = new Size(940, 640);
        var top = new Panel { Dock = DockStyle.Top, Width = 1180, Height = 98 };
        Button Push(Panel p, string text, int x, int y, int w, Action click)
        {
            var b = new Button { Text = text, Left = x, Top = y, Width = w, Height = 34, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (_, _) => click();
            p.Controls.Add(b);
            return b;
        }
        _run = Push(top, "Start the benchmark", 16, 14, 190, Run);
        _run.Font = new Font("Segoe UI Semibold", 10.5f);
        _status = new Label { Left = 222, Top = 12, Width = 930, Height = 40, Font = new Font("Segoe UI", 10.5f), TextAlign = ContentAlignment.MiddleLeft, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top };
        _note = new Label { Left = 18, Top = 58, Width = 1140, Height = 34, ForeColor = Dark.Dim, Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top, Text = "The same work on every PC, about 20 seconds: processor, memory, graphics card and drive. It measures the parts, not a game. Close other programs first. 1000 points in every part is the PC NotchHUD was written on: Ryzen 7 9800X3D with a Radeon RX 570." };
        top.Controls.Add(_status);
        top.Controls.Add(_note);

        _board = new Board { Dock = DockStyle.Top, Height = 330 };
        var foot = new Panel { Dock = DockStyle.Bottom, Width = 1180, Height = 140 };
        Push(foot, "Copy my result", 16, 10, 170, CopyMine);
        Push(foot, "Add a friend's result", 196, 10, 190, AddFriend);
        _remove = Push(foot, "Remove", 396, 10, 110, RemoveFriend);
        _remove.Enabled = false;
        foot.Controls.Add(new Label { Left = 522, Top = 8, Width = 636, Height = 38, ForeColor = Dark.Dim, TextAlign = ContentAlignment.MiddleLeft, Text = "Compare with friends: send them your result, copy theirs and add it. Choose a line in the list to see it next to yours." });
        _share = Push(foot, "Share my results", 16, 54, 170, Share);
        _what = Push(foot, "What is sent?", 196, 54, 140, What);
        _forget = Push(foot, "Delete what I sent", 346, 54, 160, Forget);
        _games = new CheckBox { Left = 522, Top = 48, Width = 620, Checked = config.ShareGames, Text = "Also the average FPS of games in NotchHUD's list" };
        _games.CheckedChanged += (_, _) => { _config.ShareGames = _games.Checked; _config.Save(); };
        foot.Controls.Add(_games);
        _list = new CheckBox { Left = 522, Top = 72, Width = 620, Checked = config.ShareList, Text = "Show this PC in the public list on notchhud.dreamywizards.com" };
        _list.CheckedChanged += (_, _) => { _config.ShareList = _list.Checked; _config.Save(); };
        foot.Controls.Add(_list);
        foot.Controls.Add(new Label { Left = 18, Top = 98, Width = 1140, Height = 36, ForeColor = Dark.Dim, Text = "Shared under a random number: no name, no address, no times. Only sent when you press the button. The public list on the website shows this PC's parts, memory size and scores. Without the tick this PC only counts in groups of three or more." });

        _old = List(("When", 124), ("Total", 54), ("Graphics card", 96), ("One core", 72), ("All cores", 72), ("Memory", 66), ("Drive", 56), ("Parts", 170));
        _old.Dock = DockStyle.Fill;
        _old.MultiSelect = false;
        _old.SelectedIndexChanged += (_, _) => Choose();
        _others = List(("Game", 180), ("You", 50), ("Same card", 90), ("Everyone", 80));
        _others.Dock = DockStyle.Right;
        _others.Width = 420;
        var middle = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 0) };
        middle.Controls.Add(_old);
        middle.Controls.Add(_others);
        _old.BringToFront();
        Controls.Add(middle);
        Controls.Add(foot);
        Controls.Add(_board);
        Controls.Add(top);
        middle.BringToFront();

        Fill(sample?.results ?? Bench.All());
        bool open = Community.Url(config).Length > 0 || _sample;
        Open(open);
        if (!open)
        {
            _status.Text = NotOpen;
            // The address comes with the game list, which arrives half a minute after the start: maybe while this window is open.
            _wait = new System.Windows.Forms.Timer { Interval = 1000, Enabled = true };
            _wait.Tick += async (_, _) =>
            {
                if (Community.Url(_config).Length == 0) return;
                _wait.Stop();
                if (_status.Text == L.T(NotOpen) || _status.Text == NotOpen) _status.Text = "";
                Open(true);
                await Ask();
            };
        }
        else if (!_sample) Load += async (_, _) => await Ask();
        FormClosed += (_, _) => { _stop?.Cancel(); _wait?.Dispose(); };
    }

    const string NotOpen = "Compare with friends below. Comparing with everyone starts once the NotchHUD server is open.";
    readonly System.Windows.Forms.Timer? _wait;

    void Open(bool open)
    {
        _share.Enabled = _what.Enabled = _games.Enabled = open;
        _forget.Enabled = open && _config.ShareId.Length > 0;
    }

    static ListView List(params (string name, int width)[] columns)
    {
        var l = new ListView { View = System.Windows.Forms.View.Details, FullRowSelect = true, ShowItemToolTips = true, BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable };
        foreach (var (name, width) in columns) l.Columns.Add(name, width);
        return l;
    }

    BenchResult? Last => (_sample ? _shown : Bench.All()).LastOrDefault(r => History.SameParts(new SessionRecord { Cpu = r.Cpu, Gpu = r.Gpu }, _cpu, _gpu));
    List<BenchResult> _shown = new();

    void Fill(List<BenchResult> all)
    {
        _shown = all;
        _old.Items.Clear();
        // Names and parts of others are shown as they are, not translated.
        foreach (var f in (_sampleFriends ?? Friends.All()).OrderByDescending(f => f.Result.Total))
        {
            var r = f.Result;
            _old.Items.Add(new System.Windows.Forms.ListViewItem(new[] { f.Name, $"{r.Total}", Score(r.Graphics), Score(r.Single), Score(r.Multi), Score(r.Memory), Score(r.Drive), $"{r.Gpu} · {r.Cpu}" }) { Tag = f, ForeColor = Theme.Get("Ice").Accent2, ToolTipText = $"{r.Gpu}\n{r.Cpu}\n{r.RamGB} GB" });
        }
        foreach (var r in all.AsEnumerable().Reverse())
            _old.Items.Add(new ListViewItem(new[] { r.At.ToString("yyyy-MM-dd HH:mm"), $"{r.Total}", r.Graphics > 0 ? $"{r.Graphics}" : "–", $"{r.Single}", $"{r.Multi}", $"{r.Memory}", r.Drive > 0 ? $"{r.Drive}" : "–", $"{r.Gpu} · {r.Cpu}" })
            { ToolTipText = $"Copying {r.CopyGBs:0} GB/s · finding {r.LatencyNs:0} ns · reading {r.ReadMBs:0} MB/s · small pieces {r.RandomMBs:0} MB/s" + (r.Remark.Length > 0 ? "\n" + r.Remark : "") });
        if (all.Count == 0) _old.Items.Add(new ListViewItem(new[] { "No results yet", "", "", "", "", "", "", "" }) { ForeColor = Dark.Dim });
        _board.Show(all.LastOrDefault(), all.Count > 1 ? all[^2] : null, _all);
        FillGames();
    }

    static string Score(int v) => v > 0 ? $"{v}" : "–";

    void Choose()
    {
        var f = _old.SelectedItems.Count > 0 ? _old.SelectedItems[0].Tag as Friend : null;
        _remove.Enabled = f != null;
        _board.Against(f);
    }

    void CopyMine()
    {
        if (Last is not { } r) { _status.Text = "Run the benchmark first"; return; }
        try { Clipboard.SetText(Friends.Code(r)); _status.Text = "Copied. Paste it to a friend: it holds your parts and scores, nothing else"; }
        catch (System.Runtime.InteropServices.ExternalException) { _status.Text = "The clipboard is busy"; }
    }

    void AddFriend()
    {
        string text;
        try { text = Clipboard.GetText(); }
        catch (System.Runtime.InteropServices.ExternalException) { _status.Text = "The clipboard is busy"; return; }
        if (Friends.Read(text, out string why) is not { } r) { _status.Text = why; return; }
        if (Prompt.Ask(this, "Add a friend's result", "Whose PC is it?", r.Gpu) is { } name && name.Trim().Length > 0) Add(name, r);
    }

    internal void Add(string name, BenchResult r)
    {
        Friends.Keep(name, r);
        Fill(Bench.All());
        foreach (System.Windows.Forms.ListViewItem i in _old.Items) if (i.Tag is Friend f && ReferenceEquals(f.Result, r)) { i.Selected = true; i.EnsureVisible(); }
        Choose();
    }

    void RemoveFriend()
    {
        if (_old.SelectedItems.Count == 0 || _old.SelectedItems[0].Tag is not Friend f) return;
        Friends.Remove(f.Name);
        Fill(Bench.All());
        Choose();
    }

    /// <summary>Chooses the first friend, for the pictures.</summary>
    internal void ChooseFirst() { if (_old.Items.Count > 0) { _old.Items[0].Selected = true; Choose(); } }

    void FillGames()
    {
        _others.Items.Clear();
        var mine = History.All().Where(r => r.Kind == "session" && r.Seconds >= 300 && r.Avg > 0).GroupBy(r => GameList.Current.ByExe(r.Exe)?.Name ?? "").ToDictionary(g => g.Key, g => g.OrderBy(r => r.Start).TakeLast(8).Average(r => r.Avg));
        foreach (var (game, (all, same)) in _all?.Games ?? new())
            _others.Items.Add(new ListViewItem(new[] { game, mine.TryGetValue(game, out float v) ? $"{v:0}" : _sample ? "84" : "–", same != null ? $"{same.P50:0}" : "–", $"{all.P50:0}" }) { ToolTipText = $"{all.N} PCs. Half of them get {all.P25:0} to {all.P75:0} FPS" });
        if (_others.Items.Count == 0) _others.Items.Add(new ListViewItem(new[] { "No games to compare yet", "", "", "" }) { ForeColor = Dark.Dim });
    }

    async void Run()
    {
        if (_stop != null) { _stop.Cancel(); return; }
        if (_busy() is { Length: > 0 } why) { _status.Text = why; return; }
        _stop = new CancellationTokenSource();
        var stop = _stop.Token;
        _run.Text = "Stop";
        try
        {
            // Threads of its own: the work must not wait for others, nor hold up the window.
            var done = new TaskCompletionSource<BenchResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            new Thread(() =>
            {
                try
                {
                    done.SetResult(Bench.Run(_cpu, _gpu, _ram, (part, share) => { try { BeginInvoke(() => { if (part.Length > 0) _status.Text = $"Measuring: {part}"; _board.Progress = share; _board.Invalidate(); }); } catch (InvalidOperationException) { } }, stop));
                }
                catch (Exception ex) { done.SetException(ex); }
            }) { IsBackground = true, Name = "benchmark" }.Start();
            var r = await done.Task;
            Bench.Keep(r);
            if (IsDisposed) return;
            _status.Text = $"{r.Total} points" + (r.Remark.Length > 0 ? ". " + r.Remark : "");
            Fill(Bench.All());
        }
        catch (OperationCanceledException) { if (!IsDisposed) _status.Text = "Stopped"; }
        catch (Exception ex) { Log.Write("benchmark: " + ex); if (!IsDisposed) _status.Text = "The benchmark failed. log.txt has the details"; }
        finally
        {
            _stop = null;
            if (!IsDisposed) { _run.Text = "Start the benchmark"; _board.Progress = 0; _board.Invalidate(); }
        }
    }

    async Task Ask()
    {
        try
        {
            _all = await Community.Ask(Community.Url(_config), _cpu, _gpu, History.Snapshot().Select(r => GameList.Current.ByExe(r.Exe)?.Name ?? "").Where(n => n.Length > 0).Distinct());
            if (IsDisposed) return;
            if (_status.Text.Length == 0) _status.Text = _all.Count.TryGetValue("all", out int n) ? $"Compared with {n} other PCs" : "Too few PCs have shared their results yet";
            Fill(Bench.All());
        }
        catch (Exception ex) { Log.Write("community: " + ex.Message); if (!IsDisposed && _status.Text.Length == 0) _status.Text = "The results of others cannot be reached at the moment"; }
    }

    System.Text.Json.Nodes.JsonObject Message(bool keep)
    {
        string id = _config.ShareId.Length > 0 ? _config.ShareId : PhoneServer.NewKey() + PhoneServer.NewKey();
        if (keep && _config.ShareId.Length == 0) { _config.ShareId = id; _config.Save(); }
        return Community.Message(id, Last, _games.Checked ? History.Snapshot() : null, _cpu, _gpu, _ram, _list.Checked);
    }

    void What()
    {
        using var f = new Form();
        Dark.Apply(f, "This is all that is sent", new Size(640, 560));
        f.Controls.Add(new System.Windows.Forms.TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 10f), Text = Message(false).ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Replace("\n", "\r\n").Replace("\r\r", "\r") });
        f.ShowDialog(this);
    }

    async void Share()
    {
        var m = Message(true);
        if (m["bench"] == null && m["games"] == null) { _status.Text = "Run the benchmark first"; return; }
        _share.Enabled = false;
        string trouble = await Community.Send(Community.Url(_config), m);
        if (IsDisposed) return;
        _share.Enabled = _forget.Enabled = true;
        _status.Text = trouble.Length > 0 ? trouble : "Shared. Thank you!";
        if (trouble.Length == 0) await Ask();
    }

    async void Forget()
    {
        if (MessageBox.Show(this, "Delete everything this PC has sent from the server?", "Delete what I sent", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string trouble = await Community.Forget(Community.Url(_config), _config.ShareId);
        if (IsDisposed) return;
        if (trouble.Length == 0) { _config.ShareId = ""; _config.Save(); _forget.Enabled = false; }
        _status.Text = trouble.Length > 0 ? trouble : "Everything this PC sent is deleted";
    }

    /// <summary>One bar for each part, with marks for the last run and for others.</summary>
    sealed class Board : Control
    {
        static readonly string[] Keys = { "graphics", "single", "multi", "memory", "drive" };
        static readonly ThemeSpec T = Theme.Get("Ice");
        BenchResult? _now, _before;
        Others? _others;
        public float Progress;
        Friend? _friend;
        public void Against(Friend? f) { _friend = f; Invalidate(); }

        public Board() { DoubleBuffered = true; ResizeRedraw = true; }
        public void Show(BenchResult? now, BenchResult? before, Others? others) { (_now, _before, _others) = (now, before, others); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Dark.Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            float k = DeviceDpi / 96f;
            using var pen = new Pencil(g, T);
            if (Progress > 0) { pen.Fill(Color.FromArgb(40, 255, 255, 255), new RectangleF(18 * k, 4 * k, Width - 36 * k, 5 * k), 2 * k); pen.Fill(T.Accent, new RectangleF(18 * k, 4 * k, (Width - 36 * k) * Progress, 5 * k), 2 * k); }
            float left = 18 * k;
            float w = pen.Say(_now is { Total: > 0 } ? $"{_now.Total}" : "–", pen.Number(74 * k), Dark.Text, left, 96 * k);
            pen.Say("points for games", pen.Body(15 * k), Dark.Dim, left, 122 * k);
            if (_now != null && _before is { Total: > 0 }) { float d = (_now.Total / (float)_before.Total - 1) * 100; pen.Say(Math.Abs(d) < 1.5f ? "Same as the last run" : $"{(d > 0 ? "+" : "−")}{Math.Abs(d):0}% against the last run", pen.Strong(15 * k), Math.Abs(d) < 1.5f ? Dark.Dim : d > 0 ? Theme.Good : Theme.Warn, left, 148 * k); }
            float x = Math.Max(left + w, 250 * k) + 30 * k, right = Width - 90 * k, name = 130 * k, row = (Height - 50 * k) / 5;
            var other = _friend?.Result;
            var spread = other != null ? null : _others?.Groups.GetValueOrDefault("gpu") ?? _others?.Groups.GetValueOrDefault("all");
            bool card = _others?.Groups.ContainsKey("gpu") == true;
            float most = 1000;
            for (int i = 0; i < 5; i++) most = Math.Max(most, Math.Max(_now != null ? BenchResult.Parts[i].Get(_now) : 0, Math.Max(other != null ? BenchResult.Parts[i].Get(other) : 0, spread?.GetValueOrDefault(Keys[i])?.P90 ?? 0)));
            most *= 1.05f;
            for (int i = 0; i < 5; i++)
            {
                var (title, about, get) = BenchResult.Parts[i];
                float y = 18 * k + i * row, bx = x + name, bw = right - bx, at = y + row * 0.30f;
                pen.Say(title, pen.Strong(15 * k), Dark.Text, x, at + 6 * k);
                pen.Fill(Color.FromArgb(26, 255, 255, 255), new RectangleF(bx, at - 8 * k, bw, 16 * k), 4 * k);
                int v = _now != null ? get(_now) : 0;
                if (v > 0) pen.Fill(T.Accent, new RectangleF(bx, at - 8 * k, Math.Max(4, bw * v / most), 16 * k), 4 * k);
                if (spread?.GetValueOrDefault(Keys[i]) is { } s)
                {
                    using var b = new SolidBrush(Color.FromArgb(130, T.Accent2));
                    g.FillRectangle(b, bx + bw * s.P25 / most, at + 10 * k, Math.Max(2, bw * (s.P75 - s.P25) / most), 4 * k);
                    using var m = new SolidBrush(Color.White);
                    g.FillRectangle(m, bx + bw * s.P50 / most - k, at - 11 * k, 2 * k, 27 * k);
                }
                pen.Say(v > 0 ? $"{v}" : "–", pen.Number(20 * k), Dark.Text, right + 12 * k, at + 7 * k);
                if (other != null && get(other) is > 0 and var o)
                {
                    using var m = new SolidBrush(Color.White);
                    g.FillRectangle(m, bx + bw * o / most - k, at - 11 * k, 2 * k, 27 * k);
                    pen.Say(v > 0 ? $"{o} ({(v == o ? "" : v > o ? "+" : "−")}{Math.Abs(v / (float)o - 1) * 100:0}%)" : $"{o}", pen.Body(12.5f * k), Dark.Dim, right + 12 * k, at + 27 * k);
                }
                pen.Say(about, pen.Body(12.5f * k), Dark.Dim, bx, at + 30 * k, 0, bw);
            }
            if (_friend != null) pen.Say(L.T("White line and small numbers: {0}, {1} points").Replace("{0}", _friend.Name).Replace("{1}", $"{other!.Total}"), pen.Body(13 * k), Dark.Dim, x, Height - 10 * k, 0, Width - x);
            if (spread != null) pen.Say($"White line: the middle of {_others!.Count[card ? "gpu" : "all"]} PCs{(card ? " with your graphics card" : "")}. Violet: the middle half of them", pen.Body(13 * k), Dark.Dim, x, Height - 10 * k, 0, Width - x);
        }
    }
}
