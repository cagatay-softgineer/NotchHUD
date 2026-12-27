using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>The shared look of lists and buttons: it must not change what a click, a key or a tick does.</summary>
static class DressTestsMain
{
    static int ok, bad;
    static void Is(bool c, string what)
    {
        if (c) ok++;
        else { bad++; Console.WriteLine("FAIL " + what); }
    }

    [DllImport("user32.dll")] static extern nint SendMessageW(IntPtr h, int m, nint a, nint b);
    [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, int m, nint a, nint b);
    [DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr p, uint f);
    static void Pump(int ms = 60) { var w = Stopwatch.StartNew(); do { Application.DoEvents(); Thread.Sleep(5); } while (w.ElapsedMilliseconds < ms); }
    /// <summary>The release waits in the queue before the press: a list looks for it there, else it would wait for the real mouse.</summary>
    static void Press(Control c, nint at) { PostMessageW(c.Handle, 0x202, 0, at); SendMessageW(c.Handle, 0x201, 1, at); Pump(); }
    static nint At(int x, int y) => (nint)((y << 16) | (x & 0xffff));
    static Bitmap Shot(Control c) { var b = new Bitmap(c.Width, c.Height); c.DrawToBitmap(b, new Rectangle(0, 0, c.Width, c.Height)); return b; }
    static bool Has(Bitmap b, Rectangle r, Func<Color, bool> want)
    {
        for (int y = Math.Max(0, r.Top); y < Math.Min(b.Height, r.Bottom); y++) for (int x = Math.Max(0, r.Left); x < Math.Min(b.Width, r.Right); x++) if (want(b.GetPixel(x, y))) return true;
        return false;
    }
    static bool Bright(Color c) => c.R > 200 && c.G > 200 && c.B > 200;

    static T Find<T>(Control c) where T : Control => c.Controls.OfType<T>().FirstOrDefault() ?? c.Controls.Cast<Control>().Select(Find<T>).FirstOrDefault(x => x != null)!;

    /// <summary>The report of a session: events land where they belong, and odd or old sessions open as well.</summary>
    static void Reports()
    {
        var m = ReportHead.Parse("107:06  FPS drop · 25 now · 137 average");
        Is(m is { Sec: 6426, Kind: 2 } && m.Text == "FPS drop · 25 now · 137 average", "past an hour: " + m);
        Is(ReportHead.Parse("0:24  Loading screen ended · 10 s, left out of the stats").Kind == 0 && ReportHead.Parse("9:13  Video memory filling up · full in about 63 s").Kind == 1 && ReportHead.Parse("something else").Text == "" && ReportHead.Parse("").Text == "" && ReportHead.Parse("99999999999:00  x").Text == "", "kinds, and lines that are no events");
        SessionRecord R(Action<SessionRecord>? more = null) { var r = new SessionRecord { Game = "G", Start = new DateTime(2020, 1, 1), Seconds = 1200, Avg = 100, Low1 = 60, Low01 = 40, Smoothness = 70, Stutters = 9, Curve = Enumerable.Repeat(100, 20).ToList(), CurveSec = 60, Events = new() { "1:30  Stutter · 3 frame spikes in 10 s", "1:59  FPS drop · 40 now", "90:00  later than the curve goes" } }; more?.Invoke(r); return r; }
        using (var h = new ReportHead(R())) Is(h.At(1).Count == 2 && h.At(0).Count == 0 && h.At(19).Count == 1, "events in their step");
        var odd = new (string, SessionRecord)[]
        {
            ("usual", R()), ("no curve", R(r => r.Curve = null)), ("no events", R(r => r.Events = new())), ("all zero", R(r => { r.Curve = new List<int>(new int[8]); r.Avg = r.Low1 = r.Low01 = 0; })),
            ("enormous", R(r => { r.Curve = Enumerable.Range(0, 60).Select(i => i * 1000).ToList(); r.CurveSec = 3600; r.Avg = 99999; r.Stutters = 1234567; r.Game = new string('W', 300); })), ("short", R(r => { r.Seconds = 5; r.Curve = new() { 1, 2, 3 }; })), ("not numbers", R(r => (r.Avg, r.Low1) = (float.NaN, float.PositiveInfinity))),
        };
        foreach (string lang in new[] { "en", "tr", "de", "es" })
        {
            L.Use(lang);
            foreach (var (name, r) in odd)
                try
                {
                    using var f = new ReportForm(r) { StartPosition = FormStartPosition.Manual, Location = new Point(-14000, -9000), ShowInTaskbar = false };
                    f.Show();
                    var head = f.Controls.OfType<ReportHead>().Single();
                    foreach (int w in new[] { 1600, 820, 620 }) { f.Width = w; for (int i = -1; i < 60; i += 20) { head.Point(i); Shot(head).Dispose(); } }
                    ok++;
                }
                catch (Exception ex) { Is(false, $"{lang} {name}: {ex.GetType().Name} {ex.Message}"); }
        }
        // What a timeline is made of most, in every language: a piece between two dots that is not known stays English.
        string[] lines =
        {
            "Stutter · 7 frame spikes in 10 s", "Stutter · 7 frame spikes in 10 s · memory is nearly full", "Stutter · 7 frame spikes in 10 s · the game was compiling shaders", "FPS drop · 71 now · 164 average", "FPS drop · 71 now · 164 average · a heavier scene for the graphics card",
            "Game froze · 1.2 s without a new frame", "Video memory filling up · full in about 71 s · lower texture quality", "Video memory full · 3.8 / 3.9 GB · lower texture quality", "CPU heating up · 84° now · 90° in about 1 min · check the cooler", "GPU clocks dropping · 390 MHz under full load · held back by a power or driver limit",
            "Background load · chrome is using 9% of the CPU · close it while you play", "Stutter on a timer · a hitch every 8.9 s · close monitoring or RGB software one by one", "V-Sync is halving your FPS · locked at 100 on a 200 Hz display · use FreeSync or a frame cap instead", "22% below your usual · 131 vs 168 FPS", "Memory nearly full · 30.0 / 31.1 GB in use · close other programs",
            "Loading screen ended · 10 s, left out of the stats", "Mostly smooth session at 121 FPS, 19% below last time, 66 stutters.", "Smooth session at 99 FPS, in line with your usual.", "Smooth run at 100 FPS.", "Rough session at 44 FPS, 69 stutters mostly during throttling.", "CPU running hot · 92° · the limit is 95° · check the cooler", "Rough session at 188 FPS, 14% above your usual, 3232 stutters. Limited by the graphics card. Froze 3 times. 2 loading screens left out of the numbers.",
        };
        var english = new System.Text.RegularExpressions.Regex(@"\b(the|is|are|in|of|and|at|session|run|usual|stutters|now|average|about|under|your|while|without|out|frame|full|below|above|close|check|lower|limit|by|times|loading|screens?|cooler|locked)\b");
        foreach (string lang in new[] { "tr", "de", "es" })
        {
            L.Use(lang);
            foreach (string line in lines)
            {
                string t = L.T(line);
                Is(!english.IsMatch(t.Replace("in 10 s", "").Replace("Boost", "")) || lang == "de" && !System.Text.RegularExpressions.Regex.IsMatch(t, @"\b(the|is|are|and|now|average|about|frame|full|above|below|check|lower|session|usual|stutters)\b"), $"{lang}: {t}");
            }
        }
        L.Use("en");
    }

    /// <summary>The replay's bar of reasons: right numbers, and a click that filters the list and nothing else.</summary>
    /// <summary>An empty history has no scroll bar, which would draw lines down to its end. With sessions the columns are as wide as they were meant.</summary>
    static void Empty()
    {
        History.Remove(History.All().ToList());
        using var f = new HistoryForm { StartPosition = FormStartPosition.Manual, Location = new Point(-14000, -9000), ShowInTaskbar = false };
        f.Show();
        var l = f.Controls.OfType<ListView>().Concat(f.Controls.Cast<Control>().SelectMany(c => c.Controls.OfType<ListView>())).First();
        for (int i = 0; i < 6; i++) { Application.DoEvents(); Thread.Sleep(20); }
        int Sum() => l.Columns.Cast<ColumnHeader>().Sum(c => c.Width);
        Is(l.Items.Count == 0 && Sum() <= l.ClientSize.Width, $"empty: the columns take {Sum()} of {l.ClientSize.Width}");
        for (int i = 0; i < 40; i++) l.Items.Add(new ListViewItem(Enumerable.Repeat("x", l.Columns.Count).ToArray()));
        Dress.Refit(l);
        Is(l.Columns[^1].Width >= 300, "with sessions the summary has room again: " + l.Columns[^1].Width);
    }

    static void Breakdown()
    {
        var t = new Recording { Game = "G", Start = DateTime.Now, App = "9" };
        for (int i = 0; i < 1500; i++)
        {
            int k = i % 50 == 25 ? i / 50 % 5 : -1; // 30 moments: 6 of each
            t.Add(new Second { At = i, Fps = 100, Worst = k >= 0 ? 80 + i / 50 : 12, Stutters = k >= 0 ? 1 : 0, Cpu = k == 2 ? 60 : 20, Own = k == 2 ? 58 : 18, Core = 50, Gpu = 95, Vram = 50, Ram = 40, CpuClock = 5000, Pause = k == 0 ? 70 : 0, Shaders = k == 1 ? 75 : 0, Disk = k == 3 ? 40 : 0 });
        }
        var n = Replay.Count(Replay.Moments(t));
        Is(n.SequenceEqual(new[] { 6, 6, 6, 6, 0, 0, 0, 6 }), "families: " + string.Join(" ", n));
        using var f = new ReplayForm(new(), null, t) { StartPosition = FormStartPosition.Manual, Location = new Point(-14000, -9000), ShowInTaskbar = false };
        f.Show();
        Pump(200);
        var bar = Find<ReplayForm.Reasons>(f);
        var list = f.Controls.OfType<Panel>().SelectMany(p => p.Controls.OfType<ListView>()).First(l => l.Columns[2].Text == "Most likely");
        Is(list.Items.Count == 30 && list.SelectedIndices.Count == 1, "all of them at first: " + list.Items.Count);
        void Click(int x, int y) { Press(bar, At(x, y)); Pump(); }
        int row = bar.LogicalToDeviceUnits(32);
        Shot(bar).Dispose(); // a window outside the screens is never painted, and the names lie where they were painted
        Click(bar.LogicalToDeviceUnits(40), row);
        Is(bar.Chosen == 0 && list.Items.Count == 6 && list.Items.Cast<ListViewItem>().All(i => i.SubItems[2].Text.Contains("Java")), "only Java after a click: " + list.Items.Count);
        list.Items[2].Selected = true;
        Pump();
        Is(Find<ReplayForm.Reasons>(f).Chosen == 0 && list.SelectedIndices[0] == 2, "choosing in the shorter list");
        SendMessageW(bar.Handle, 0x100, 0x27, 0); SendMessageW(bar.Handle, 0x100, 0x20, 0);
        Pump();
        Is(bar.Chosen is 0 or 1 or -1, "keys do no harm");
        bar.Take(n);
        bar.Choose(7);
        Pump();
        Is(list.Items.Count == 6, "without a reason: " + list.Items.Count);
        bar.Choose(7);
        Pump();
        Is(bar.Chosen == -1 && list.Items.Count == 30, "a second click shows all again");
        foreach (string lang in new[] { "tr", "de", "es" }) { L.Use(lang); Is(Replay.Families.Skip(1).All(x => L.T(x) != x), "families in " + lang); }
        L.Use("en");
        f.Close();
        using var none = new ReplayForm(new(), null, new Recording { Game = "G" }) { StartPosition = FormStartPosition.Manual, Location = new Point(-14000, -9000), ShowInTaskbar = false };
        none.Show();
        Pump();
        Is(true, "an empty recording opens");
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Config.ReadOnly = true;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        using var f = new Form { ShowInTaskbar = false };
        Dark.Apply(f, "test", new Size(700, 500));
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new Point(-14000, -9000); // not where other suites have theirs: a button asks Windows whether something lies over it
        var panel = new Panel { Dock = DockStyle.Fill };
        f.Controls.Add(panel);
        ListView New(int left, int width) { var l = new ListView { View = View.Details, FullRowSelect = true, Left = left, Top = 10, Width = width, Height = 200, BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HideSelection = false }; l.Columns.Add("Name", 100); l.Columns.Add("Number", 60, HorizontalAlignment.Right); l.Columns.Add("Last", 80); return l; }
        var one = New(10, 320);
        one.CheckBoxes = true;
        for (int i = 0; i < 4; i++) one.Items.Add(new ListViewItem(new[] { "row " + i, "" + i, "end" }) { Checked = i == 1 });
        panel.Controls.Add(one);
        int clicks = 0;
        var button = new Button { Text = "&Press", Left = 10, Top = 230, Width = 120, Height = 32, FlatStyle = FlatStyle.Flat, BackColor = Dark.Field, ForeColor = Dark.Text };
        button.Click += (_, _) => clicks++;
        panel.Controls.Add(button);
        var plain = new ListBox { Left = 10, Top = 280, Width = 200, Height = 100, BackColor = Dark.Field, ForeColor = Dark.Text };
        plain.Items.AddRange(new object[] { "a", "b", "c" });
        panel.Controls.Add(plain);
        f.Show();
        Pump(200);

        // ---- lists
        Is(one.OwnerDraw, "a list deep inside is dressed");
        Is(one.Columns.Cast<ColumnHeader>().Sum(c => c.Width) == one.ClientSize.Width, "the last column fills the list");
        var box = one.GetItemRect(0);
        Press(one, At(box.X + 9, box.Y + box.Height / 2));
        Pump();
        Is(one.Items[0].Checked, "a click on the drawn box ticks it");
        var row = one.GetItemRect(2);
        Press(one, At(row.X + 60, row.Y + 5));
        Pump();
        Is(one.Items[2].Selected && !one.Items[2].Checked, "a click beside it only chooses the row");
        using (var b = Shot(one))
        {
            Is(b.GetPixel(row.X + 90, row.Y + 2).ToArgb() != Dark.Back.ToArgb(), "the chosen row can be seen");
            Is(!Has(b, new Rectangle(0, 0, b.Width, row.Y - 2 * row.Height), Bright), "no glaring header");
            var under = one.GetItemRect(3);
            Is(!Has(b, new Rectangle(0, under.Bottom + 3, b.Width, b.Height - under.Bottom - 6), c => c.ToArgb() != Dark.Back.ToArgb()), "nothing is drawn below the last row");
        }
        // one that comes later, to a window that is open
        var late = New(350, 330);
        for (int i = 0; i < 3; i++) late.Items.Add(new ListViewItem(new[] { "x", "1", "y" }));
        panel.Controls.Add(late);
        late.Scale(new SizeF(Dark.Grown(f), Dark.Grown(f))); // as the settings do with a page that is put together later
        Pump(200);
        Is(late.OwnerDraw && late.Columns.Cast<ColumnHeader>().Sum(c => c.Width) == late.ClientSize.Width, "a list added later is dressed too");
        for (int i = 0; i < 60; i++) late.Items.Add(new ListViewItem(new[] { "x" + i, "1", "y" }));
        Pump(200);
        Is(late.Columns.Cast<ColumnHeader>().Sum(c => c.Width) == late.ClientSize.Width, "a scroll bar down the side does not bring another one below");
        using (var b = Shot(late)) Is(!Has(b, new Rectangle(b.Width - 16, 30, 16, b.Height - 40), c => c.R > 225 && c.G > 225 && c.B > 225), "the scroll bar is dark");
        late.Items.Clear();
        Pump();

        // ---- buttons
        button.PerformClick();
        Press(button, At(20, 10));
        Is(clicks == 2, "a button is pressed by code and by mouse: " + clicks);
        button.Enabled = false;
        Pump();
        using (var b = Shot(button)) Is(Has(b, new Rectangle(10, 6, 100, 20), c => c.R is > 100 and < 160 && Math.Abs(c.R - c.B) < 25), "the text of a disabled button can be read");
        Press(button, At(20, 10));
        Is(clicks == 2, "and it does nothing");
        Press(plain, At(20, plain.ItemHeight + 5));
        Is(plain.SelectedIndex == 1, "plain list: " + plain.SelectedIndex);

        Breakdown();
        Empty();
        Reports();
        Is(Sensors.FanName("Fan #1", "IT8", new[] { "Fan #1", "Fan #2" }) == "Fan #1" && Sensors.FanName("Fan #2", "IT8", new[] { "Fan #2", "Fan #2" }) == "Fan #2 (IT8)", "two fans of one name");

        var ticks = new CheckedListBox { Left = 350, Top = 230, Width = 200, Height = 100, BackColor = Dark.Field, ForeColor = Dark.Text, CheckOnClick = true };
        ticks.Items.Add("first", true);
        ticks.Items.Add("second", false);
        panel.Controls.Add(ticks);
        ticks.SelectedIndex = 0;
        Pump();
        using (var b = Shot(ticks)) Is(Has(b, new Rectangle(20, 2, 60, ticks.GetItemHeight(0)), Bright) && b.GetPixel(120, 5).ToArgb() == Dress.Chosen.ToArgb(), "the chosen line of a list to tick can be read");
        Is(ticks.GetItemChecked(0) && !ticks.GetItemChecked(1), "and its ticks are as they were");

        // ---- the date field: dark, and Windows still does the rest
        var date = new DatePicker { Left = 350, Top = 340, Width = 170, Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd  HH:mm", Value = new DateTime(2026, 5, 17, 20, 30, 0) };
        panel.Controls.Add(date);
        Pump();
        using (var b = Shot(date))
        {
            Is(!Has(b, new Rectangle(0, 0, b.Width, b.Height), c => c.R > 245 && c.G > 245) && Has(b, new Rectangle(4, 3, 100, b.Height - 6), Bright), "light text on a dark field");
            b.Save(Path.Combine(Log.Folder, "date.png"));
        }
        date.Focus();
        SendMessageW(date.Handle, 0x100, 0x26, 0); // up: the year is marked first
        Pump();
        Is(date.Value.Year is 2026 or 2027 && date.Value.Month == 5, "keys reach it: " + date.Value);
        uint gdi0 = GetGuiResources(Process.GetCurrentProcess().Handle, 0);
        for (int i = 0; i < 200; i++) Shot(date).Dispose();
        Is(GetGuiResources(Process.GetCurrentProcess().Handle, 0) <= gdi0 + 5, "the date field leaves nothing behind");

        // ---- a long list: fast, and nothing is left behind
        late.BeginUpdate();
        for (int i = 0; i < 1000; i++) late.Items.Add(new ListViewItem(new[] { "game " + i, "" + i, "some words about it" }));
        late.EndUpdate();
        Pump(100);
        using var me = Process.GetCurrentProcess();
        late.Refresh();
        uint before = GetGuiResources(me.Handle, 0);
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++) { late.TopItem = late.Items[i * 4]; late.Refresh(); }
        double each = watch.Elapsed.TotalMilliseconds / 200;
        uint after = GetGuiResources(me.Handle, 0);
        Console.WriteLine($"a list redrawn: {each:0.0} ms, drawing objects {before} -> {after}");
        Is(each < 16, $"scrolling keeps up: {each:0.0} ms");
        Is(after <= before + 5, $"no drawing objects are left behind: {before} -> {after}");
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}
