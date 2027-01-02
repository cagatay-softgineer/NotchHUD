namespace NotchHUD;

/// <summary>
/// Starts one suite: NotchHUD.Tests.exe suite [arguments]. Each suite is a process of its own with an empty data folder and
/// its own trace name, so a test never touches the settings, the history or the frame trace of the NotchHUD in use.
/// </summary>
static class TestRunner
{
    public static string Suite { get; private set; } = "none";
    public static string Folder { get; private set; } = Path.Combine(Path.GetTempPath(), "NotchHUD-tests", "none");
    /// <summary>Full-screen windows open far outside the screens.</summary>
    public static bool Hidden { get; private set; }

    public static string Root { get; } = FindRoot();
    public static string Data => Path.Combine(Root, "tests", "data");

    static string FindRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "NotchHUD.csproj")) && Directory.Exists(Path.Combine(d.FullName, "tests"))) return d.FullName;
        throw new DirectoryNotFoundException("the repository");
    }

    static readonly Dictionary<string, Func<string[], int>> Suites = new(StringComparer.OrdinalIgnoreCase)
    {
        ["apply"] = ApplyTestsMain.Main, ["cause"] = CauseTestsMain.Main, ["dress"] = DressTestsMain.Main, ["fit"] = FitTestsMain.Main, ["update"] = UpdateTestsMain.Main, ["words"] = WordsTestsMain.Main, ["cost"] = WordCostMain.Main, ["combo"] = ComboMain.Main, ["first"] = FirstTestsMain.Main, ["fix"] = FixTestsMain.Main, ["friend"] = FriendTestMain.Main, ["game"] = GameTestsMain.Main,
        ["improve"] = ImproveTestMain.Main, ["java"] = JavaTestsMain.Main, ["learn"] = LearnTestsMain.Main, ["low"] = LowTestsMain.Main, ["link"] = LinkTestsMain.Main, ["lyrics"] = LyricsTestsMain.Main, ["music"] = MusicTestsMain.Main, ["new"] = NewTestsMain.Main,
        ["patch"] = PatchTestMain.Main, ["play"] = PlayTestMain.Main, ["replay"] = ReplayTestsMain.Main, ["share"] = ShareTestMain.Main, ["tests"] = TestsMain.Main,
        ["three"] = ThreeTestsMain.Main, ["live"] = LiveTryMain.Main, ["memory"] = MemoryProbeMain.Main, ["computers"] = ComputerListMain.Main, ["sane"] = SaneTestsMain.Main, ["soak"] = SoakMain.Main, ["events"] = EventTextsMain.Main, ["perf"] = a => { PerfMain.Main(a); return 0; },
    };

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 0 || !Suites.TryGetValue(args[0].TrimEnd('1', '2', '3'), out var run)) { Console.WriteLine("suites: " + string.Join(" ", Suites.Keys)); return 2; }
        // Pages that show sound outputs show the same made-up ones on every PC. Music and link try the real ones.
        if (args[0].ToLowerInvariant() is not ("music" or "link")) Listener.Pretend = ("Sonix Z7", true);
        Suite = args[0]; // "game2" is another run of "game", with a folder of its own
        Hidden = Suite is "live" or "soak";
        Folder = Path.Combine(Path.GetTempPath(), "NotchHUD-tests", Suite);
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        Directory.CreateDirectory(Folder);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException); // an error ends the suite instead of asking
        return run(args[1..]);
    }
}
