using System.Diagnostics;

namespace NotchHUD;

/// <summary>Every game found on this PC, how it is set, and what would suit the hardware better.</summary>
sealed class GamesForm : Form
{
    sealed record Row(FoundGame Game, GameSettings? Settings, GameAdvice Advice);
    internal sealed record AppRow(AppInfo App, List<AppRecord> Used, ObsEncoder? Obs);

    readonly Config _config;
    readonly Rig _rig;
    readonly Action _changed;
    readonly ListView _games, _list;
    readonly Label _title, _verdict, _basis, _facts, _goalLabel;
    readonly ComboBox _goal;
    readonly Button _copy, _open, _apply, _undo;
    string _refusal = "", _note = "";
    readonly List<SessionRecord> _history;
    List<Row> _rows = new();
    List<AppRow> _apps = new();
    readonly (string key, string name) _first;
    readonly bool _sample;
    bool _filling, _ready;

    /// <param name="first">The game to select: the one that runs.</param>
    /// <param name="sample">Made-up games for a preview; null looks at this PC.</param>
    public GamesForm(Config config, Rig rig, (string key, string name) first, Action changed, List<(FoundGame, GameSettings?)>? sample = null, List<SessionRecord>? history = null, List<AppRow>? sampleApps = null)
    {
        (_config, _rig, _first, _changed, _sample) = (config, rig, first, changed, sample != null);
        _history = history ?? History.Snapshot();
        Dark.Apply(this, "Games and settings", new Size(1240, 760));
        MinimumSize = new Size(900, 520);

        var left = new Panel { Dock = DockStyle.Left, Width = 380, Padding = new Padding(12, 12, 0, 12) };
        _games = Make();
        _games.Dock = DockStyle.Fill;
        _games.HeaderStyle = ColumnHeaderStyle.None;
        _games.HideSelection = false;
        _games.MultiSelect = false;
        _games.Columns.Add("", 230);
        _games.Columns.Add("", 110);
        _games.SelectedIndexChanged += (_, _) => { if (_filling) return; if (SelectedApp is { } app) ShowApp(app); else Show(Selected); };
        left.Controls.Add(_games);

        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 16, 12) };
        _title = new Label { Dock = DockStyle.Top, Height = 36, Font = new Font("Segoe UI Semibold", 15f), AutoEllipsis = true, Text = "Looking for your games…" };
        _verdict = new Label { Dock = DockStyle.Top, Height = 30, Font = new Font("Segoe UI Semibold", 11f), AutoEllipsis = true };
        _basis = new Label { Dock = DockStyle.Top, Height = 26, ForeColor = Dark.Dim, AutoEllipsis = true };
        // In a narrow window the buttons go on in a second row.
        var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(0, 4, 0, 6) };
        _goalLabel = new Label { Text = "Goal for this game", Margin = new Padding(0, 9, 0, 0), Width = 130, ForeColor = Dark.Dim };
        bar.Controls.Add(_goalLabel);
        _goal = new ComboBox { Margin = new Padding(6, 5, 6, 0), Width = 220, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        SettingsForm.DarkCombo(_goal);
        _goal.Items.AddRange(new object[] { "Automatic", "Looks (60 FPS)", "Balanced (90 FPS)", $"FPS ({GameAdvisor.TargetFor("FPS", rig.Hz)}, your screen)" });
        _goal.SelectedIndexChanged += (_, _) => SetGoal();
        bar.Controls.Add(_goal);
        _copy = Button("Copy the list", 112);
        _copy.Click += (_, _) => { if ((Selected is { } r ? GameAdvisor.Text(r.Advice) : SelectedApp is { } a ? AppText(a) : "") is { Length: > 0 } text) try { Clipboard.SetText(text); _copy.Text = "Copied"; } catch { _copy.Text = "Clipboard is busy"; } };
        _open = Button("Show the file", 124);
        _open.Click += (_, _) => { if ((Selected?.Settings?.Files[0] ?? SelectedApp?.Obs?.File) is { } file) try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), $"/select,\"{file}\"") { UseShellExecute = true }); } catch { } };
        _apply = Dress.Primary(Button("Apply", 106));
        _apply.Click += (_, _) => Apply();
        _undo = Button("Undo", 92);
        _undo.Click += (_, _) => Undo();
        bar.Controls.AddRange(new Control[] { _copy, _open, _apply, _undo });
        _facts = new Label { Dock = DockStyle.Bottom, Height = 150, ForeColor = Dark.Dim, Padding = new Padding(0, 10, 0, 0) };
        _list = Make();
        _list.Dock = DockStyle.Fill;
        _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        _list.Columns.Add("Setting", 190);
        _list.Columns.Add("Now", 130);
        _list.Columns.Add("Recommended", 140);
        _list.Columns.Add("Why", 320);
        _list.Resize += (_, _) => Fit();
        // While Windows builds the list, both are raised for rows that are not all there yet. Shown catches up.
        _list.ItemCheck += (_, e) => { if (_ready && !_filling && _list.Items[e.Index] is { } row && row.Tag is not SettingAdvice) e.NewValue = CheckState.Unchecked; };
        _list.ItemChecked += (_, _) => { if (_ready && !_filling) Ticked(); };
        Shown += (_, _) => { _ready = true; Ticked(); };
        right.Controls.Add(_list);
        right.Controls.Add(_facts);
        right.Controls.Add(bar);
        right.Controls.Add(_basis);
        right.Controls.Add(_verdict);
        right.Controls.Add(_title);
        _list.BringToFront();
        Controls.Add(right);
        Controls.Add(left);
        right.BringToFront();

        if (sample != null) { _apps = sampleApps ?? new(); Fill(sample.Select(Judge).ToList()); return; }
        Load += async (_, _) =>
        {
            try
            {
                var rows = await Task.Run(() => GameLibrary.All(fresh: true).Select(g => Judge((g, GameLibrary.Read(g)))).ToList());
                _apps = await Task.Run(FindApps);
                if (!IsDisposed) Fill(rows);
            }
            catch (Exception ex)
            {
                Log.Write("Games window: " + ex);
                if (!IsDisposed) _title.Text = "Your games could not be read. log.txt has the details";
            }
        };
    }

    static ListView Make() => new()
    {
        OwnWidths = true,
        View = System.Windows.Forms.View.Details, FullRowSelect = true, ShowItemToolTips = true,
        BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None,
    };

    static Button Button(string text, int w)
    {
        var b = new Button { Text = text, Margin = new Padding(6, 3, 0, 3), Width = w, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    Row Judge((FoundGame game, GameSettings? settings) x)
    {
        string goal;
        lock (_config.GameGoals) goal = _config.GameGoals.GetValueOrDefault(NotchWindow.GoalKey(x.game), _config.Goal);
        return new Row(x.game, x.settings, GameAdvisor.For(x.game, x.settings, _rig, _history, goal));
    }

    Row? Selected => _games.SelectedItems.Count > 0 ? _games.SelectedItems[0].Tag as Row : null;
    AppRow? SelectedApp => _games.SelectedItems.Count > 0 ? _games.SelectedItems[0].Tag as AppRow : null;

    static string Short(GameAdvice a) => a.Todo.Count() is > 0 and var n ? $"{n} to change" : a.Measured ? "fine" : a.Known ? "read" : "";

    void Fill(List<Row> rows)
    {
        // What was played last comes first; games that never ran follow by name.
        DateTime Last(Row r) => _history.Where(h => GameAdvisor.Mine(h, r.Game)).Select(h => h.Start).DefaultIfEmpty(DateTime.MinValue).Max();
        _rows = rows.OrderByDescending(Last).ThenBy(r => r.Game.Name).ToList();
        _filling = true;
        _games.BeginUpdate();
        _games.Items.Clear();
        foreach (var r in _rows)
            _games.Items.Add(new ListViewItem(new[] { r.Game.Name, Short(r.Advice) }) { Tag = r, ToolTipText = r.Advice.Verdict, ForeColor = r.Advice is { Measured: true, Level: > 0 } ? Theme.Get("Ice").Warn : Dark.Text });
        // Apps follow the games, those used last first.
        if (_apps.Count > 0)
        {
            _games.Items.Add(new ListViewItem(new[] { "APPS", "" }) { ForeColor = Dark.Dim, Font = new Font(_games.Font, FontStyle.Bold) });
            foreach (var a in _apps.OrderByDescending(a => a.Used.Select(u => u.Start).DefaultIfEmpty(DateTime.MinValue).Max()).ThenBy(a => a.App.Name))
            {
                int found = Apps.Findings(a.App, a.Used.TakeLast(10), a.Obs).Count;
                _games.Items.Add(new ListViewItem(new[] { a.App.Name, found > 0 ? $"{found} to check" : a.Used.Count > 0 ? "fine" : "" }) { Tag = a, ToolTipText = L.T(Apps.KindName(a.App.Kind)), ForeColor = found > 0 ? Theme.Get("Ice").Warn : Dark.Text });
            }
        }
        _games.EndUpdate();
        _filling = false;
        if (_rows.Count == 0 && _apps.Count > 0)
        {
            _games.Items[1].Selected = true;
            ShowApp((AppRow)_games.Items[1].Tag!);
            return;
        }
        if (_rows.Count == 0)
        {
            _title.Text = "No games found";
            _verdict.Text = "Games from Steam, Epic, Riot and Minecraft launchers are listed here, and every game you play once.";
            return;
        }
        int pick = Math.Max(0, _rows.FindIndex(r => string.Equals(r.Game.Key, _first.key, StringComparison.OrdinalIgnoreCase) && (_first.key != "Minecraft" || GameAdvisor.SameName(r.Game.Name, _first.name))));
        _games.Items[pick].Selected = true;
        _games.EnsureVisible(pick);
        Show(_rows[pick]);
    }

    void Show(Row? r)
    {
        if (r == null) return;
        var a = r.Advice;
        _goal.Visible = _goalLabel.Visible = true;
        _filling = true;
        string set = _config.GameGoals.GetValueOrDefault(NotchWindow.GoalKey(r.Game), _config.Goal);
        _goal.SelectedIndex = Math.Max(0, Array.IndexOf(GameAdvisor.Goals, set));
        _filling = false;
        _title.Text = r.Game.Name;
        _verdict.Text = a.Verdict;
        _verdict.ForeColor = a.Level > 0 ? Theme.Get("Ice").Warn : Theme.Get("Ice").Good;
        _basis.Text = a.Basis;
        _copy.Text = "Copy the list";
        _copy.Enabled = a.Items.Count > 0;
        _open.Enabled = r.Settings != null;
        _refusal = r.Settings == null ? "" : _sample ? "" : GameWriter.Refusal(r.Game);
        _filling = true;
        _list.BeginUpdate();
        _list.Items.Clear();
        _list.CheckBoxes = r.Settings != null && _refusal.Length == 0 && a.Todo.Any();
        foreach (var i in a.Items)
        {
            bool can = _list.CheckBoxes && (_sample ? i.Dir != 0 : GameWriter.Can(r.Game, r.Settings!, i));
            var row = new ListViewItem(new[] { i.Name, i.Now, i.Dir == 0 ? "" : i.Want, i.Dir != 0 && _list.CheckBoxes && !can ? i.Why + ". Change this one in the game's menu" : i.Why }) { ForeColor = i.Dir == 0 ? Dark.Dim : Dark.Text, ToolTipText = i.Why, Tag = can ? i : null };
            _list.Items.Add(row);
            row.Checked = can;
        }
        if (a.Items.Count == 0)
            _list.Items.Add(new ListViewItem(new[] { r.Game.Profile != null ? "Start the game once, then its settings file can be read" : "NotchHUD cannot read this game's settings", "", "", "" }) { ForeColor = Dark.Dim });
        _list.EndUpdate();
        _filling = false;
        Ticked();
        var last = _sample ? null : GameWriter.Last(NotchWindow.GoalKey(r.Game));
        _undo.Enabled = last != null;
        var facts = a.Effects.Concat(a.Facts).ToList();
        if (_note.Length > 0) facts.Insert(0, _note);
        _note = "";
        if (last != null) facts.Add($"Changed by NotchHUD on {Dark.When(last.At)}: {last.Text}. Undo takes it back");
        if (_refusal.Length > 0) facts.Add(_refusal);
        else if (_list.CheckBoxes) facts.Add("Apply changes what is ticked in the game's settings file. A copy of the file is kept, and Undo puts it back");
        _facts.Text = string.Join("\n", facts.Select(f => "•  " + f));
        _facts.Height = Math.Min(200, TextRenderer.MeasureText(_facts.Text, _facts.Font, new Size(Math.Max(200, _facts.Width), 0), TextFormatFlags.WordBreak).Height + 18);
        Fit();
    }

    bool _fitting;

    /// <summary>Columns as wide as the list. Setting one makes scroll bars come and go, which asks for this again.</summary>
    void Fit()
    {
        if (_fitting) return;
        _fitting = true;
        _list.BeginUpdate();
        try { Columns(); }
        finally { _list.EndUpdate(); _fitting = false; }
    }

    void Columns()
    {
        int w = _list.ClientSize.Width - 2;
        if (w < 200) return;
        if (_list.Items.Count == 1 && _list.Items[0].SubItems[1].Text.Length == 0 && _list.Items[0].SubItems[2].Text.Length == 0) { _list.Columns[0].Width = w; for (int i = 1; i < 4; i++) _list.Columns[i].Width = 0; return; }
        int a = w * 24 / 100, b = w * 16 / 100, c = w * 17 / 100;
        void Set(int i, int width) { if (_list.Columns[i].Width != width) _list.Columns[i].Width = width; }
        Set(0, a); Set(1, b); Set(2, c); Set(3, w - a - b - c);
        _games.Columns[1].Width = LogicalToDeviceUnits(110);
        _games.Columns[0].Width = _games.ClientSize.Width - _games.Columns[1].Width;
    }

    void Ticked()
    {
        int n = _list.CheckBoxes ? _list.Items.OfType<ListViewItem>().Count(i => i.Checked && i.Tag is SettingAdvice) : 0;
        _apply.Enabled = n > 0;
        _apply.Text = n > 0 ? $"Apply {n}" : "Apply";
    }

    void Apply()
    {
        if (Selected is not { } r || _sample) return;
        var wanted = _list.Items.OfType<ListViewItem>().Where(i => i.Checked).Select(i => i.Tag).OfType<SettingAdvice>().ToList();
        if (wanted.Count == 0) return;
        string list = string.Join("\n", wanted.Select(w => $"•  {w.Name}: {w.Now} → {w.Want}"));
        if (MessageBox.Show(this, $"Change this in the settings of {r.Game.Name}?\n\n{list}\n\nA copy of the file is kept. Undo in this window puts it back.", "Apply settings", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        var (done, trouble) = GameWriter.Apply(r.Game, wanted, DateTime.Now);
        if (done == null) MessageBox.Show(this, trouble + ".", "Nothing was changed", MessageBoxButtons.OK, MessageBoxIcon.Information);
        else _note = "Done. Play for five minutes and this window shows what it did to your FPS";
        Reload(r);
    }

    void Undo()
    {
        if (Selected is not { } r || GameWriter.Last(NotchWindow.GoalKey(r.Game)) is not { } last) return;
        if (MessageBox.Show(this, $"Put this back in {r.Game.Name}?\n\n{last.Text}", "Undo", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string trouble = GameWriter.Undo(last, r.Game);
        if (trouble.Length > 0 && trouble[0] != '|') MessageBox.Show(this, trouble + ".", "Not put back", MessageBoxButtons.OK, MessageBoxIcon.Information);
        else _note = "The settings are back as they were" + (trouble.Length > 1 ? ". " + trouble[1..] : "");
        Reload(r);
    }

    /// <summary>Reads a game's settings again and shows them.</summary>
    void Reload(Row r) => Swap(r, Judge((r.Game, GameLibrary.Read(r.Game))));

    void Swap(Row old, Row fresh)
    {
        var item = _games.SelectedItems[0];
        item.Tag = fresh;
        item.SubItems[1].Text = Short(fresh.Advice);
        _rows[_rows.IndexOf(old)] = fresh;
        Show(fresh);
        _changed();
    }

    void SetGoal()
    {
        if (_filling || Selected is not { } r) return;
        string goal = GameAdvisor.Goals[Math.Max(0, _goal.SelectedIndex)], key = NotchWindow.GoalKey(r.Game);
        lock (_config.GameGoals) if (goal == _config.Goal) _config.GameGoals.Remove(key); else _config.GameGoals[key] = goal;
        _config.Save();
        Swap(r, Judge((r.Game, r.Settings)));
    }

    internal int Listed => _games.Items.Count;

    // ------------------------------------------------------------ apps

    static List<AppRow> FindApps()
    {
        var used = AppHistory.Snapshot();
        var obs = GameList.Current.Apps.Any(a => a.Read == "obs") ? Apps.Obs() : null;
        return Apps.OnThisPc(used).Select(a => new AppRow(a, used.Where(u => u.Name == a.Name).OrderBy(u => u.Start).ToList(), a.Read == "obs" ? obs : null)).ToList();
    }

    /// <summary>The encoder of this PC's graphics card, as OBS Studio names it.</summary>
    internal static string HardwareEncoder(string gpu) =>
        gpu.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase) || gpu.Contains("GeForce", StringComparison.OrdinalIgnoreCase) ? "NVIDIA NVENC"
        : gpu.Contains("Radeon", StringComparison.OrdinalIgnoreCase) || gpu.Contains("AMD", StringComparison.OrdinalIgnoreCase) ? "AMD HW"
        : gpu.Contains("Intel", StringComparison.OrdinalIgnoreCase) || gpu.Contains("Arc", StringComparison.OrdinalIgnoreCase) ? "QuickSync" : "a hardware encoder";

    /// <summary>What an app's last ten sessions took on average, its settings and what was found.</summary>
    internal (List<string[]> rows, List<string> facts, List<AppFinding> found) AppSheet(AppRow a)
    {
        var rows = new List<string[]>();
        var last = a.Used.TakeLast(10).ToList();
        if (a.Obs is { } obs)
            rows.Add(new[] { "Encoder", obs.Name, obs.Hardware == false ? HardwareEncoder(_rig.Gpu) : "",
                obs.Hardware == false ? "The processor encodes, and games and the stream then share it" : obs.Hardware == true ? "The graphics card encodes" : "" });
        if (last.Count > 0)
        {
            float secs = Math.Max(1, last.Sum(r => r.Seconds));
            float Avg(Func<AppRecord, float> f) => last.Sum(r => f(r) * r.Seconds) / secs;
            var show = a.App.Show;
            if (show.Contains("gpu")) rows.Add(new[] { "Graphics card", $"{Avg(r => r.Gpu):0}% on average", "", "" });
            if (show.Contains("enc")) rows.Add(new[] { "Video encoder", $"{Avg(r => r.Enc):0}% on average", "", "" });
            if (show.Contains("dec")) rows.Add(new[] { "Video decoder", $"{Avg(r => r.Dec):0}% on average", "", "" });
            rows.Add(new[] { "Processor", $"{Avg(r => r.Cpu):0}% on average", "", "Of all cores together" });
            if (last.Max(r => r.VramPeakMB) is > 0 and var vram) rows.Add(new[] { "Video memory", $"{vram / 1024:0.0} GB at most", "", _rig.VramMB > 0 ? $"Of {_rig.VramMB / 1024:0} GB" : "" });
            if (last.Max(r => r.RamPeakMB) is > 0 and var ram) rows.Add(new[] { "Memory", $"{ram / 1024:0.0} GB at most", "", _rig.RamGB > 0 ? $"Of {_rig.RamGB:0} GB" : "" });
            if (last.Where(r => r.Fps > 0).ToList() is { Count: > 0 } drew) rows.Add(new[] { "FPS", $"{drew.Average(r => r.Fps):0} on average", "", "While it drew" });
        }
        var found = Apps.Findings(a.App, last, a.Obs);
        var facts = found.Select(f => L.T(f.Text) + (f.Tip.Length > 0 ? ". " + L.T(f.Tip.TrimEnd('.')) : "")).ToList();
        facts.AddRange(a.App.Tips.Where(t => found.All(f => f.Tip != t)).Select(t => L.T(t.TrimEnd('.'))));
        return (rows, facts, found);
    }

    static string AppText(AppRow a) => a.App.Name + "\n" + string.Join("\n",
        Apps.Findings(a.App, a.Used.TakeLast(10), a.Obs).Select(f => "•  " + L.T(f.Text) + (f.Tip.Length > 0 ? ". " + L.T(f.Tip.TrimEnd('.')) : ""))
            .Concat(a.App.Tips.Select(t => "•  " + L.T(t.TrimEnd('.')))));

    void ShowApp(AppRow a)
    {
        var (rows, facts, found) = AppSheet(a);
        _goal.Visible = _goalLabel.Visible = false;
        _title.Text = a.App.Name;
        _verdict.Text = found.Count > 1 ? $"{found.Count} things to check" : found.Count == 1 ? "1 thing to check" : a.Used.Count > 0 ? "Nothing to check" : "Not used with NotchHUD yet";
        _verdict.ForeColor = found.Count > 0 ? Theme.Get("Ice").Warn : a.Used.Count > 0 ? Theme.Get("Ice").Good : Dark.Dim;
        int secs = a.Used.Sum(u => u.Seconds);
        string time = secs >= 3600 ? $"{secs / 3600.0:0.#} hours" : $"{Math.Max(1, secs / 60)} min";
        _basis.Text = Apps.KindName(a.App.Kind) + " · " + (a.Used.Count == 1 ? $"once, {time} in front, on {Dark.Day(a.Used[^1].Start)}" : a.Used.Count > 1 ? $"{a.Used.Count} times, {time} in front, last on {Dark.Day(a.Used[^1].Start)}" : "NotchHUD measures it while it is in front");
        _copy.Text = "Copy the list";
        _copy.Enabled = found.Count > 0 || a.App.Tips.Count > 0;
        _open.Enabled = a.Obs != null;
        _apply.Enabled = _undo.Enabled = false;
        _apply.Text = "Apply";
        _filling = true;
        _list.BeginUpdate();
        _list.Items.Clear();
        _list.CheckBoxes = false;
        foreach (var r in rows) _list.Items.Add(new ListViewItem(r) { ToolTipText = r[3], ForeColor = r[2].Length > 0 ? Dark.Text : Dark.Dim });
        if (rows.Count == 0) _list.Items.Add(new ListViewItem(new[] { "Use it once while NotchHUD runs, and what it took is shown here", "", "", "" }) { ForeColor = Dark.Dim });
        _list.EndUpdate();
        _filling = false;
        _facts.Text = string.Join("\n", facts.Select(f => "•  " + f));
        _facts.Height = Math.Min(200, TextRenderer.MeasureText(_facts.Text, _facts.Font, new Size(Math.Max(200, _facts.Width), 0), TextFormatFlags.WordBreak).Height + 18);
        Fit();
    }
}
