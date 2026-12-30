namespace NotchHUD;

/// <summary>
/// "Did it help?": note what you changed, play on, and read here whether it made a
/// difference beyond the normal ups and downs between sessions.
/// </summary>
sealed class ChangesForm : Form
{
    sealed record Choice(string Exe, string Game)
    {
        public override string ToString() => Exe.Length == 0 ? "The whole PC" : Game;
    }

    readonly ComboBox _games;
    readonly TextBox _what;
    readonly DatePicker _since;
    readonly ListView _list;
    readonly Button _remove;
    readonly ComboBox _show;
    readonly List<SessionRecord> _all;
    readonly List<Change>? _sample;

    /// <param name="key">History key of the running game, or "".</param>
    /// <param name="sample">Sample sessions and changes for a preview; null uses the real ones.</param>
    public ChangesForm(string key, string game, List<SessionRecord>? sample = null, List<Change>? changes = null)
    {
        Dark.Apply(this, "Did it help?", new Size(1240, 520));
        MinimumSize = new Size(1000, 360);
        _all = sample ?? History.Snapshot();
        _sample = changes;

        var top = new Panel { Dock = DockStyle.Top, Height = 118 };
        top.Controls.Add(new Label
        {
            Left = 14, Top = 12, Width = 1100, Height = 24, Font = new Font("Segoe UI Semibold", 11f),
            Text = "Changed something? Note it, play on, and see whether it really made a difference.",
        });
        Label Head(string text, int left) => new() { Text = text, Left = left, Top = 46, Width = 220, Height = 20, ForeColor = Dark.Dim };
        Label[] heads = { Head("What you changed", 14), Head("Where", 370), Head("Since", 680), Head("Show", 1078) };
        top.Controls.AddRange(heads);
        _what = new TextBox
        {
            Left = 14, Top = 68, Width = 340, BackColor = Dark.Field, ForeColor = Dark.Text, BorderStyle = BorderStyle.FixedSingle, MaxLength = 80,
            PlaceholderText = "Shadows to low, new driver, cleaned the cooler…",
        };
        _games = new ComboBox
        {
            Left = 370, Top = 68, Width = 294, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text,
        };
        SettingsForm.DarkCombo(_games);
        var games = _all.Where(r => r.Kind == "session" && r.Exe.Length > 0).OrderByDescending(r => r.Start).Select(r => new Choice(r.Exe, r.Game))
            .Prepend(key.Length > 0 ? new Choice(key, game) : null).OfType<Choice>().Distinct().Take(40).ToList();
        _games.Items.Add(new Choice("", ""));
        _games.Items.AddRange(games.Cast<object>().ToArray());
        _games.SelectedIndex = games.Count > 0 ? 1 : 0; // the running game, or the one played last
        _since = new DatePicker { Left = 680, Top = 68, Width = 170, Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd  HH:mm", MaxDate = DateTime.Now.AddDays(1) };
        var add = Dress.Primary(Push("Add", 866));
        add.Click += (_, _) => AddChange();
        AcceptButton = add;
        _remove = Dress.Danger(Push("Remove", 972));
        _remove.Enabled = false;
        _remove.Click += (_, _) => RemoveChange();
        _show = new ComboBox { Left = 1078, Top = 68, Width = 148, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        SettingsForm.DarkCombo(_show);
        _show.Items.AddRange(Kinds.Select(k => (object)k.name).ToArray());
        _show.SelectedIndex = 0;
        _show.SelectedIndexChanged += (_, _) => Fill();
        top.Controls.AddRange(new Control[] { _what, _games, _since, add, _remove, _show });
        // The two long fields share what the others leave.
        void Row()
        {
            int gap = LogicalToDeviceUnits(14), room = top.ClientSize.Width - 7 * gap - _since.Width - add.Width - _remove.Width - _show.Width, x = gap;
            if (room < 100) return;
            (_what.Width, _games.Width) = (room * 54 / 100, room - room * 54 / 100);
            foreach (var c in new Control[] { _what, _games, _since, add, _remove, _show }) { c.Left = x; x += c.Width + gap; }
            (heads[0].Left, heads[1].Left, heads[2].Left, heads[3].Left) = (_what.Left, _games.Left, _since.Left, _show.Left);
            (heads[0].Width, heads[1].Width) = (_what.Width, _games.Width);
        }
        top.ClientSizeChanged += (_, _) => Row();
        Load += (_, _) => Row();

        var foot = new Label
        {
            Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(14, 8, 0, 0), ForeColor = Dark.Dim,
            Text = "Updates of drivers, games and Windows and changed settings are noted by themselves. Change one thing at a time. A benchmark (Ctrl+Alt+F10) of the same scene before and after answers soonest.",
        };
        _list = new ListView
        {
            OwnWidths = true,
            Dock = DockStyle.Fill, View = System.Windows.Forms.View.Details, FullRowSelect = true, ShowItemToolTips = true, MultiSelect = false,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };
        foreach (string name in new[] { "Change", "Where", "Since", "Did it help?", "Based on" }) _list.Columns.Add(name, 100);
        _list.SelectedIndexChanged += (_, _) => _remove.Enabled = Selected is { Found: false };
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete && _remove.Enabled) RemoveChange(); };
        _list.Resize += (_, _) => Fit();
        Controls.Add(_list);
        Controls.Add(foot);
        Controls.Add(top);
        _list.BringToFront();
        Fill();
    }

    Button Push(string text, int left)
    {
        var b = new Button { Text = text, Left = left, Top = 66, Width = 96, Height = 29, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        b.FlatAppearance.BorderColor = Dark.Edge;
        return b;
    }

    static readonly (string name, string kind)[] Kinds = { ("Everything", ""), ("My notes", "mine"), ("Graphics drivers", "driver"), ("Game updates", "game"), ("Windows updates", "windows"), ("Game settings", "settings") };

    /// <summary>Shows one kind of change only.</summary>
    public void Only(string kind) => _show.SelectedIndex = Math.Max(0, Array.FindIndex(Kinds, k => k.kind == kind));

    Change? Selected => _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as Change : null;

    internal void AddChange()
    {
        string text = _what.Text.Trim();
        if (text.Length == 0) { _what.Focus(); return; }
        var where = (Choice)_games.SelectedItem!;
        // Left alone, the time is that of the click, not of opening the window.
        var at = Math.Abs((_since.Value - _opened).TotalMinutes) < 1 ? DateTime.Now : _since.Value;
        Changes.Add(new Change { Text = text, Exe = where.Exe, Game = where.Game, At = at });
        _what.Clear();
        Fill();
    }

    readonly DateTime _opened = DateTime.Now;

    internal void Type(string text) => _what.Text = text;

    void RemoveChange()
    {
        if (Selected is not { Found: false } c) return;
        Changes.Remove(c);
        Fill();
    }

    void Fit()
    {
        int w = _list.ClientSize.Width;
        int[] part = { 17, 13, 6, 32 };
        for (int i = 0; i < part.Length; i++) _list.Columns[i].Width = w * part[i] / 100;
        _list.Columns[4].Width = w - part.Sum(p => w * p / 100);
    }

    void Fill()
    {
        var changes = (_sample ?? Changes.All()).Concat(Changes.FoundIn(_all)).OrderByDescending(c => c.At).ToList();
        _list.BeginUpdate();
        _list.Items.Clear();
        string kind = Kinds[Math.Max(0, _show.SelectedIndex)].kind;
        foreach (var c in changes.Where(c => kind.Length == 0 || (c.Found ? c.Kind : "mine") == kind))
        {
            var v = Changes.Judge(c, _all, changes);
            if (v.State >= 2 && !c.Told && !c.Found && _sample == null) Changes.MarkTold(c); // read here, so no pop-up later
            _list.Items.Add(new ListViewItem(new[] { c.Text, c.Exe.Length == 0 ? "The whole PC" : c.Game, Dark.Day(c.At), v.Text, v.Basis })
            {
                Tag = c, ToolTipText = $"{c.Text}\n{v.Text}\n{v.Basis}",
                ForeColor = v.State switch { 0 => Dark.Dim, 2 => Theme.Good, 3 or 4 => Theme.Warn, _ => Dark.Text },
            });
        }
        if (_list.Items.Count == 0) _list.Items.Add(new ListViewItem(new[] { "Nothing noted yet", "", "", "", "" }) { ForeColor = Dark.Dim });
        _list.EndUpdate();
        Fit();
        _remove.Enabled = false;
    }
}
