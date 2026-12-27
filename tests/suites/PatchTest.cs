using System.Reflection;

namespace NotchHUD;
static class PatchTestMain
{
    static int bad, good;
    static void Is(bool ok, string what)
    {
        if (ok)
            good++;
        else
        {
            bad++;
            Console.WriteLine("FAIL " + what);
        }
    }

    static T Get<T>(object o, string f) => (T)o.GetType().GetField(f, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(o)!;
    static void Pump(int ms)
    {
        long end = Environment.TickCount64 + ms;
        while (Environment.TickCount64 < end)
        {
            Application.DoEvents();
            Thread.Sleep(20);
        }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Config.ReadOnly = true;
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Is(File.ReadAllText(Path.Combine(TestRunner.Root, "NotchHUD.csproj")).Contains($"<Version>{Updater.CurrentText}</Version>"), "version " + Updater.CurrentText);
        Is(!WinEventsVersion("1.7.0.0") && !WinEventsVersion("3.0.0.0") && WinEventsVersion(Updater.CurrentText + ".0") && WinEventsVersion("") && WinEventsVersion("?"), "crash versions");
        Is(Community.Answer(200) == "" && Community.Answer(429).Contains("hour") && Community.Answer(400).Contains("400") && Community.Answer(522).Contains("problem") && Community.Answer(503).Contains("problem"), "answers");
        string down = Community.Send("http://127.0.0.1:9", new()).GetAwaiter().GetResult();
        Is(down.StartsWith("The server cannot be reached.") && !down.Contains("GitHub"), "down: " + down);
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
            if (lang != "en")
                Is(L.T(down) != down && L.T(Community.Answer(522)) != Community.Answer(522), lang + " translated: " + L.T(down) + " | " + L.T(Community.Answer(522)));
            // The window opens before the address is there; then the list arrives.
            GameList.Current.Community = "";
            using var f = new BenchForm(new Config(), "Test CPU", "Test GPU", 32, () => "")
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-4000, -4000),
                ShowInTaskbar = false
            };
            f.Show();
            Pump(1500);
            var share = Get<Button>(f, "_share");
            var status = Get<Label>(f, "_status");
            Is(!share.Enabled && status.Text.Length > 0, lang + " closed at first");
            GameList.Current.Community = a[0];
            Pump(3500);
            Is(share.Enabled && Get<Button>(f, "_what").Enabled && !Get<Button>(f, "_forget").Enabled, lang + " opens by itself");
            Is(!Get<System.Windows.Forms.Timer>(f, "_wait").Enabled, "timer stops");
            Console.WriteLine($"{lang}: {status.Text}");
            f.Close();
        }

        Console.WriteLine($"{good} passed, {bad} failed");
        return bad;
    }

    static bool WinEventsVersion(string v) => (bool)typeof(BenchForm).Assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.NonPublic | BindingFlags.Static)).First(m => m.Name == "ThisVersion").Invoke(null, new object[] { v })!;
}
