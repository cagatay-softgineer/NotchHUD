using System.Runtime.InteropServices;

namespace NotchHUD;
sealed class ComboHost : ISettingsHost
{
    public void ArrangeCockpit()
    {
    }

    public string LinkState(string w) => w == "obs" ? "Connected" : w == "twitch" ? "" : "Not set up yet";
    public string PhoneAddress => "http://192.168.1.2:8787/abc/";
    public string PhoneTrouble => "";
    public Config Config { get; } = new();

    public ComboHost()
    {
        Config.Upgrade();
    }

    public string ProfileInUse => Config.ActiveProfile;
    public bool ProfileByGame => false;
    public (string Key, string Name)? CurrentGame => null;

    public void Changed()
    {
    }

    public void ShowLayoutChange()
    {
    }

    public void UseProfile(string n, bool b = false, bool a = false)
    {
    }

    public void AddProfile(Profile p, bool u)
    {
    }

    public string UniqueProfileName(string n) => n;
    public bool RenameProfile(string a, string b) => true;
    public bool DeleteProfile(string n) => true;
    public void SetGameProfile(string k, string g, string? p)
    {
    }

    public void PauseHotkeys()
    {
    }

    public HashSet<string> ApplyHotkeys() => new();
    public bool HotkeyTaken(string id) => false;
    public void ToggleCockpit() => Config.Cockpit = !Config.Cockpit;
    public void OpenGames()
    {
    }

    public System.Text.Json.Nodes.JsonObject ImproveMessage(string id) => new();
    public void ShowProblems(string id = "")
    {
    }
}

static class ComboMain
{
    [DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)]
    struct CBI
    {
        public int cb;
        public int a, b, c, d, e, f, g, h, st;
        public IntPtr combo, item, list;
    }

    [DllImport("user32.dll")]
    static extern bool GetComboBoxInfo(IntPtr h, ref CBI i);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    static IEnumerable<Control> Tree(Control c)
    {
        foreach (Control x in c.Controls)
        {
            yield return x;
            foreach (var y in Tree(x))
                yield return y;
        }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        if (!Log.Folder.Contains("NotchHUD-tests"))
            return 9;
        var ex = new List<string>();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => ex.Add(e.Exception.GetType().Name + ": " + e.Exception.Message);
        using var sf = new SettingsForm(new ComboHost());
        sf.Show();
        int rebuilt = 0;
        var seen = new List<string>();
        for (int r = 0; r < 60; r++)
        {
            sf.Open("Layout");
            Application.DoEvents();
            foreach (int k in Enumerable.Range(0, Tree(sf).OfType<ComboBox>().Count()))
            {
                var cb = Tree(sf).OfType<ComboBox>().ElementAtOrDefault(k);
                if (cb == null || cb.Items.Count < 2)
                    continue;
                cb.Focus();
                IntPtr h = cb.Handle;
                int to = (cb.SelectedIndex + 1) % cb.Items.Count;
                // as a user does it: open the list, move, choose
                SendMessage(h, 0x14F, 1, 0);
                Application.DoEvents();
                if (r % 2 == 0)
                {
                    SendMessage(h, 0x100, to > cb.SelectedIndex ? 0x28 : 0x26, 0);
                    SendMessage(h, 0x100, 0x0D, 0);
                }
                else
                {
                    var ci = new CBI
                    {
                        cb = Marshal.SizeOf<CBI>()
                    };
                    GetComboBoxInfo(h, ref ci);
                    int y = (int)SendMessage(ci.list, 0x1A1, 0, 0) * to + 4;
                    IntPtr at = (IntPtr)((y << 16) | 10);
                    PostMessage(ci.list, 0x200, 0, at);
                    PostMessage(ci.list, 0x201, 1, at);
                    PostMessage(ci.list, 0x202, 0, at);
                    for (int i = 0; i < 8; i++)
                        Application.DoEvents();
                }

                if (cb.IsDisposed || cb.Parent == null)
                    rebuilt++;
                for (int i = 0; i < 5; i++)
                {
                    Application.DoEvents();
                    Thread.Sleep(1);
                }
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Console.WriteLine($"finished: page rebuilt from inside a list {rebuilt} times, exceptions {ex.Count} {ex.FirstOrDefault()}");
        return ex.Count;
    }
}
