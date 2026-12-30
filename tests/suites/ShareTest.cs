using System.Reflection;

namespace NotchHUD;
static class ShareTestMain
{
    static int ok, bad;
    static void Is(bool c, string w)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            Console.WriteLine("FAIL " + w);
        }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        Config.ReadOnly = false;
        const BindingFlags P = BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (string lang in new[]
        {
            "en",
            "tr",
            "de",
            "es"
        }

        )
        {
            L.Use(lang);
            var c = new Config();
            Is(c.ShareList, "on to begin with");
            using var f = new BenchForm(c, "Test CPU", "Test GPU", 32, () => "")
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-4000, -4000),
                ShowInTaskbar = false
            };
            f.Show();
            for (int i = 0; i < 10; i++)
            {
                Application.DoEvents();
                Thread.Sleep(20);
            }

            var box = (CheckBox)typeof(BenchForm).GetField("_list", P)!.GetValue(f)!;
            string Sent() => ((System.Text.Json.Nodes.JsonObject)typeof(BenchForm).GetMethod("Message", P)!.Invoke(f, new object[] { false })!)["list"]!.ToJsonString();
            Is(Sent() == "true", "ticked");
            box.Checked = false;
            Is(Sent() == "false" && !c.ShareList, "unticked and kept");
            box.Checked = true;
            foreach (Control x in box.Parent!.Controls)
                if (x is Label or CheckBox)
                {
                    int w = x is CheckBox tick ? tick.TextWidth : x.Width;
                    var need = TextRenderer.MeasureText(x.Text, x.Font, new Size(w, 9999), TextFormatFlags.WordBreak);
                    Is(need.Height <= x.Height + 2 && x.Bottom <= x.Parent!.Height, $"{lang} fits {need.Height}/{x.Height}: {x.Text}");
                    if (lang != "en" && x.Text.Length > 30)
                        Is(!x.Text.StartsWith("Show") && !x.Text.StartsWith("Shared under"), lang + " translated");
                }

            using var b = new Bitmap(f.Width, f.Height);
            f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
            b.Save(Path.Combine(a[0], "share-" + lang + ".png"));
            f.Close();
        }

        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}
