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
        foreach (string lang in new[] { "en", "tr", "de", "es" })
        {
            L.Use(lang);
            int windows = 0;
            NotchWindow.Drawn = (f, name) =>
            {
                windows++;
                var usual = f.Size;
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
        }
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }

    static string Name(Control c) => c.Text.Length > 0 ? c.Text : c.GetType().Name;
}
