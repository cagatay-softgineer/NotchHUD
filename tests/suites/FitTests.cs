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
            };
            string dir = Path.Combine(Log.Folder, lang);
            NotchWindow.RenderPreviews(dir);
            Is(windows >= 12, "windows seen: " + windows);
            Settings();
        }
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }

    /// <summary>The pages of the settings, which are put together while the window is open.</summary>
    static void Settings()
    {
        using var f = new SettingsForm(new ComboHost()) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false };
        f.Show();
        float k = Dark.Grown(f);
        foreach (string page in new[] { "Appearance", "Layout", "Profiles", "Cockpit", "Phone", "Connections", "Game mode", "Behaviour", "Alerts", "Advanced" })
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
        f.Close();
    }

    static string Name(Control c) => c.Text.Length > 0 ? c.Text : c.GetType().Name;
}
