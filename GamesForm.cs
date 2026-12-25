using System.Diagnostics;

namespace NotchHUD;

/// <summary>Every game found on this PC, how it is set, and what would suit the hardware better.</summary>
sealed class GamesForm : Form
{
    sealed record Row(FoundGame Game, GameSettings? Settings, GameAdvice Advice);

    readonly Config _config;
    readonly Rig _rig;
    readonly Action _changed;
    readonly ListView _games, _list;
    readonly Label _title, _verdict, _basis, _facts;
    readonly ComboBox _goal;
    readonly Button _copy, _open;
    readonly List<SessionRecord> _history;
    List<Row> _rows = new();
    readonly (string key, string name) _first;
    bool _filling;

    /// <param name="first">The game to select: the one that runs.</param>
    /// <param name="sample">Made-up games for a preview; null looks at this PC.</param>
    public GamesForm(Config config, Rig rig, (string key, string name) first, Action changed, List<(FoundGame, GameSettings?)>? sample = null, List<SessionRecord>? history = null)
    {
        (_config, _rig, _first, _changed) = (config, rig, first, changed);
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
        _games.SelectedIndexChanged += (_, _) => { if (!_filling) Show(Selected); };
        left.Controls.Add(_games);

        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 12, 16, 12) };
        _title = new Label { Dock = DockStyle.Top, Height = 36, Font = new Font("Segoe UI Semibold", 15f), AutoEllipsis = true, Text = "Looking for your games…" };
        _verdict = new Label { Dock = DockStyle.Top, Height = 30, Font = new Font("Segoe UI Semibold", 11f), AutoEllipsis = true };
        _basis = new Label { Dock = DockStyle.Top, Height = 26, ForeColor = Dark.Dim, AutoEllipsis = true };
        var bar = new Panel { Dock = DockStyle.Top, Height = 46 };
        bar.Controls.Add(new Label { Text = "Goal for this game", Left = 0, Top = 13, Width = 130, ForeColor = Dark.Dim });
        _goal = new ComboBox { Left = 136, Top = 9, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        SettingsForm.DarkCombo(_goal);
        _goal.Items.AddRange(new object[] { "Automatic", "Looks (60 FPS)", "Balanced (90 FPS)", $"FPS ({GameAdvisor.TargetFor("FPS", rig.Hz)}, your screen)" });
        _goal.SelectedIndexChanged += (_, _) => SetGoal();
        bar.Controls.Add(_goal);
        _copy = Button("Copy the list", 372, 130);
        _copy.Click += (_, _) => { if (Selected is { } r) try { Clipboard.SetText(GameAdvisor.Text(r.Advice)); _copy.Text = "Copied"; } catch { _copy.Text = "Clipboard is busy"; } };
        _open = Button("Show the settings file", 512, 180);
        _open.Click += (_, _) => { if (Selected?.Settings is { } s) try { Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{s.Files[0]}\"") { UseShellExecute = true }); } catch { } };
        bar.Controls.Add(_copy);
        bar.Controls.Add(_open);
        _facts = new Label { Dock = DockStyle.Bottom, Height = 150, ForeColor = Dark.Dim, Padding = new Padding(0, 10, 0, 0) };
        _list = Make();
        _list.Dock = DockStyle.Fill;
        _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        _list.Columns.Add("Setting", 190);
        _list.Columns.Add("Now", 130);
        _list.Columns.Add("Recommended", 140);
        _list.Columns.Add("Why", 320);
        _list.Resize += (_, _) => Fit();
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

        if (sample != null) { Fill(sample.Select(Judge).ToList()); return; }
        Load += async (_, _) =>
        {
            try
            {
                var rows = await Task.Run(() => GameLibrary.All(fresh: true).Select(g => Judge((g, GameLibrary.Read(g)))).ToList());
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
        View = System.Windows.Forms.View.Details, FullRowSelect = true, ShowItemToolTips = true,
        BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None,
    };

    static Button Button(string text, int x, int w)
    {
        var b = new Button { Text = text, Left = x, Top = 7, Width = w, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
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
        _games.EndUpdate();
        _filling = false;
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
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var i in a.Items)
            _list.Items.Add(new ListViewItem(new[] { i.Name, i.Now, i.Dir == 0 ? "" : i.Want, i.Why }) { ForeColor = i.Dir == 0 ? Dark.Dim : Dark.Text, ToolTipText = i.Why });
        if (a.Items.Count == 0)
            _list.Items.Add(new ListViewItem(new[] { r.Game.Profile != null ? "Start the game once, then its settings file can be read" : "NotchHUD cannot read this game's settings", "", "", "" }) { ForeColor = Dark.Dim });
        _list.EndUpdate();
        var facts = a.Effects.Concat(a.Facts).ToList();
        if (r.Settings != null) facts.Add("NotchHUD only reads the file. Change the settings in the game's own menu");
        _facts.Text = string.Join("\n", facts.Select(f => "•  " + f));
        _facts.Height = Math.Min(200, TextRenderer.MeasureText(_facts.Text, _facts.Font, new Size(Math.Max(200, _facts.Width), 0), TextFormatFlags.WordBreak).Height + 18);
        Fit();
    }

    void Fit()
    {
        int w = _list.ClientSize.Width;
        if (w < 200) return;
        if (_list.Items.Count == 1 && _list.Items[0].SubItems[1].Text.Length == 0 && _list.Items[0].SubItems[2].Text.Length == 0) { _list.Columns[0].Width = w; for (int i = 1; i < 4; i++) _list.Columns[i].Width = 0; return; }
        _list.Columns[0].Width = w * 24 / 100;
        _list.Columns[1].Width = w * 16 / 100;
        _list.Columns[2].Width = w * 17 / 100;
        _list.Columns[3].Width = w - _list.Columns[0].Width - _list.Columns[1].Width - _list.Columns[2].Width;
        _games.Columns[0].Width = _games.ClientSize.Width - _games.Columns[1].Width;
    }

    void SetGoal()
    {
        if (_filling || Selected is not { } r) return;
        string goal = GameAdvisor.Goals[Math.Max(0, _goal.SelectedIndex)], key = NotchWindow.GoalKey(r.Game);
        lock (_config.GameGoals) if (goal == _config.Goal) _config.GameGoals.Remove(key); else _config.GameGoals[key] = goal;
        _config.Save();
        var fresh = Judge((r.Game, r.Settings));
        var item = _games.SelectedItems[0];
        item.Tag = fresh;
        item.SubItems[1].Text = Short(fresh.Advice);
        _rows[_rows.IndexOf(r)] = fresh;
        Show(fresh);
        _changed();
    }

    internal int Listed => _games.Items.Count;
}
