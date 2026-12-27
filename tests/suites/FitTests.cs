namespace NotchHUD;

/// <summary>Every window as small as it may be made, in every language: nothing to click may be cut off or lie over something else.</summary>
static class FitTestsMain
{
    static int ok, bad;
    static void Is(bool c, string what)
    {
        if (c) ok++;
        else { bad++; Console.WriteLine("FAIL " + what); }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint SendMessageW(IntPtr h, int m, nint a, ref Box b);

    /// <summary>What Windows says when a window comes to a screen with another scaling, with the size it should take there.</summary>
    static void Move(Form f, int dpi)
    {
        float k = dpi / (float)f.DeviceDpi;
        var b = new Box { L = f.Left, T = f.Top, R = f.Left + (int)(f.Width * k), B = f.Top + (int)(f.Height * k) };
        SendMessageW(f.Handle, 0x02E0, dpi | dpi << 16, ref b);
        Application.DoEvents();
    }

    static IEnumerable<Control> All(Control c) => c.Controls.Cast<Control>().SelectMany(x => All(x).Prepend(x));

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = true;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        // "64": as if the screen had half as much again. The letters stay as they are, but every place must grow.
        if (a.Length > 0) Dark.Base = float.Parse(a[0]);
        foreach (string lang in new[] { "en", "tr", "de", "es" })
        {
            L.Use(lang);
            int windows = 0;
            NotchWindow.Drawn = (f, name) =>
            {
                windows++;
                var usual = f.Size;
                if (Dark.Base < 96) Is(f.AutoScaleDimensions.Width / Dark.Base > 1.4f, $"{name} grows");
                foreach (bool small in new[] { false, true })
                {
                    if (small) { if (f.MinimumSize.IsEmpty) continue; f.Size = f.MinimumSize; Application.DoEvents(); }
                    var clicked = All(f).Where(c => c.Visible && c is ButtonBase or ComboBox or TextBox or DateTimePicker or ListControl).ToList();
                    foreach (var c in clicked)
                    {
                        var room = c.Parent!.ClientRectangle;
                        // A page that can be scrolled shows the rest.
                        if (c.Parent is ScrollableControl { AutoScroll: true }) continue;
                        Is(c.Left >= 0 && c.Top >= 0 && c.Right <= room.Right + 1 && c.Bottom <= room.Bottom + 1, $"{lang} {name}{(small ? " small" : "")}: '{Name(c)}' {c.Bounds} does not fit into {room.Size}");
                        foreach (var o in clicked.Where(o => o != c && o.Parent == c.Parent && clicked.IndexOf(o) > clicked.IndexOf(c)))
                            Is(!Rectangle.Inflate(o.Bounds, -1, -1).IntersectsWith(Rectangle.Inflate(c.Bounds, -1, -1)), $"{lang} {name}{(small ? " small" : "")}: '{Name(c)}' lies over '{Name(o)}'");
                        if (c is Button b)
                            Is(TextRenderer.MeasureText(b.Text, b.Font, Size.Empty, TextFormatFlags.NoPadding).Width <= b.Width - 6, $"{lang} {name}: '{Name(c)}' is wider than its button");
                    }
                }
                f.Size = usual;
                foreach (var l in All(f).OfType<System.Windows.Forms.ListView>().Where(l => l.Visible && l.View == View.Details && l.HeaderStyle != ColumnHeaderStyle.None))
                    foreach (ColumnHeader c in l.Columns)
                        Is(c.Text.Length == 0 || TextRenderer.MeasureText(L.T(c.Text), l.Font, Size.Empty, TextFormatFlags.NoPadding).Width <= c.Width - 10, $"{lang} {name}: the head '{L.T(c.Text)}' is cut off at {c.Width}");
                if (Dark.Base == 96 && lang == "en" && f.DeviceDpi == 96) Moved(f, name);
            };
            string dir = Path.Combine(Log.Folder, lang);
            NotchWindow.RenderPreviews(dir);
            Is(windows >= 12, "windows seen: " + windows);
            Settings();
            // English that is left on the windows. Dates and names in the samples have none of these words.
            if (lang != "en")
                foreach (var (from, to) in L.Shown.Where(x => !x.Key.Contains("Shadows to low") && !x.Key.Contains("Recommended graphics"))) // a note of the player, and the words of a publisher
                    Is(WordsTestsMain.Left(from, to, lang).Length == 0, $"{lang}: English left in '{to}' ({from})");
        }
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }

    /// <summary>To a screen with 150 % and back: everything grows alike, and comes back to what it was.</summary>
    static void Moved(Form f, string name)
    {
        var parts = All(f).Where(c => c.Visible && c.Width > 4 && c.Parent is not (UpDownBase or ComboBox)).ToList();
        var lists = All(f).OfType<System.Windows.Forms.ListView>().Where(l => l.Visible && l.Columns.Count > 1).ToList();
        var before = parts.ToDictionary(c => c, c => (c.Bounds, c.Font.Size));
        var columns = lists.ToDictionary(l => l, l => l.Columns[0].Width);
        int width = f.ClientSize.Width;
        f.MaximumSize = Size.Empty;
        Move(f, 144);
        float k = f.ClientSize.Width / (float)width;
        Is(f.DeviceDpi == 144 && k is > 1.4f and < 1.6f, $"{name} moved: the window grows {k:0.00} times");
        foreach (var b in parts.OfType<Button>())
        {
            Is(b.Width >= before[b].Bounds.Width * 1.4f, $"{name} moved: '{Name(b)}' is {b.Width} wide, before {before[b].Bounds.Width}");
            Is(TextRenderer.MeasureText(b.Text, b.Font, Size.Empty, TextFormatFlags.NoPadding).Width <= b.Width - 6, $"{name} moved: '{Name(b)}' is wider than its button");
        }
        foreach (var l in lists) Is(l.Columns[0].Width >= columns[l] * 1.35f, $"{name} moved: a column is {l.Columns[0].Width} wide, before {columns[l]}");
        Move(f, 96);
        foreach (var b in parts.OfType<Button>()) Is(Math.Abs(b.Width - before[b].Bounds.Width) <= 3 && Math.Abs(b.Font.Size - before[b].Size) < .3f, $"{name} back: '{Name(b)}' is {b.Width} wide with letters of {b.Font.Size}, before {before[b].Bounds.Width} and {before[b].Size}");
        foreach (var l in lists) Is(Math.Abs(l.Columns[0].Width - columns[l]) <= 6, $"{name} back: a column is {l.Columns[0].Width} wide, before {columns[l]}");
    }

    /// <summary>The pages of the settings, which are put together while the window is open.</summary>
    static void Settings()
    {
        using var f = new SettingsForm(new ComboHost()) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false };
        f.Show();
        float k = Dark.Grown(f);
        // Every page the window has, so that a new one is looked at too.
        var pages = (string[])typeof(SettingsForm).GetField("Pages", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        Is(pages.Contains("Performance") && pages.Length >= 11, "the pages are found: " + string.Join(", ", pages));
        foreach (string page in pages)
        {
            f.Open(page);
            Application.DoEvents();
            var content = f.Controls.OfType<Panel>().First(p => p.AutoScroll);
            var shown = content.Controls.Cast<Control>().Where(c => c.Visible && c.Width > 2).ToList();
            var title = shown.OrderBy(c => c.Top).First();
            Is(Math.Abs(title.Left - 26 * k) <= 2, $"{L.Code} {page}: the page has grown like the window ({title.Left})");
            foreach (var c in shown)
            {
                Is(c.Right <= content.ClientSize.Width + 1, $"{L.Code} {page}: '{Name(c)}' {c.Bounds} is wider than the page ({content.ClientSize.Width})");
                if (c is Label { AutoSize: false } l && l.Text.Length > 0)
                    Is(TextRenderer.MeasureText(l.Text, l.Font, new Size(l.Width, 9999), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height <= l.Height + 3 || l.Height > 40, $"{L.Code} {page}: '{Name(c)}' is higher than its place {l.Size}");
                foreach (var o in shown.Where(o => shown.IndexOf(o) > shown.IndexOf(c) && c is not Label && o is not Label))
                    Is(!Rectangle.Inflate(o.Bounds, -2, -2).IntersectsWith(Rectangle.Inflate(c.Bounds, -2, -2)), $"{L.Code} {page}: '{Name(c)}' lies over '{Name(o)}'");
            }
        }
        if (Dark.Base == 96 && L.Code == "en" && f.DeviceDpi == 96)
            foreach (int dpi in new[] { 144, 96, 120 })
            {
                Move(f, dpi);
                foreach (string page in new[] { "Alerts", "Profiles" })
                {
                    f.Open(page);
                    Application.DoEvents();
                    var content = f.Controls.OfType<Panel>().First(p => p.AutoScroll);
                    int left = content.Controls.OfType<Label>().OrderBy(c => c.Top).First().Left;
                    Is(Math.Abs(left - 26 * dpi / 96f) <= 2, $"{page}, opened at {dpi}: the title is at {left}");
                    foreach (var c in content.Controls.Cast<Control>().Where(c => c.Width > 2)) Is(c.Right <= content.ClientSize.Width + 1, $"{page}, opened at {dpi}: '{Name(c)}' {c.Bounds} is wider than the page ({content.ClientSize.Width})");
                }
            }
        f.Close();
    }

    static string Name(Control c) => c.Text.Length > 0 ? c.Text : c.GetType().Name;
}
