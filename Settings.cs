using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Text.Json;

namespace NotchHUD;

/// <summary>What the Settings window needs from the notch.</summary>
interface ISettingsHost
{
    Config Config { get; }
    string ProfileInUse { get; }
    bool ProfileByGame { get; }
    (string Key, string Name)? CurrentGame { get; }
    void Changed();
    void ShowLayoutChange();
    void UseProfile(string name, bool byGame = false, bool announce = false);
    void AddProfile(Profile p, bool use);
    string UniqueProfileName(string name);
    bool RenameProfile(string from, string to);
    bool DeleteProfile(string name);
    void SetGameProfile(string key, string game, string? profile);
    void PauseHotkeys();
    HashSet<string> ApplyHotkeys();
    bool HotkeyTaken(string id);
    void ShowProblems(string id = "");
    void ToggleCockpit();
    void OpenGames();
    System.Text.Json.Nodes.JsonObject ImproveMessage(string id);
    void ArrangeCockpit();
    string LinkState(string which);
    string PhoneAddress { get; }
    string PhoneTrouble { get; }
}

/// <summary>
/// Settings, in five groups of pages: Look, Screens, Playing, Connections and System.
/// Every change applies at once. Look and layout are saved into the profile in use.
/// </summary>
sealed class SettingsForm : Form
{
    internal const string Coffee = "https://www.buymeacoffee.com/chato";

    /// <summary>The pages, in five groups. What was Advanced is three pages now: updates, hotkeys, and what leaves the PC.</summary>
    static readonly (string Group, string[] Pages)[] Groups =
    {
        ("Look", new[] { "Appearance", "Layout", "Profiles" }),
        ("Screens", new[] { "Cockpit", "Phone" }),
        ("Playing", new[] { "Game mode", "Behaviour", "Alerts", "Performance" }),
        ("Connections", new[] { "Connections" }),
        ("System", new[] { "Updates and startup", "Hotkeys", "Privacy and data" }),
    };
    static readonly string[] Pages = Groups.SelectMany(g => g.Pages).ToArray();

    /// <summary>One line under the title of each page: what it is for.</summary>
    static readonly Dictionary<string, string> Leads = new()
    {
        ["Appearance"] = "Language, theme, and where the notch sits.",
        ["Layout"] = "What the notch shows, and in what order.",
        ["Profiles"] = "Sets of settings to switch between, also one for each game.",
        ["Cockpit"] = "A full dashboard on a second screen.",
        ["Phone"] = "The Cockpit on a phone or tablet in the same network.",
        ["Game mode"] = "What changes while a game runs, and is put back after.",
        ["Behaviour"] = "What NotchHUD does by itself.",
        ["Alerts"] = "When NotchHUD speaks up, and from which numbers on.",
        ["Performance"] = "How much NotchHUD itself may use.",
        ["Connections"] = "Music, voice chat and streaming.",
        ["Updates and startup"] = "Starting with Windows, and new versions.",
        ["Hotkeys"] = "Shortcuts that work in every game.",
        ["Privacy and data"] = "What leaves this PC, and the files that stay on it.",
    };

    static readonly Color Side = Color.FromArgb(22, 22, 26);
    static readonly Color Hover = Color.FromArgb(34, 34, 40);
    static readonly Color On = Color.FromArgb(40, 40, 48);

    readonly ISettingsHost _host;
    const int NavWidth = 214;
    readonly Panel _nav = new() { Dock = DockStyle.Left, Width = NavWidth, BackColor = Side };
    Panel _content = new Sheet { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 0, 0, 20) };
    readonly List<Button> _navButtons = new();
    Panel? _list;
    string _page = "Appearance", _query = "";
    int _y;
    Surface _surface = Surface.Game;
    string _selectedProfile = "";

    /// <summary>The cards of the page: where each section begins and ends, in the numbers of the page.</summary>
    readonly List<(int Top, int Bottom)> _cards = new();

    Config C => _host.Config;
    static Color AccentOf(Config c) => Dark.Accent;

    public SettingsForm(ISettingsHost host)
    {
        _host = host;
        Dark.Apply(this, "NotchHUD settings", new Size(844, 760));
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        Controls.Add(_content);
        Controls.Add(_nav);
        _content.Paint += PaintCards;
        _content.Scroll += (_, _) => _content.Invalidate();
        _content.MouseWheel += (_, _) => _content.Invalidate();
        // A line between the menu and the page.
        _nav.Paint += (_, e) => { using var p = new Pen(Dark.Line); e.Graphics.DrawLine(p, _nav.Width - 1, 0, _nav.Width - 1, _nav.Height); };
        BuildNav();
        ShowPage(_page);
        FormClosed += (_, _) => _host.ApplyHotkeys(); // in case it was closed while picking keys
        // A shortcut, the tray menu or a game can change settings while this is open: the page shows them then.
        _seen = Seen();
        _watch.Tick += (_, _) => Watch();
        _watch.Start();
        FormClosed += (_, _) => { _watch.Dispose(); StopTestBeat(); };
    }

    readonly System.Windows.Forms.Timer _watch = new() { Interval = 700 };
    string _seen = "";

    string Seen() => JsonSerializer.Serialize(C) + "|" + _host.ProfileInUse;

    /// <summary>Shows settings changed elsewhere, unless something on the page is being used just now.</summary>
    void Watch()
    {
        if (IsDisposed || _syncing) return;
        string now = Seen();
        if (now == _seen) return;
        if (MouseButtons != MouseButtons.None) return;
        if (_content.ContainsFocus && ActiveControl is TextBoxBase or NumericUpDown) return; // typing on the page; the search box is fine
        if (_content.Controls.OfType<ComboBox>().Any(b => b.DroppedDown)) return;
        _seen = now;
        BuildNav();
        Rebuild(_page);
    }

    /// <summary>The page built again where it was scrolled to.</summary>
    void Rebuild(string page)
    {
        var at = _content.AutoScrollPosition;
        ShowPage(page);
        if (page == _page) _content.AutoScrollPosition = new Point(-at.X, -at.Y);
    }

    /// <summary>The page: drawn without flicker, its cards behind what is on it.</summary>
    sealed class Sheet : Panel
    {
        public Sheet() => SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
    }

    void PaintCards(object? sender, PaintEventArgs e)
    {
        if (_cards.Count == 0) return;
        float k = Dark.Grown(this);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int dy = _content.AutoScrollPosition.Y;
        float right = _content.ClientSize.Width - 14 * k;
        using var fill = new SolidBrush(Dark.Panel);
        using var edge = new Pen(Color.FromArgb(40, 40, 46));
        foreach (var (top, bottom) in _cards)
        {
            var r = new RectangleF(14 * k, top * k + dy, right - 14 * k, (bottom - top) * k);
            using var path = Shapes.Round(r, 10 * k);
            g.FillPath(fill, path);
            g.DrawPath(edge, path);
        }
    }

    /// <summary>Called when the profile in use changes from outside (tray, hotkey, a game starting).</summary>
    public void Reload()
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke((Action)Reload); return; }
        _seen = Seen();
        BuildNav();
        Rebuild(_page);
    }

    // ------------------------------------------------------------------ frame

    /// <summary>
    /// The menu at the side: the name and version, a search over every page, the pages in their groups, and at the
    /// bottom the profile the changes go into and a way to say thanks.
    /// </summary>
    void BuildNav()
    {
        var old = _nav.Controls.Cast<Control>().ToList();
        _nav.Controls.Clear();
        if (IsHandleCreated) BeginInvoke(() => { foreach (var c in old) c.Dispose(); }); else foreach (var c in old) c.Dispose();
        _navButtons.Clear();

        var list = _list = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Side };
        var top = new Panel { Dock = DockStyle.Top, Height = 112, BackColor = Side };
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 100, BackColor = Side };
        _nav.Controls.Add(list);
        _nav.Controls.Add(top);
        _nav.Controls.Add(bottom);

        top.Controls.Add(new Label { Text = "NotchHUD", Left = 22, Top = 16, AutoSize = true, ForeColor = Dark.Text, Font = new Font("Segoe UI Semibold", 13f) });
        top.Controls.Add(new Label { Text = "v" + Updater.CurrentText, Left = 23, Top = 42, AutoSize = true, ForeColor = Dark.Dim, Font = new Font("Segoe UI", 8.5f) });
        // A field with round corners: the box itself has none, so it sits in one that is drawn.
        var field = new Panel { Left = 12, Top = 68, Width = NavWidth - 24, Height = 32, BackColor = Side };
        var search = new TextBox
        {
            Left = 30, Top = 8, Width = NavWidth - 24 - 40, BorderStyle = BorderStyle.None, BackColor = Dark.Field, ForeColor = Dark.Text,
            PlaceholderText = "Search settings", Text = _query, Font = new Font("Segoe UI", 9.5f),
        };
        field.Paint += (_, e) =>
        {
            float k = field.DeviceDpi / 96f;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Shapes.Round(new RectangleF(.5f, .5f, field.Width - 1, field.Height - 1), 8 * k))
            using (var fill = new SolidBrush(Dark.Field))
            using (var pen = new Pen(search.Focused ? Dark.Accent : Dark.Edge))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            using var glass = new Pen(Dark.Dim, 1.5f * k);
            g.DrawEllipse(glass, 11 * k, 9 * k, 10 * k, 10 * k);
            g.DrawLine(glass, 19.5f * k, 17.5f * k, 24 * k, 22 * k);
        };
        search.GotFocus += (_, _) => field.Invalidate();
        search.LostFocus += (_, _) => field.Invalidate();
        search.TextChanged += (_, _) => { _query = search.Text.Trim(); FillNav(); };
        search.KeyDown += (_, e) =>
        {
            // Enter opens the first page that has it.
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            if (_navButtons.FirstOrDefault() is { Tag: string first }) ShowPage(first);
        };
        field.Controls.Add(search);
        top.Controls.Add(field);

        // Which profile the edits go into, and another one to edit.
        bottom.Paint += (_, e) => { using var p = new Pen(Dark.Line); e.Graphics.DrawLine(p, 12, 0, bottom.Width - 12, 0); };
        string edit = L.T("Editing profile") + (_host.ProfileByGame && _host.CurrentGame is { } g ? $" · {g.Name}" : "");
        bottom.Controls.Add(new Label { Text = edit, Left = 14, Top = 10, Width = NavWidth - 28, Height = 18, ForeColor = Dark.Dim, Font = new Font("Segoe UI", 8.5f), AutoEllipsis = true });
        var profile = new ComboBox
        {
            Left = 12, Top = 30, Width = NavWidth - 24, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = Dark.Field, ForeColor = Dark.Text, MaxDropDownItems = 12,
        };
        DarkCombo(profile);
        foreach (var p in C.Profiles) profile.Items.Add(p.Name);
        if (profile.Items.Count == 0) profile.Items.Add(_host.ProfileInUse);
        profile.SelectedIndex = Math.Max(0, C.Profiles.FindIndex(p => string.Equals(p.Name, _host.ProfileInUse, StringComparison.OrdinalIgnoreCase)));
        profile.SelectionChangeCommitted += (_, _) =>
        {
            if (profile.SelectedItem is string name && !string.Equals(name, _host.ProfileInUse, StringComparison.OrdinalIgnoreCase))
                BeginInvoke(() => _host.UseProfile(name, announce: true)); // the menu is built again from there
        };
        bottom.Controls.Add(profile);
        // A way to say thanks, on every page: quiet, as a link.
        var coffee = new Label
        {
            Text = "☕  " + L.T("Buy me a coffee"), Left = 14, Top = 68, AutoSize = true, ForeColor = Dark.Dim, Cursor = Cursors.Hand, Tag = "coffee",
            Font = new Font("Segoe UI", 9f),
        };
        coffee.MouseEnter += (_, _) => coffee.ForeColor = Dark.Text;
        coffee.MouseLeave += (_, _) => coffee.ForeColor = Dark.Dim;
        coffee.Click += (_, _) => { try { Process.Start(new ProcessStartInfo(Coffee) { UseShellExecute = true }); } catch { } };
        bottom.Controls.Add(coffee);

        Grow(_nav);
        FillNav();
    }

    Dictionary<string, string>? _words;

    /// <summary>The pages in their groups; while something is searched, only those that have it.</summary>
    void FillNav()
    {
        if (_list is not { } list) return;
        var shown = Pages.Where(p => _query.Length == 0 || Has(p, _query)).ToHashSet();
        var old = list.Controls.Cast<Control>().ToList();
        list.SuspendLayout();
        list.Controls.Clear();
        _navButtons.Clear();
        int y = 2;
        foreach (var (group, pages) in Groups)
        {
            if (!pages.Any(shown.Contains)) continue;
            list.Controls.Add(new Label
            {
                Text = L.T(group).ToUpper(L.Dates), Left = 22, Top = y + 6, Width = NavWidth - 40, Height = 18, ForeColor = Color.FromArgb(143, 143, 153),
                Font = new Font("Segoe UI Semibold", 7.5f),
            });
            y += 26;
            foreach (string page in pages.Where(shown.Contains))
            {
                var b = Dress.Nav(new Button
                {
                    Text = page, Left = 10, Top = y, Width = NavWidth - 20, Height = 30, FlatStyle = FlatStyle.Flat, Padding = new Padding(8, 0, 0, 0),
                    TextAlign = ContentAlignment.MiddleLeft, ForeColor = Dark.Text, BackColor = Side, Tag = page,
                    Font = new Font("Segoe UI", 9.5f), Cursor = Cursors.Hand,
                });
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Hover;
                b.Click += (_, _) => ShowPage(page);
                list.Controls.Add(b);
                _navButtons.Add(b);
                y += 31;
            }
        }
        if (shown.Count == 0)
            list.Controls.Add(new Label { Text = "Nothing found", Left = 22, Top = y + 10, Width = NavWidth - 40, Height = 40, ForeColor = Dark.Dim });
        Grow(list);
        list.ResumeLayout();
        if (IsHandleCreated) BeginInvoke(() => { foreach (var c in old) c.Dispose(); }); else foreach (var c in old) c.Dispose();
        Mark();
        // What was searched is on another page: that one opens.
        if (_query.Length > 0 && shown.Count > 0 && !shown.Contains(_page)) ShowPage(Pages.First(shown.Contains));
    }

    /// <summary>Shows the chosen page in the menu.</summary>
    void Mark()
    {
        foreach (var b in _navButtons)
        {
            bool on = (string)b.Tag! == _page;
            b.BackColor = on ? On : Side;
            b.ForeColor = on ? Color.White : Color.FromArgb(201, 201, 209);
            b.Font = new Font(on ? "Segoe UI Semibold" : "Segoe UI", 9.5f);
        }
        BuildNavAccent();
    }

    /// <summary>Whether a page has the text, in its title, its group or anything written on it.</summary>
    bool Has(string page, string text)
    {
        _words ??= Words();
        return L.Dates.CompareInfo.IndexOf(_words[page], text, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
    }

    /// <summary>Everything every page says, once: each is put together where it is not seen, read, and thrown away.</summary>
    Dictionary<string, string> Words()
    {
        var words = new Dictionary<string, string>();
        var (page, content, y, cards) = (_page, _content, _y, _cards.ToList());
        try
        {
            foreach (string p in Pages)
            {
                using var scratch = new Panel();
                _content = scratch;
                _y = 0;
                try { Build(p); } catch (Exception ex) { Log.Write($"Search in settings, {p}: {ex.Message}"); }
                var sb = new System.Text.StringBuilder(L.T(p)).Append(' ').Append(L.T(Groups.First(g => g.Pages.Contains(p)).Group));
                if (Leads.TryGetValue(p, out var lead)) sb.Append(' ').Append(L.T(lead));
                void Read(Control c)
                {
                    foreach (Control x in c.Controls)
                    {
                        if (x is Label or ButtonBase) sb.Append(' ').Append(x.Text);
                        if (x is ComboBox box) foreach (var i in box.Items) sb.Append(' ').Append(L.T(i?.ToString()));
                        Read(x);
                    }
                }
                Read(scratch);
                words[p] = sb.ToString();
            }
        }
        finally
        {
            (_page, _content, _y) = (page, content, y);
            _cards.Clear();
            _cards.AddRange(cards);
        }
        return words;
    }

    /// <summary>What is put together while the window is open comes after it was scaled, and has to catch up.</summary>
    void Grow(Control parent)
    {
        float k = Dark.Grown(this);
        if (k == 1) return;
        foreach (Control c in parent.Controls) c.Scale(new SizeF(k, k));
    }

    /// <summary>Opens a page. "Advanced", from before it was split, opens the first of its three.</summary>
    public void Open(string page) => ShowPage(page == "Advanced" ? "Updates and startup" : page);

    void ShowPage(string page)
    {
        if (!Pages.Contains(page)) page = Pages[0];
        if (page != "Cockpit") StopTestBeat();
        _page = page;
        Mark();
        _content.SuspendLayout();
        // A drop-down list or button on this page may have asked for the new one and is still at work.
        // Destroying it now would crash inside Windows, so the old page goes once that is done.
        var old = _content.Controls.Cast<Control>().ToList();
        _content.Controls.Clear();
        if (IsHandleCreated) BeginInvoke(() => { foreach (var c in old) c.Dispose(); });
        else foreach (var c in old) c.Dispose();
        _content.AutoScrollPosition = Point.Empty;
        _cards.Clear();
        _y = 24;
        Title(page);
        if (Leads.TryGetValue(page, out var lead))
        {
            _y -= 12;
            Note(lead);
            _y += 6;
        }
        Build(page);
        EndCard();
        _content.Controls.Add(new Label { Left = 0, Top = _y + 10, Width = 1, Height = 1 }); // bottom padding when scrolling
        // What lies on a card has the colour of the card, round corners of buttons too.
        foreach (Control c in _content.Controls)
            if (_cards.Any(s => c.Top >= s.Top && c.Top < s.Bottom))
            {
                if (c is Label or CheckBox or TrackBar or QrBox || c.GetType() == typeof(Panel)) c.BackColor = Dark.Panel;
                if (c is Button b) Dress.Behind(b, Dark.Panel);
            }
        Grow(_content);
        _content.ResumeLayout();
        _content.Invalidate();
    }

    void Build(string page)
    {
        switch (page)
        {
            case "Appearance": AppearancePage(); break;
            case "Layout": LayoutPage(); break;
            case "Profiles": ProfilesPage(); break;
            case "Cockpit": CockpitPage(); break;
            case "Phone": PhonePage(); break;
            case "Connections": ConnectionsPage(); break;
            case "Game mode": GameModePage(); break;
            case "Behaviour": BehaviourPage(); break;
            case "Alerts": AlertsPage(); break;
            case "Performance": PerformancePage(); break;
            case "Hotkeys": HotkeysPage(); break;
            case "Privacy and data": PrivacyPage(); break;
            default: StartupPage(); break;
        }
    }

    void Changed() { _host.Changed(); _seen = Seen(); }

    // ------------------------------------------------------------------ pages

    void AppearancePage()
    {
        Header("LANGUAGE");
        var languages = L.Languages.Select(l => l.Name).Prepend("Same as Windows").ToArray();
        Combo("Language", languages, languages[Array.FindIndex(L.Languages, l => l.Code == C.Language) + 1], v =>
        {
            C.Language = L.Languages.FirstOrDefault(l => l.Name == v).Code ?? "";
            L.Use(C.Language);
            BeginInvoke(() => { BuildNav(); ShowPage(_page); });
        }, note: "for every profile");
        ProfileNote();
        Header("THEME");
        var swatch = new Panel { Left = 28, Width = 520, Height = 46 };
        var about = new Label { Left = 28, Width = 520, Height = 36, ForeColor = Dark.Dim, Font = new Font("Segoe UI", 9f) };
        Combo("Theme", Theme.AccentNames, C.Accent, v =>
        {
            C.Accent = v;
            about.Text = Theme.Get(v).About;
            swatch.Invalidate();
            BuildNavAccent();
            BeginInvoke(() => Invalidate(true)); // switches, sliders and buttons take the new accent
        });
        swatch.Top = _y;
        swatch.Paint += (_, e) =>
        {
            float k = swatch.DeviceDpi / 96f;
            e.Graphics.ScaleTransform(k, k);
            PaintSwatch(e.Graphics, new Rectangle(0, 0, (int)(swatch.Width / k), (int)(swatch.Height / k)), Theme.Get(C.Accent));
        };
        _content.Controls.Add(swatch);
        _y += 52;
        about.Top = _y;
        about.Text = Theme.Get(C.Accent).About;
        _content.Controls.Add(about);
        _y += 40;

        Header("PLACEMENT");
        Combo("Position", new[] { "Left", "Center", "Right" }, C.Position, v => C.Position = v);
        Slider("Nudge left / right", -600, 600, C.OffsetX, v => C.OffsetX = v, v => v == 0 ? "none" : $"{v:+0;-0} px");
        var screens = Screen.AllScreens;
        var names = new List<string> { "Primary screen" };
        names.AddRange(screens.Select((x, i) => $"Screen {i + 1}  ({x.Bounds.Width}×{x.Bounds.Height}){(x.Primary ? " · primary" : "")}"));
        int sel = Array.FindIndex(screens, x => x.DeviceName == C.Monitor);
        Combo("Monitor", names.ToArray(), sel >= 0 ? names[sel + 1] : names[0], v =>
        {
            int i = names.IndexOf(v);
            C.Monitor = i <= 0 ? "" : screens[i - 1].DeviceName;
        }, note: "for every profile");
        Check("Wide detail bar instead of the notch" + Hotkeys.Hint(C, "wide"), C.Wide, v => C.Wide = v);

        Header("SIZE AND GLASS");
        Slider("Size", 70, 180, (int)Math.Round(C.Scale * 100), v => C.Scale = v / 100.0, v => $"{v}%");
        Slider("Background opacity", 40, 100, C.Opacity, v => C.Opacity = v, v => $"{v}%");
    }

    void BuildNavAccent()
    {
        foreach (var b in _navButtons)
        {
            b.FlatAppearance.CheckedBackColor = (string)b.Tag! == _page ? AccentOf(C) : Color.Empty; // the bar at its left, see Dress
            b.Invalidate();
        }
    }

    void LayoutPage()
    {
        ProfileNote();
        Note("Choose what the notch shows and in what order. Tick to show, use the arrows to move. " +
             "Separators are added between groups by themselves.");
        _y += 4;

        Surface[] surfaces = Enum.GetValues<Surface>();
        Combo("Edit", surfaces.Select(Modules.SurfaceName).ToArray(), Modules.SurfaceName(_surface), v =>
        {
            _surface = surfaces.First(x => Modules.SurfaceName(x) == v);
            ShowPage("Layout");
        }, apply: false);

        var list = new CheckedListBox
        {
            Left = 28, Top = _y, Width = 360, Height = 330, BackColor = Dark.Field, ForeColor = Dark.Text,
            BorderStyle = BorderStyle.None, CheckOnClick = true, IntegralHeight = false, Font = new Font("Segoe UI", 10f),
        };
        var slots = C.Layout.Get(_surface);
        void Fill(int select)
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var slot in slots) list.Items.Add(Modules.Find(_surface, slot.Id)?.Name ?? slot.Id, slot.On);
            if (select >= 0 && select < list.Items.Count) list.SelectedIndex = select;
            list.EndUpdate();
        }
        bool filling = false;
        list.ItemCheck += (_, e) =>
        {
            if (filling) return;
            slots[e.Index].On = e.NewValue == CheckState.Checked;
            BeginInvoke((Action)Changed);
        };
        filling = true; Fill(0); filling = false;
        _content.Controls.Add(list);

        void Move(int delta)
        {
            int i = list.SelectedIndex, j = i + delta;
            if (i < 0 || j < 0 || j >= slots.Count) return;
            (slots[i], slots[j]) = (slots[j], slots[i]);
            filling = true; Fill(j); filling = false;
            Changed();
        }
        void All(bool on)
        {
            foreach (var slot in slots) slot.On = on;
            filling = true; Fill(list.SelectedIndex); filling = false;
            Changed();
        }

        int bx = 404, by = _y;
        Btn("▲  Move up", bx, by, 150, () => Move(-1));
        Btn("▼  Move down", bx, by + 40, 150, () => Move(1));
        Btn("Move to top", bx, by + 80, 150, () => { int i = list.SelectedIndex; if (i > 0) Move(-i); });
        Btn("Move to bottom", bx, by + 120, 150, () => { int i = list.SelectedIndex; if (i >= 0) Move(slots.Count - 1 - i); });
        Btn("Show all", bx, by + 176, 150, () => All(true));
        Btn("Hide all", bx, by + 216, 150, () => All(false));
        Btn("Reset to default", bx, by + 272, 150, () =>
        {
            slots = Modules.Default(_surface);
            C.Layout.Set(_surface, slots);
            filling = true; Fill(0); filling = false;
            Changed();
        });
        _y += 342;
        Note(_surface switch
        {
            Surface.Game => "Shows while a game is in front.",
            Surface.Idle => "Shows on the desktop when no game is in front.",
            _ => "Shows in the wide detail bar. The middle keeps the clock and alerts.",
        });
    }

    void ProfilesPage()
    {
        Note("A profile keeps a theme, placement, size and a full layout. Switch with the tray menu" +
             (Hotkeys.For(C, "profile") is { Length: > 0 } k ? " or " + k : "") + ". " +
             "Give a game its own profile and NotchHUD switches to it while that game runs.");
        Header("PROFILES");

        var list = new ListBox
        {
            Left = 28, Top = _y, Width = 360, Height = 200, BackColor = Dark.Field, ForeColor = Dark.Text,
            BorderStyle = BorderStyle.None, IntegralHeight = false, Font = new Font("Segoe UI", 10f),
        };
        string Describe(Profile p) => p.Name
            + (string.Equals(p.Name, C.ActiveProfile, StringComparison.OrdinalIgnoreCase) ? "   ★ default" : "")
            + (string.Equals(p.Name, _host.ProfileInUse, StringComparison.OrdinalIgnoreCase) ? "   ● in use" : "")
            + $"   ·  {p.Accent}";
        void Fill()
        {
            list.Items.Clear();
            foreach (var p in C.Profiles) list.Items.Add(Describe(p));
            int i = C.Profiles.FindIndex(p => string.Equals(p.Name, _selectedProfile, StringComparison.OrdinalIgnoreCase));
            if (i < 0) i = C.Profiles.FindIndex(p => string.Equals(p.Name, _host.ProfileInUse, StringComparison.OrdinalIgnoreCase));
            list.SelectedIndex = Math.Max(0, i);
        }
        Profile? Selected() => list.SelectedIndex >= 0 && list.SelectedIndex < C.Profiles.Count ? C.Profiles[list.SelectedIndex] : null;
        list.SelectedIndexChanged += (_, _) => { if (Selected() is { } p) _selectedProfile = p.Name; };
        list.DoubleClick += (_, _) => { if (Selected() is { } p) _host.UseProfile(p.Name, announce: true); };
        Fill();
        _content.Controls.Add(list);

        int bx = 404, by = _y;
        Btn("Use  (make default)", bx, by, 160, () => { if (Selected() is { } p) _host.UseProfile(p.Name, announce: true); });
        Btn("New from current", bx, by + 40, 160, () =>
        {
            if (Prompt.Ask(this, "New profile", "Name for the new profile:", _host.UniqueProfileName("My profile")) is { } name)
            {
                _selectedProfile = _host.UniqueProfileName(name);
                _host.AddProfile(Profile.From(C, name), use: true);
                ShowPage("Profiles");
            }
        });
        Btn("Duplicate", bx, by + 80, 160, () =>
        {
            if (Selected() is not { } p) return;
            string name = _host.UniqueProfileName(p.Name + " copy");
            _selectedProfile = name;
            _host.AddProfile(p.Copy(name), use: false);
            ShowPage("Profiles");
        });
        Btn("Rename…", bx, by + 120, 160, () =>
        {
            if (Selected() is not { } p) return;
            if (Prompt.Ask(this, "Rename profile", "New name:", p.Name) is { } name)
            {
                if (_host.RenameProfile(p.Name, name)) { _selectedProfile = name.Trim(); BuildNav(); ShowPage("Profiles"); }
                else MessageBox.Show(this, "That name is empty or already used.", "Rename profile", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        });
        Dress.Danger(Btn("Delete", bx, by + 160, 160, () =>
        {
            if (Selected() is not { } p) return;
            if (C.Profiles.Count < 2) { MessageBox.Show(this, "Keep at least one profile.", "Delete profile"); return; }
            if (MessageBox.Show(this, $"Delete the profile \"{p.Name}\"? Games set to it go back to the default.", "Delete profile",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _host.DeleteProfile(p.Name);
            BuildNav();
            ShowPage("Profiles");
        }));
        _y += 208;
        Btn("Export…", 28, _y, 110, () => ExportProfile(Selected()));
        Btn("Import…", 146, _y, 110, ImportProfile);
        _y += 52;

        // ---- game profiles
        Header("GAME PROFILES");
        var games = new ListView
        {
            Left = 28, Top = _y, Width = 536, Height = 150, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BackColor = Dark.Field, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.5f),
        };
        games.Columns.Add("Game", 330);
        games.Columns.Add("Profile", 190);
        foreach (var g in C.GameProfiles)
            games.Items.Add(new ListViewItem(new[] { g.Game.Length > 0 ? g.Game : g.Key, g.Profile }) { Tag = g.Key });
        if (C.GameProfiles.Count == 0)
            games.Items.Add(new ListViewItem(new[] { "No games yet. Pick one below.", "" }) { ForeColor = Dark.Dim });
        _content.Controls.Add(games);
        _y += 160;

        // Games to choose from: the one running now, then everything in history.
        var choices = new List<(string key, string name)>();
        if (_host.CurrentGame is { } now) choices.Add((now.Key, now.Name));
        foreach (var r in History.All().Where(r => r.Kind == "session" && r.Exe.Length > 0).Reverse())
            if (!choices.Any(c => string.Equals(c.key, r.Exe, StringComparison.OrdinalIgnoreCase))) choices.Add((r.Exe, r.Game));
        string Show((string key, string name) c) => c.name + (_host.CurrentGame is { } n && n.Key == c.key ? "   (running now)" : "");

        var gameBox = new ComboBox
        {
            Left = 28, Top = _y, Width = 300, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = Dark.Field, ForeColor = Dark.Text,
        };
        DarkCombo(gameBox);
        foreach (var c in choices) gameBox.Items.Add(Show(c));
        if (gameBox.Items.Count > 0) gameBox.SelectedIndex = 0;
        else { gameBox.Items.Add("Play a game first"); gameBox.SelectedIndex = 0; gameBox.Enabled = false; }
        var profileBox = new ComboBox
        {
            Left = 336, Top = _y, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
            BackColor = Dark.Field, ForeColor = Dark.Text,
        };
        DarkCombo(profileBox);
        foreach (var p in C.Profiles) profileBox.Items.Add(p.Name);
        profileBox.SelectedIndex = Math.Max(0, C.Profiles.FindIndex(p => p.Name == _selectedProfile));
        _content.Controls.Add(gameBox);
        _content.Controls.Add(profileBox);
        Btn("Assign", 484, _y - 1, 80, () =>
        {
            if (!gameBox.Enabled || gameBox.SelectedIndex < 0 || profileBox.SelectedItem is not string prof) return;
            var (key, name) = choices[gameBox.SelectedIndex];
            _host.SetGameProfile(key, name, prof);
            ShowPage("Profiles");
        });
        _y += 40;
        Btn("Remove selected game", 28, _y, 180, () =>
        {
            foreach (ListViewItem item in games.SelectedItems)
                if (item.Tag is string key) _host.SetGameProfile(key, "", null);
            ShowPage("Profiles");
        });
        _y += 44;
    }

    void BehaviourPage()
    {
        Header("IN GAMES");
        Check("Pre-flight scan when a game starts", C.Intro, v => C.Intro = v);
        Check("Session summary when a game closes", C.Summary, v => C.Summary = v);
        Check("Auto-optimizer: calm background apps while you play", C.Optimizer, v => C.Optimizer = v);
        Check("Record sessions for the stutter replay (the last 20, on this PC only)", C.Record, v => C.Record = v);
        Check("Always on: FPS for any app, not just games", C.AlwaysOn, v => C.AlwaysOn = v);
        Header("IN APPS");
        Check("Recognise apps such as Blender, OBS Studio and DaVinci Resolve", C.Apps, v => C.Apps = v);
        Check("Browsers, video players and calls too", C.AppBrowsers, v => C.AppBrowsers = v);
        Note("The notch then shows how much of the graphics card, its video encoder and the processor the app takes, and Games and settings what it found. Which apps are known is in the list on GitHub.");
        Check("Show over OpenGL/Vulkan fullscreen (Minecraft)", C.FullscreenFix, v => C.FullscreenFix = v);
        Header("ON THE DESKTOP");
        Check("Show what is playing, from any player", C.NowPlaying, v => C.NowPlaying = v);
        Note("Which readings show on the notch is set per profile on the Layout page.");
        Header("ANIMATION");
        Check("Animations (boot sequence, counting numbers, transitions)", C.Animate, v => C.Animate = v);
        Check("Theme motion (aurora, shimmer, scanlines, stars)", C.Motion, v => C.Motion = v);
    }

    void CockpitPage()
    {
        Header("THE SECOND SCREEN");
        Note("The Cockpit fills a second screen with everything NotchHUD knows: frame rate and frame times, processor, graphics card, memory, network, drives, programs, your game's settings and what stands out. Each theme has its own. Clicking a card opens its window; the game keeps the keyboard.");
        Check("Show the Cockpit", C.Cockpit, v => { if (v != C.Cockpit) _host.ToggleCockpit(); });
        var screens = new List<string> { "Automatic: not the main one" };
        var names = new List<string> { "" };
        int n = 0;
        foreach (var s in Screen.AllScreens)
        {
            screens.Add($"Screen {++n}: {s.Bounds.Width}×{s.Bounds.Height}{(s.Primary ? ", main" : "")}");
            names.Add(s.DeviceName);
        }
        Combo("Screen", screens.ToArray(), screens[Math.Max(0, names.IndexOf(C.CockpitScreen))], v => C.CockpitScreen = names[screens.IndexOf(v)]);
        const string Same = "Same as the notch";
        Combo("Theme", Theme.AccentNames.Prepend(Same).ToArray(), C.CockpitTheme.Length > 0 ? C.CockpitTheme : Same, v => C.CockpitTheme = v == Same ? "" : v);
        Note("On the screen the Cockpit fills, the notch steps aside: alerts appear along the top of the Cockpit.");
        Btn("Arrange the cards…", 28, _y, 180, () => _host.ArrangeCockpit());
        _y += 40;
        Note("Or press the four tiles at the top right of the Cockpit. Move, resize and hide cards, for everything or only for the running game.");

        Header("MOVING WITH THE MUSIC");
        Combo("Move with the music", new[] { "Lively", "Soft", "Off" }, C.CockpitBeat, v => C.CockpitBeat = v);
        Note("While music or a video plays, soft light drifts behind the cards and their edges glow with the bass, a light runs around each card, rings spread from the music card and sparks rise on each beat, and the sound shows as a wave along the bottom. The cards and their numbers stay as they are.");
        Note("To find the beat, NotchHUD listens to what your speakers play, as a recording program would. It only measures how loud it is: nothing is recorded, kept or sent. It needs Show what is playing (Connections) and Theme motion (Appearance).");
        MusicSync();

        Header("GAME SETTINGS");
        Note("NotchHUD reads the settings of games it knows and works out what suits this PC, first from what the publisher asks for, then from your own sessions. It changes a game's file only when you press Apply.");
        Combo("Goal for your games", GameAdvisor.Goals, C.Goal, v => C.Goal = v);
        Note("Automatic aims at your screen's refresh rate in competitive games and at 90 FPS in the others. A game can have its own goal in Games and settings.");
        Btn("Games and settings…", 28, _y, 180, () => _host.OpenGames());
        _y += 44;
    }

    string _syncSaid = "";
    bool _syncing;
    string _syncOut = "", _syncMic = "";                  // chosen on the page: the output to set, the microphone to measure with
    (int Ms, int Was, string Mic, string Device)? _offer;  // a measured delay, waiting for Use or Keep
    Metronome? _testBeat;

    void StopTestBeat() { _testBeat?.Dispose(); _testBeat = null; }

    /// <summary>
    /// The delay of the flashes for one output: Bluetooth headphones and speakers play the sound later than Windows
    /// sends it. Each output keeps its own. A test beat shows it by ear and eye, and a microphone can measure it;
    /// a measured delay is only used once it is accepted.
    /// </summary>
    void MusicSync()
    {
        var outs = Sync.Devices(false);
        if (outs.Count == 0) { Note("No sound output was found."); return; }
        var output = outs.FirstOrDefault(o => o.Id == _syncOut) ?? outs[0];
        if (output.Id != _syncOut) { StopTestBeat(); _offer = null; }
        _syncOut = output.Id;
        string device = output.Name;
        bool bluetooth = output.Bluetooth;
        var names = outs.Select((o, i) => i == 0 ? L.T("{0} (in use)").Replace("{0}", o.Name) : o.Name).ToArray();
        Combo("Sound output", names, names[outs.IndexOf(output)], v =>
        {
            _syncOut = outs[Math.Max(0, Array.IndexOf(names, v))].Id;
            BeginInvoke(() => Rebuild("Cockpit"));
        }, apply: false);
        Note(bluetooth ? "Bluetooth plays the sound later than Windows sends it, so the effects wait for it. Each output keeps its own delay, used as soon as you switch to it."
                       : "Each output keeps its own delay, used as soon as you switch to it. Wired and built-in outputs need little or none.");

        int saved = C.MusicDelayFor(device, bluetooth);
        int shown = _offer is { } o1 && o1.Device == device ? o1.Ms : saved;
        void Nudge(int by)
        {
            int to = Math.Clamp(shown + by, 0, 500);
            if (_offer is { } o2 && o2.Device == device) _offer = o2 with { Ms = to };
            else { C.MusicDelay[device] = to; Changed(); }
            Rebuild("Cockpit");
        }
        _content.Controls.Add(new Label { Text = _offer != null ? "New delay" : "Delay", Left = 28, Top = _y + 8, Width = 170 });
        Btn("− 10 ms", 202, _y + 2, 84, () => Nudge(-10));
        _content.Controls.Add(new Label { Text = $"{shown} ms", Left = 292, Top = _y + 2, Width = 80, Height = 32, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI Semibold", 13f) });
        Btn("+ 10 ms", 378, _y + 2, 84, () => Nudge(10));
        var dot = new SyncDot { Left = 486, Top = _y, Width = 36, Height = 36, BackColor = Dark.Panel };
        dot.Light = () => _testBeat?.Flash(_offer is { } o3 && o3.Device == device ? o3.Ms : C.MusicDelayFor(device, bluetooth)) ?? 0;
        _content.Controls.Add(dot);
        _y += 46;
        Btn(_testBeat != null ? "Stop the test beat" : "Play a test beat", 28, _y, 200, () =>
        {
            if (_testBeat != null) StopTestBeat(); else _testBeat = new Metronome(_syncOut);
            Rebuild("Cockpit");
        });
        _y += 40;
        Note(_testBeat is { Trouble.Length: > 0 } tb ? tb.Trouble
            : "The test beat clicks on this output and the dot lights up with each click, as late as the delay says. Light first: press + 10 ms. Light after the click: press − 10 ms. Pause your music first, as it would be taken for clicks.");

        var mics = Sync.Devices(true).Where(m => !m.Bluetooth).ToList();
        var micNames = mics.Select(m => m.Name).Prepend(L.T("Automatic")).ToArray();
        int micAt = mics.FindIndex(m => m.Id == _syncMic);
        Combo("Microphone", micNames, micNames[micAt + 1], v => { int i = Array.IndexOf(micNames, v) - 1; _syncMic = i >= 0 ? mics[i].Id : ""; }, apply: false);
        var measure = Btn(_syncing ? "Listening…" : "Measure with the microphone", 28, _y, 240, () =>
        {
            if (_syncing) return;
            StopTestBeat();
            _syncing = true;
            _syncSaid = "";
            _offer = null;
            Rebuild("Cockpit");
            string outId = _syncOut, micId = _syncMic;
            Task.Run(() => Sync.Measure(outId, micId)).ContinueWith(t =>
            {
                var r = t.IsCompletedSuccessfully ? t.Result : new SyncResult(0, false, "The measurement failed.", "");
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke(() =>
                {
                    _syncing = false;
                    if (r.Sure)
                    {
                        _offer = (Math.Clamp(r.Ms, 0, 500), C.MusicDelayFor(device, bluetooth), r.Mic, device);
                        if (_page == "Cockpit") _testBeat = new Metronome(outId); // heard and seen before choosing
                    }
                    else _syncSaid = r.Problem;
                    Rebuild("Cockpit");
                });
            });
        });
        measure.Enabled = !_syncing && mics.Count > 0;
        _y += 40;
        if (_offer is { } offer && offer.Device == device)
        {
            Note($"Measured with {offer.Mic}: the sound comes {offer.Ms} ms after Windows sends it. Now it is set to {offer.Was} ms.");
            Note("The test beat plays with the new delay, so you can check it before you choose. Adjust it with + and − if it is not quite right.");
            Btn($"Use {offer.Ms} ms", 28, _y, 160, () =>
            {
                C.MusicDelay[device] = offer.Ms;
                Changed();
                _syncSaid = $"The effects now wait {offer.Ms} ms for {device}.";
                _offer = null;
                StopTestBeat();
                Rebuild("Cockpit");
            });
            Btn($"Keep {offer.Was} ms", 196, _y, 160, () => { _offer = null; _syncSaid = ""; StopTestBeat(); Rebuild("Cockpit"); });
            _y += 44;
        }
        else
            Note(_syncing ? "Eight clicks are playing. Keep it quiet for four seconds." : _syncSaid.Length > 0 ? _syncSaid
                : mics.Count == 0 ? "No microphone was found apart from one in a Bluetooth headset, which would change how the headset plays. Plug in or switch on another microphone, such as a webcam's, and open this page again."
                : "Plays eight clicks on this output and hears them through the microphone, to measure how late they arrive. Hold the headphones to the microphone, or turn the speakers towards it. The microphone is used only for these four seconds and nothing is kept. You choose whether to use what it finds.");
        var others = C.MusicDelay.Where(p => p.Key != device).OrderBy(p => p.Key).Select(p => $"{p.Key}: {p.Value} ms").ToList();
        if (others.Count > 0) Note("Kept for your other outputs: " + string.Join(", ", others) + ".");
    }

    /// <summary>A round light that flashes with the test beat, as late as the delay says.</summary>
    sealed class SyncDot : Control
    {
        readonly System.Windows.Forms.Timer _clock = new() { Interval = 15 };
        public Func<float> Light = () => 0;

        public SyncDot()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            _clock.Tick += (_, _) => Invalidate();
            _clock.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float v = Math.Clamp(Light(), 0, 1), k = DeviceDpi / 96f;
            var r = new RectangleF(3 * k, 3 * k, Width - 6 * k, Height - 6 * k);
            using (var fill = new SolidBrush(Color.FromArgb((int)(30 + 225 * v), Dark.Accent))) g.FillEllipse(fill, r);
            using (var pen = new Pen(Dark.Edge, 1.5f * k)) g.DrawEllipse(pen, r);
        }

        protected override void Dispose(bool disposing) { if (disposing) _clock.Dispose(); base.Dispose(disposing); }
    }

    void PhonePage()
    {
        Header("THE COCKPIT ON A PHONE OR TABLET");
        Note("Opens the Cockpit in the browser of any phone, tablet or laptop on your home network. No app and no account. It shows readings and can steer the music; it cannot change anything on this PC.");
        Check("Switch the phone view on", C.Phone, v => { C.Phone = v; Again("Phone"); });
        if (!C.Phone) return;
        string address = _host.PhoneAddress;
        if (_host.PhoneTrouble.Length > 0) { Warn(_host.PhoneTrouble); }
        else if (address.Length > 0)
        {
            Note("Point the phone's camera at the code, or type the address:");
            _content.Controls.Add(new QrBox(address) { Left = 28, Top = _y, Width = 220, Height = 220 });
            _content.Controls.Add(new System.Windows.Forms.TextBox { Left = 264, Top = _y + 4, Width = 300, Height = 60, Multiline = true, ReadOnly = true, Text = address, BackColor = Dark.Field, ForeColor = Dark.Text, BorderStyle = BorderStyle.FixedSingle });
            Btn("Copy the address", 264, _y + 74, 160, () => { try { Clipboard.SetText(address); } catch { } });
            Btn("New address", 264, _y + 114, 160, () => { C.PhoneKey = ""; Changed(); ShowPage("Phone"); });
            _y += 232;
            Note("The address holds a secret key: whoever has it, and is on your network, sees the readings. A new address shuts out everyone who had the old one.");
        }
        Header("WHEN IT DOES NOT OPEN");
        Note("The phone has to be on the same network, not on mobile data or a guest Wi-Fi. In Windows, the network has to be set to Private (Settings, Network and internet, your network). The connection is not encrypted, as is usual inside a home network.");
        Number("Port", 1024, 65535, C.PhonePort, v => C.PhonePort = v);
    }

    void ConnectionsPage()
    {
        Header("MUSIC AND VIDEO");
        Check("Show what is playing, from any player", C.NowPlaying, v => C.NowPlaying = v);
        Check("Lyrics in the Cockpit and on the phone: the line before, the one sung now and the next", C.Lyrics, v => C.Lyrics = v);
        Note("Lyrics come from lrclib.net, a free lyrics database. To find them, the title, artist, album and length of the song are sent there. Only songs with timed lyrics show them.");
        string[] words = { "Inflate", "Grow" };
        Combo("The word sung now", words, C.LyricWord, v => C.LyricWord = v);
        Note("Inflate: its letters swell one after another as it is sung, and the word breathes out again. Grow: it grows in, settles, and a line under it fills.");
        Header("TEAMSPEAK");
        Check("Show who is speaking in TeamSpeak 5 or 6", C.TeamSpeak, v => { C.TeamSpeak = v; Again("Connections"); });
        State("teamspeak");
        Note("In TeamSpeak, switch on Remote Apps in the settings. The first time, TeamSpeak asks whether NotchHUD may connect.");
        Header("DISCORD");
        Check("Show who is speaking in Discord", C.Discord, v => { C.Discord = v; Again("Connections"); });
        State("discord");
        Note("Discord only tells this to an application of your own: on discord.com/developers make a new application, add the redirect http://localhost under OAuth2, and copy its client ID and client secret here. The first time, Discord asks for your permission.");
        Field("Client ID", C.DiscordId, false, v => C.DiscordId = new string(v.Where(char.IsDigit).ToArray()));
        Field("Client secret", Secret.Show(C.DiscordSecret), true, v => { C.DiscordSecret = Secret.Hide(v.Trim()); C.DiscordToken = ""; });
        Header("OBS STUDIO");
        Check("Show whether OBS is live or recording", C.Obs, v => { C.Obs = v; Again("Connections"); });
        State("obs");
        Note("In OBS: Tools, WebSocket Server Settings, switch the server on. Port and password are shown there.");
        Number("Port", 1, 65535, C.ObsPort, v => C.ObsPort = v);
        Field("Password", Secret.Show(C.ObsPassword), true, v => C.ObsPassword = Secret.Hide(v));
        Header("TWITCH");
        Field("Channel", C.Twitch, false, v => C.Twitch = v.Trim());
        State("twitch");
        Note("Shows the chat of that channel, read without an account. Leave it empty to switch it off.");
        Note("Voice chat, stream and music have their own cards in the Cockpit and on the phone. Passwords are kept on this PC, readable for your Windows account only.");
    }

    string _modeGame = "";

    void GameModePage()
    {
        Header("AUTOMATIC GAME MODE");
        Note("Switches things over when a game starts and puts them back when it closes, also after a crash. What you change by hand while you play stays.");
        Check("Use game mode", C.GameModeOn, v => C.GameModeOn = v);
        const string Every = "Every game";
        var games = new List<(string key, string name)> { ("", Every) };
        if (_host.CurrentGame is { } now) games.Add((now.Key, now.Name));
        foreach (var r in History.All().Where(r => r.Kind == "session" && r.Exe.Length > 0).Reverse())
            if (!games.Any(g => string.Equals(g.key, r.Exe, StringComparison.OrdinalIgnoreCase))) games.Add((r.Exe, r.Exe == "Minecraft" ? "Minecraft" : r.Game));
        string Shown((string key, string name) g) => g.name + (g.key.Length > 0 && C.GameModes.ContainsKey(g.key) ? "  ●" : "");
        int at = Math.Max(0, games.FindIndex(g => g.key == _modeGame));
        var names = games.Select(Shown).ToArray();
        Combo("Settings for", names, names[at], v => { _modeGame = games[Math.Max(0, Array.IndexOf(names, v))].key; BeginInvoke(() => ShowPage("Game mode")); }, apply: false);
        bool own = _modeGame.Length > 0 && C.GameModes.ContainsKey(_modeGame);
        if (_modeGame.Length > 0)
            Check("This game has its own settings", own, v =>
            {
                if (v) C.GameModes[_modeGame] = new ModeSet { Power = C.Mode.Power, Hz = C.Mode.Hz, Sound = C.Mode.Sound, SoundName = C.Mode.SoundName, Theme = C.Mode.Theme }; else C.GameModes.Remove(_modeGame);
                BeginInvoke(() => ShowPage("Game mode"));
            });
        if (_modeGame.Length > 0 && !own) { Note("It uses the settings of every game."); return; }
        var set = own ? C.GameModes[_modeGame] : C.Mode;
        Header("WHILE IT RUNS");
        const string Same = "Leave it as it is";
        var plans = Power.Plans();
        Combo("Power plan", plans.Select(p => p.Name).Prepend(Same).ToArray(), plans.FirstOrDefault(p => string.Equals(p.Id, set.Power, StringComparison.OrdinalIgnoreCase)).Name ?? Same, v => set.Power = plans.FirstOrDefault(p => p.Name == v).Id ?? "");
        var rates = Screen.AllScreens.SelectMany(s => Display.Rates(s.DeviceName)).Distinct().Order().ToList();
        const string Most = "The highest";
        Combo("Refresh rate", rates.Select(r => $"{r} Hz").Prepend(Most).Prepend(Same).ToArray(), set.Hz < 0 ? Most : rates.Contains(set.Hz) ? $"{set.Hz} Hz" : Same, v => set.Hz = v == Most ? -1 : v == Same ? 0 : int.Parse(v.Split(' ')[0]));
        var sounds = Sound.Outputs();
        if (set.Sound.Length > 0 && !sounds.Any(s => s.Id == set.Sound)) sounds.Add((set.Sound, set.SoundName + " (not connected)"));
        Combo("Sound output", sounds.Select(s => s.Name).Prepend(Same).ToArray(), sounds.FirstOrDefault(s => s.Id == set.Sound).Name ?? Same, v => (set.Sound, set.SoundName) = v == Same ? ("", "") : (sounds.First(s => s.Name == v).Id, v));
        Combo("Theme of the Cockpit", Theme.AccentNames.Prepend(Same).ToArray(), set.Theme.Length > 0 ? set.Theme : Same, v => set.Theme = v == Same ? "" : v);
        Note("The refresh rate changes on the screen the game is on. Some games in exclusive fullscreen flicker once when it does.");
    }

    /// <summary>Applies what was just set and builds the page again, once the click is dealt with.</summary>
    void Again(string page) => BeginInvoke(() => { Changed(); ShowPage(page); });

    void Warn(string text)
    {
        var l = new Label { Left = 28, Top = _y, Width = 540, Height = 40, ForeColor = Theme.Get("Ice").Warn, Text = text };
        _content.Controls.Add(l);
        _y += 44;
    }

    /// <summary>How a connection is doing, kept up to date while the page is open.</summary>
    void State(string which)
    {
        if (_host.LinkState(which).Length == 0) return; // switched off
        var l = new Label { Left = 46, Top = _y - 4, Width = 520, Height = 36, ForeColor = Dark.Dim, Font = new Font("Segoe UI", 9f) };
        void Set() { string s = _host.LinkState(which); l.Text = s; l.ForeColor = s == "Connected" ? Theme.Get("Ice").Good : Theme.Get("Ice").Warn; }
        Set();
        var t = new System.Windows.Forms.Timer { Interval = 1000 };
        t.Tick += (_, _) => Set();
        t.Start();
        l.Disposed += (_, _) => t.Dispose();
        _content.Controls.Add(l);
        _y += 34;
    }

    void Field(string name, string value, bool secret, Action<string> set)
    {
        _content.Controls.Add(new Label { Text = name, Left = 28, Top = _y + 4, Width = 170 });
        var box = new System.Windows.Forms.TextBox { Left = 210, Top = _y, Width = 340, Text = value, UseSystemPasswordChar = secret, MaxLength = 200, BackColor = Dark.Field, ForeColor = Dark.Text, BorderStyle = BorderStyle.FixedSingle };
        string was = value;
        // When the box is left, not with every letter: each change starts the connection again.
        void Take() { if (box.Text == was) return; was = box.Text; set(box.Text); Changed(); }
        box.Leave += (_, _) => Take();
        box.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { Take(); e.SuppressKeyPress = true; } };
        _content.Controls.Add(box);
        _y += 34;
    }

    void Number(string name, int from, int to, int value, Action<int> set)
    {
        _content.Controls.Add(new Label { Text = name, Left = 28, Top = _y + 4, Width = 170 });
        var box = new NumericUpDown { Left = 210, Top = _y, Width = 110, Minimum = from, Maximum = to, Value = Math.Clamp(value, from, to), BackColor = Dark.Field, ForeColor = Dark.Text };
        box.Leave += (_, _) => { if ((int)box.Value == value) return; value = (int)box.Value; set(value); Changed(); };
        _content.Controls.Add(box);
        _y += 34;
    }

    void AlertsPage()
    {
        Header("WHAT TO ALERT ON");
        Check("Smart alerts (heat, stutter, memory, FPS drops)", C.Alerts, v => C.Alerts = v);
        Check("Hardware health: throttling and failing parts", C.HealthWatch, v => C.HealthWatch = v);
        Check("Windows errors: crashes, disk, driver, hardware faults", C.EventWatch, v => C.EventWatch = v);
        Check("Network lag alerts (ping and packet loss)", C.NetWatch, v => C.NetWatch = v);
        Check("Read alerts out loud", C.Voice, v => C.Voice = v);
        Check("Weekly report on the first day of a new week", C.WeekReport, v => C.WeekReport = v);
        Check("Learn from earlier sessions: what is normal, which alerts are right", C.Learn, v => C.Learn = v);
        Slider("How long alerts stay", 50, 300, C.AlertTime, v => C.AlertTime = v, v => v == 100 ? "normal" : $"{v / 100.0:0.##}×");

        Header("COLOUR THRESHOLDS");
        Note("Readings turn amber at the first number and red at the second.");
        Pair("CPU temperature (°C)", 40, 110, C.CpuWarn, C.CpuHot, (a, b) => { C.CpuWarn = a; C.CpuHot = b; });
        Pair("GPU temperature (°C)", 40, 110, C.GpuWarn, C.GpuHot, (a, b) => { C.GpuWarn = a; C.GpuHot = b; });
        Pair("Ping (ms)", 10, 1000, C.PingWarn, C.PingHot, (a, b) => { C.PingWarn = a; C.PingHot = b; });
    }

    /// <summary>How hard NotchHUD works: a choice of three, and every number of it on its own.</summary>
    void PerformancePage()
    {
        string[] speeds = { "Light", "Balanced", "Smooth", "Custom" };
        ComboBox? speed = null;
        bool quiet = false;
        // A number set on its own turns the choice into Custom, or into the one it now matches.
        void Own(Action set) { set(); C.Speed = C.SpeedOf(); if (speed != null) { quiet = true; speed.SelectedItem = C.Speed; quiet = false; } }
        Combo("Performance", speeds, C.Speed, v =>
        {
            if (quiet || v == "Custom") return;
            C.UseSpeed(v);
            BeginInvoke(() => ShowPage("Performance")); // the numbers below show the new choice
        });
        speed = _content.Controls.OfType<ComboBox>().Last();
        Note("Light uses the least processor and graphics card time, Smooth moves most smoothly. Balanced is how NotchHUD has always run. FPS, frame times and stutters are measured the same in all of them: only how often NotchHUD reads and draws changes.");

        string[] rates = { "4 a second", "2 a second", "1 a second" };
        int Rate(string v) => v[0] - '0';
        string RateText(int n) => $"{n} a second";

        Header("THE NOTCH");
        Combo("New readings shown", rates, RateText(C.UpdateRate), v => Own(() => C.UpdateRate = Rate(v)));
        Slider("Animation frame rate", 15, 60, C.AnimFps, v => Own(() => C.AnimFps = v), v => $"{v} fps");
        Note("The top frame rate while the notch opens, closes and counts to a new number. It rests in between.");
        Slider("Theme motion frame rate", 5, 60, C.MotionFps, v => Own(() => C.MotionFps = v), v => $"{v} fps");
        Note("Living themes redraw at this rate once the notch has settled. Lower uses less CPU.");

        Header("SENSORS");
        string[] reads = { "every second", "every 2 seconds", "every 5 seconds" };
        string ReadText(int n) => n == 1 ? "every second" : $"every {n} seconds";
        Combo("Read the sensors", reads, ReadText(C.SensorSec), v => Own(() => C.SensorSec = v == "every second" ? 1 : v[6] - '0'));
        Note("Temperatures, clocks, loads and power. Reading them less often saves processor time; alerts for heat and slowing down then come a little later.");

        Header("MEMORY");
        Combo("Low memory mode", new[] { "Automatic", "Always", "Off" }, C.LowMemory, v => C.LowMemory = v);
        Note("When the PC is short of memory, NotchHUD gives back what it does not use, lets Windows take its memory before the game's, and rests moving themes and music effects. It reads the sensors every 2 seconds and draws less often. FPS, frame times and stutters are measured the same. Automatic starts it below 1 to 2 GB of free memory, depending on the PC, and ends it after a minute with room again.");

        Header("THE COCKPIT");
        Slider("Moving lyrics", 10, 144, C.CockpitFps, v => Own(() => C.CockpitFps = v), v => $"{v} fps");
        Note("The top frame rate of the lyrics while they move, in a game too. Never more than the screen shows.");
        Combo("While a game runs", rates, RateText(C.CockpitGameRate), v => Own(() => C.CockpitGameRate = Rate(v)));
        Note("How often the Cockpit is drawn with new readings while you play. Without a game it follows the notch.");
    }

    void StartupPage()
    {
        Header("SYSTEM");
        Check("Check GitHub for updates", C.CheckUpdates, v => C.CheckUpdates = v);
        var auto = new CheckBox { Text = "Start with Windows", Left = 28, Top = _y, Width = Row - 28, Height = 30, Checked = Autostart.IsEnabled(), Switch = true };
        bool undoing = false;
        auto.CheckedChanged += (_, _) =>
        {
            if (undoing) return;
            string error = Autostart.Set(auto.Checked);
            if (error.Length == 0) return;
            undoing = true;
            auto.Checked = !auto.Checked;
            undoing = false;
            MessageBox.Show(this, $"Windows did not change it: {error}.\n\nNotchHUD starts with Windows through the task scheduler. Check that NotchHUD runs as administrator and that the Task Scheduler service is running, then try again.", "Start with Windows");
        };
        _content.Controls.Add(auto);
        _y += 34;
    }

    void HotkeysPage()
    {
        Header("HOTKEYS");
        Note("Click a box and press the new keys. Esc keeps the old ones, Backspace removes the shortcut.");
        var warnings = new Dictionary<string, Label>();
        void ShowTaken()
        {
            foreach (var (id, label) in warnings) label.Text = _host.HotkeyTaken(id) ? "used by another program" : "";
        }
        foreach (var command in Hotkeys.Commands)
        {
            _content.Controls.Add(new Label { Text = command.Name, Left = 28, Top = _y + 4, Width = 226 });
            var box = new HotkeyBox(Hotkeys.For(C, command.Id)) { Left = 256, Top = _y, Width = 150 };
            var warning = new Label { Left = 414, Top = _y + 4, Width = 160, ForeColor = Theme.Get("Ice").Warn, Font = new Font("Segoe UI", 8.5f) };
            warnings[command.Id] = warning;
            box.Enter += (_, _) => _host.PauseHotkeys();
            box.Leave += (_, _) => { _host.ApplyHotkeys(); if (!IsDisposed) ShowTaken(); };
            box.Picked += keys =>
            {
                // The same keys cannot do two things: the other command loses them.
                foreach (var other in Hotkeys.Commands)
                    if (keys.Length > 0 && other.Id != command.Id && Hotkeys.For(C, other.Id) == keys) C.Hotkeys[other.Id] = "";
                if (keys == command.Default) C.Hotkeys.Remove(command.Id); else C.Hotkeys[command.Id] = keys;
                C.Save();
                _host.ApplyHotkeys();
                BeginInvoke(() => ShowPage("Hotkeys"));
            };
            _content.Controls.Add(box);
            _content.Controls.Add(warning);
            _y += 32;
        }
        ShowTaken();
        Btn("Default shortcuts", 28, _y + 4, 160, () =>
        {
            C.Hotkeys.Clear();
            C.Save();
            _host.ApplyHotkeys();
            ShowPage("Hotkeys");
        });
        _y += 48;
    }

    void PrivacyPage()
    {
        Header("HELP IMPROVE NOTCHHUD");
        Note("Sends measurements of your parts and of games in NotchHUD's list to its developer, once a day at most: no name, no files, no times. A new report replaces the last one.");
        // Asked here means asked: the question does not come up any more.
        Check("Send anonymous measurements", C.Improve, v => (C.Improve, C.ImproveAsked) = (v, true));
        Check("Also name games and apps NotchHUD doesn't know yet", C.ImproveNames, v => C.ImproveNames = v);
        Note("Only games from Steam or Epic, by their store name, and apps signed by their publisher, by product and publisher. Programs without either are never named. So that support for them can be added.");
        Btn("What is sent?", 28, _y, 160, async () =>
        {
            var m = await Task.Run(() => _host.ImproveMessage(C.ImproveId));
            if (!IsDisposed) Community.Show(this, m);
        });
        Dress.Danger(Btn("Delete what was sent", 196, _y, 210, async () =>
        {
            if (MessageBox.Show(this, "Switch this off and delete everything this PC has sent for improving NotchHUD?", "Delete what was sent", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string trouble = await Improve.Delete(C);
            if (IsDisposed) return;
            MessageBox.Show(this, trouble.Length > 0 ? trouble : "Everything this PC sent is deleted", "Delete what was sent");
            if (!IsDisposed && _page == "Privacy and data") ShowPage("Privacy and data");
        }));
        _y += 40;
        if (C.ImproveSent != default) Note($"Last sent: {Dark.Day(C.ImproveSent)}");

        Header("DATA");
        Btn("Open data folder", 28, _y, 160, () =>
        {
            try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), Log.Folder) { UseShellExecute = true }); } catch { }
        });
        Btn("Problems and fixes…", 28, _y + 40, 210, () => _host.ShowProblems());
        Dress.Danger(Btn("Reset this profile's layout", 196, _y, 290, () =>
        {
            if (MessageBox.Show(this, $"Put every layout of \"{_host.ProfileInUse}\" back to the default?", "Reset layout",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            C.Layout = new LayoutSet();
            Changed();
        }));
        _y += 84;
    }

    // ------------------------------------------------------------- profiles io

    void ExportProfile(Profile? p)
    {
        if (p == null) return;
        using var dlg = new SaveFileDialog
        {
            Title = "Export profile", Filter = "NotchHUD profile (*.json)|*.json", FileName = $"NotchHUD {p.Name}.json",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            if (string.Equals(p.Name, _host.ProfileInUse, StringComparison.OrdinalIgnoreCase)) p.CaptureFrom(C);
            File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(p, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { FileError(this, "The profile could not be saved", ex, "Export profile"); }
    }

    void ImportProfile()
    {
        using var dlg = new OpenFileDialog { Title = "Import profile", Filter = "NotchHUD profile (*.json)|*.json|All files|*.*" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var p = JsonSerializer.Deserialize<Profile>(File.ReadAllText(dlg.FileName)) ?? throw new InvalidDataException("empty file");
            p.Layout = (p.Layout ?? new LayoutSet()).Normalized();
            p.Accent = Theme.Get(p.Accent).Name;
            p.Position = p.Position is "Left" or "Right" ? p.Position : "Center";
            p.Scale = Math.Clamp(p.Scale, 0.7, 1.8);
            p.Opacity = Math.Clamp(p.Opacity, 40, 100);
            p.OffsetX = Math.Clamp(p.OffsetX, -600, 600);
            string name = _host.UniqueProfileName(string.IsNullOrWhiteSpace(p.Name) ? Path.GetFileNameWithoutExtension(dlg.FileName) : p.Name);
            p.Name = name;
            _selectedProfile = name;
            _host.AddProfile(p, use: false);
            ShowPage("Profiles");
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or NullReferenceException)
        {
            MessageBox.Show(this, "That file is not a NotchHUD profile, or it is damaged.\n\nWhat to do: choose a .json file that was saved with Export… on this page. If it was sent to you, ask for it again.", "Import profile");
        }
        catch (Exception ex) { FileError(this, "The file could not be opened", ex, "Import profile"); }
    }

    /// <summary>Says why a file could not be saved or opened, and what to do.</summary>
    internal static void FileError(IWin32Window owner, string what, Exception ex, string title)
    {
        var r = Explain.File(ex);
        Log.Write($"{title}: {ex.Message}");
        MessageBox.Show(owner, $"{what}: {r.Short}.\n\nWhy: {r.Why}\n\nWhat to do:\n{string.Join("\n", r.Fix.Select(f => "•  " + f))}", title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // ------------------------------------------------------------- controls

    void Title(string text)
    {
        _content.Controls.Add(new Label
        {
            Text = text, Left = 26, Top = _y, AutoSize = true, ForeColor = Dark.Text, Font = new Font("Segoe UI Semibold", 15f),
        });
        _y += 46;
    }

    void ProfileNote()
    {
        string text = _host.ProfileByGame && _host.CurrentGame is { } g
            ? $"Changes here go into the profile \"{_host.ProfileInUse}\", which {g.Name} is using right now."
            : $"Changes here go into the profile \"{_host.ProfileInUse}\".";
        Note(text);
    }

    /// <summary>Where a row of the page ends at the right: a switch or a button there lines up with the others.</summary>
    const int Row = 560;

    /// <summary>A new section: its name, small and quiet, on a card of its own that ends where the next one begins.</summary>
    void Header(string text)
    {
        EndCard();
        _y += 10;
        _cards.Add((_y, -1));
        _y += 12;
        _content.Controls.Add(new Label
        {
            Text = text, Left = 28, Top = _y, Width = 520, Height = 20, ForeColor = Dark.Dim, Font = new Font("Segoe UI Semibold", 8f),
        });
        _y += 28;
    }

    /// <summary>The card of the section ends here.</summary>
    void EndCard()
    {
        if (_cards.Count == 0 || _cards[^1].Bottom >= 0) return;
        _y += 8;
        _cards[^1] = (_cards[^1].Top, _y);
    }

    void Note(string text)
    {
        var l = new Label { Text = text, Left = 28, Top = _y, Width = 536, ForeColor = Dark.Dim, Font = new Font("Segoe UI", 9f) };
        // Measured as it will be on this screen, and taken back to the numbers of the page.
        float k = DeviceDpi / 96f;
        using (var g = CreateGraphics())
            l.Height = (int)Math.Ceiling(g.MeasureString(L.T(text), l.Font, (int)(l.Width * k)).Height / k) + 4;
        _content.Controls.Add(l);
        _y += l.Height + 6;
    }

    void Combo(string label, string[] items, string value, Action<string> set, bool apply = true, string? note = null)
    {
        _content.Controls.Add(new Label { Text = label, Left = 28, Top = _y + 4, Width = 170 });
        var box = new ComboBox
        {
            Left = 210, Top = _y, Width = 260, DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text, MaxDropDownItems = 16,
        };
        DarkCombo(box);
        box.Items.AddRange(items);
        box.SelectedItem = items.Contains(value) ? value : items[0];
        box.SelectedIndexChanged += (_, _) => { set((string)box.SelectedItem!); if (apply) Changed(); };
        _content.Controls.Add(box);
        if (note != null) _content.Controls.Add(new Label { Text = note, Left = 480, Top = _y + 4, Width = 100, ForeColor = Dark.Dim, Font = new Font("Segoe UI", 8.5f) });
        _y += 38;
    }

    void Slider(string label, int min, int max, int value, Action<int> set, Func<int, string> show)
    {
        _content.Controls.Add(new Label { Text = label, Left = 28, Top = _y + 4, Width = 170 });
        var shown = new Label { Left = 480, Top = _y + 4, Width = 90, ForeColor = Dark.Dim, Text = show(Math.Clamp(value, min, max)) };
        var bar = new TrackBar
        {
            Left = 202, Top = _y - 2, Width = 276, Minimum = min, Maximum = max, TickStyle = TickStyle.None,
            Value = Math.Clamp(value, min, max), AutoSize = false, Height = 30,
            SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10),
        };
        bar.ValueChanged += (_, _) => { set(bar.Value); shown.Text = show(bar.Value); Changed(); };
        _content.Controls.Add(bar);
        _content.Controls.Add(shown);
        _y += 40;
    }

    /// <summary>A setting that is on or off: its text at the left, a switch at the right. A long text takes two lines.</summary>
    void Check(string label, bool value, Action<bool> set)
    {
        var box = new CheckBox { Text = label, Left = 28, Top = _y, Width = Row - 28, Checked = value, Switch = true };
        float k = DeviceDpi / 96f;
        int high = TextRenderer.MeasureText(box.Text, box.Font, new Size((int)((box.Width - CheckBox.SwitchRoom) * k), 9999), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height;
        box.Height = Math.Max(30, (int)Math.Ceiling(high / k) + 10);
        box.CheckedChanged += (_, _) => { set(box.Checked); Changed(); };
        _content.Controls.Add(box);
        _y += box.Height + 4;
    }

    /// <summary>Two linked numbers: amber from, red from. The second is kept above the first.</summary>
    void Pair(string label, int min, int max, int warn, int hot, Action<int, int> set)
    {
        _content.Controls.Add(new Label { Text = label, Left = 28, Top = _y + 4, Width = 170 });
        NumericUpDown Num(int left, int value) => new()
        {
            Left = left, Top = _y, Width = 70, Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max),
            BackColor = Dark.Field, ForeColor = Dark.Text, BorderStyle = BorderStyle.FixedSingle,
        };
        var a = Num(262, warn);
        var b = Num(424, hot);
        _content.Controls.Add(new Label { Text = "amber", Left = 210, Top = _y + 4, Width = 30, ForeColor = Theme.Get("Ice").Warn, AutoSize = true });
        _content.Controls.Add(new Label { Text = "red", Left = 360, Top = _y + 4, Width = 30, ForeColor = Theme.Get("Ice").Hot, AutoSize = true });
        void Update(object? sender, EventArgs e)
        {
            if (b.Value <= a.Value)
            {
                if (sender == a) b.Value = Math.Min(max, a.Value + 1);
                else a.Value = Math.Max(min, b.Value - 1);
            }
            set((int)a.Value, (int)b.Value);
            Changed();
        }
        a.ValueChanged += Update;
        b.ValueChanged += Update;
        _content.Controls.Add(a);
        _content.Controls.Add(b);
        _y += 36;
    }

    /// <summary>Draws a drop-down list in the dark palette (Windows paints it white otherwise).</summary>
    internal static void DarkCombo(ComboBox box)
    {
        box.DrawMode = DrawMode.OwnerDrawFixed;
        box.ItemHeight = box.LogicalToDeviceUnits(20);
        box.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using var back = new SolidBrush(hot ? Color.FromArgb(64, 64, 72) : Dark.Field);
            e.Graphics.FillRectangle(back, e.Bounds);
            TextRenderer.DrawText(e.Graphics, L.T(box.Items[e.Index]?.ToString()), box.Font,
                new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 4, e.Bounds.Height),
                box.Enabled ? Dark.Text : Dark.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        };
    }

    Button Btn(string text, int x, int y, int w, Action click)
    {
        var b = new Button
        {
            Text = text, Left = x, Top = y, Width = w, Height = 32, FlatStyle = FlatStyle.Flat,
            BackColor = Dark.Field, ForeColor = Dark.Text, Cursor = Cursors.Hand,
        };
        b.FlatAppearance.BorderColor = Dark.Edge;
        b.FlatAppearance.MouseOverBackColor = Dark.Hover;
        b.Click += (_, _) => click();
        _content.Controls.Add(b);
        return b;
    }

    /// <summary>A small picture of the theme: its body, edge and colours.</summary>
    static void PaintSwatch(Graphics g, Rectangle r, ThemeSpec t)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var body = new RectangleF(r.X + 1, r.Y + 1, 300, r.Height - 3);
        using (var path = RoundRect(body, t.Shape == Shape.Pill ? body.Height / 2 : t.Shape is Shape.Slab or Shape.Blade ? 3 : 12))
        {
            using (var b = new LinearGradientBrush(body, t.BodyTop, t.BodyBottom, LinearGradientMode.Vertical)) g.FillPath(b, path);
            if (t.Edge != Edge.None)
                using (var eb = new LinearGradientBrush(body, t.Accent, t.Accent2, LinearGradientMode.Horizontal))
                using (var pen = new Pen(eb, 1.5f))
                    g.DrawPath(pen, path);
        }
        using (var f = new Font(Theme.Font(t.NumBold, "Bahnschrift SemiBold"), 17f, GraphicsUnit.Pixel))
        using (var lf = new Font(Theme.Font(t.NumRegular, "Bahnschrift"), 11f, GraphicsUnit.Pixel))
        using (var ink = new SolidBrush(t.Ink))
        using (var label = new SolidBrush(t.Label))
        using (var good = new SolidBrush(t.Good))
        {
            g.DrawString("144", f, ink, body.X + 16, body.Y + 11);
            g.DrawString("FPS", lf, label, body.X + 56, body.Y + 16);
            g.DrawString("CPU", lf, label, body.X + 104, body.Y + 16);
            g.DrawString("64°", f, good, body.X + 132, body.Y + 11);
        }
        using (var pen = new Pen(t.Accent, 2f))
        {
            var pts = new[] { 0, 2, 1, 3, 1, 9, 1, 2, 4, 1, 2 }.Select((v, i) => new PointF(body.X + 186 + i * 9, body.Bottom - 12 - v * 2)).ToArray();
            g.DrawLines(pen, pts);
        }
        float x = body.Right + 16;
        foreach (var c in new[] { t.Accent, t.Accent2, t.Accent3, t.Good, t.Warn, t.Hot })
        {
            using var b = new SolidBrush(c);
            g.FillEllipse(b, x, r.Y + r.Height / 2f - 9, 18, 18);
            x += 26;
        }
    }

    static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>Shows a shortcut and takes the next key combination pressed in it.</summary>
sealed class HotkeyBox : TextBox
{
    readonly string _keys;

    /// <summary>New keys, or "" to remove the shortcut.</summary>
    public event Action<string>? Picked;

    public HotkeyBox(string keys)
    {
        _keys = keys;
        ReadOnly = true;
        BackColor = Dark.Field;
        ForeColor = Dark.Text;
        BorderStyle = BorderStyle.FixedSingle;
        TextAlign = HorizontalAlignment.Center;
        TabStop = false; // opening the page must not start listening for keys
        Cursor = Cursors.Hand;
        ShowKeys();
    }

    void ShowKeys() => Text = _keys.Length > 0 ? _keys : "none";

    protected override void OnEnter(EventArgs e) { base.OnEnter(e); Text = "press keys…"; }
    protected override void OnLeave(EventArgs e) { ShowKeys(); base.OnLeave(e); }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { ShowKeys(); Parent?.Focus(); return true; }
        if (keyData is Keys.Back or Keys.Delete) { Picked?.Invoke(""); return true; }
        if (Hotkeys.Describe(keyData) is { } keys) Picked?.Invoke(keys);
        else if ((keyData & Keys.Modifiers) == 0) Text = "add Ctrl or Alt";
        return true;
    }
}

/// <summary>A one-line text prompt.</summary>
static class Prompt
{
    public static string? Ask(IWin32Window owner, string title, string question, string value)
    {
        using var f = new Form();
        Dark.Apply(f, title, new Size(380, 140));
        f.FormBorderStyle = FormBorderStyle.FixedDialog;
        f.MaximizeBox = f.MinimizeBox = false;
        f.StartPosition = FormStartPosition.CenterParent;
        f.Controls.Add(new Label { Text = question, Left = 18, Top = 16, Width = 340 });
        var box = new TextBox { Left = 18, Top = 42, Width = 340, Text = value, BackColor = Dark.Field, ForeColor = Dark.Text, BorderStyle = BorderStyle.FixedSingle };
        var ok = new Button { Text = "OK", Left = 192, Top = 88, Width = 80, DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat };
        var cancel = new Button { Text = "Cancel", Left = 278, Top = 88, Width = 80, DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat };
        f.Controls.AddRange(new Control[] { box, ok, cancel });
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        box.SelectAll();
        return f.ShowDialog(owner) == DialogResult.OK && box.Text.Trim().Length > 0 ? box.Text.Trim() : null;
    }
}
