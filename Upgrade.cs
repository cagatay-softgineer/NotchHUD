namespace NotchHUD;

/// <param name="Share">Percent of the time below the goal that this part was the reason.</param>
sealed record PartVerdict(string Part, float Share, string Text, string Advice, int Level);

/// <param name="Target">The FPS the game's goal asks for.</param>
sealed record GameNeed(string Game, float Hours, float Fps, int Target, string Limit, bool Short, float Power);

/// <param name="Reached">Games below their goal that would get there, as far as the graphics card decides.</param>
sealed record CardChoice(string Name, float Times, int Reached, int Of);

sealed class UpgradeAdvice
{
    public string Verdict = "", Basis = "";
    public int Level;
    public List<PartVerdict> Parts = new();
    public List<GameNeed> Games = new();
    public List<CardChoice> Cards = new();
    public List<string> Notes = new();
}

/// <summary>
/// Which part of the PC would be worth replacing, going by the sessions played on it. Only play below the goal
/// counts: a card that is the limit at 300 FPS holds nobody back.
/// </summary>
static class Upgrades
{
    public static UpgradeAdvice For(List<SessionRecord> all, Rig rig, Func<SessionRecord, string> goalOf)
    {
        var a = new UpgradeAdvice();
        var use = all.Where(r => r.Kind == "session" && r.Seconds >= 300 && r.Avg > 0 && r.Limit.Length > 0 && History.SameParts(r, rig.Cpu, rig.Gpu) && !r.Exe.Equals("streaming_client", StringComparison.OrdinalIgnoreCase))
                     .OrderBy(r => r.Start).TakeLast(200).ToList();
        double hours = use.Sum(r => r.Seconds) / 3600.0;
        if (use.Count < 5 || hours < 3)
        {
            a.Verdict = "Play a little more first";
            a.Basis = $"It takes at least 5 sessions of 5 minutes and 3 hours in all on these parts. So far: {use.Count} and {hours:0.#} h";
            return a;
        }

        float card = GameList.Current.PowerOf(rig.Gpu);
        float shortTime = 0, gpuTime = 0, cpuTime = 0, vramTime = 0, ramTime = 0, diskTime = 0, total = 0;
        foreach (var g in use.GroupBy(r => (r.Exe.ToLowerInvariant(), r.Exe == "Minecraft" ? r.Game : "")))
        {
            // The last sessions say how the game runs with today's settings and version.
            var s = g.TakeLast(6).ToList();
            float seconds = g.Sum(r => r.Seconds), fps = Median(s.Select(r => r.Avg)), load = Median(s.Select(r => r.AvgGpuLoad));
            var info = GameList.Current.ByExe(g.First().Exe);
            int target = GameAdvisor.TargetFor(GameAdvisor.GoalFor(goalOf(g.Last()), info), rig.Hz);
            string limit = s.GroupBy(r => r.Limit).MaxBy(x => x.Sum(r => r.Seconds))!.Key;
            bool below = fps < target * 0.93f && limit != "Cap";
            total += seconds;
            // Frame rates grow about as fast as the card gets stronger, for as long as the card is the limit.
            float need = below && limit == "GPU" && card > 0 ? card * target / fps : 0;
            a.Games.Add(new GameNeed(s[^1].Game, seconds / 3600, fps, target, limit, below, need));
            bool full = s.Count(r => r.PeakVramMB >= (r.VramTotalMB > 0 ? r.VramTotalMB : rig.VramMB) * 0.95f && rig.VramMB > 0) * 2 >= s.Count;
            if (full && s.Any(r => r.StutterCause == Detective.Vram || below)) vramTime += seconds;
            if (s.Sum(r => r.LowMemorySeconds) >= s.Sum(r => r.Seconds) * 0.1f) ramTime += seconds;
            if (s.Count(r => r.StutterCause == Detective.Disk) * 2 >= s.Count) diskTime += seconds;
            if (!below) continue;
            shortTime += seconds;
            if (limit == "GPU") gpuTime += seconds; else if (limit == "CPU") cpuTime += seconds;
        }
        a.Games = a.Games.OrderByDescending(g => g.Hours).ToList();
        a.Basis = $"{hours:0} hours in {a.Games.Count} game{(a.Games.Count == 1 ? "" : "s")} on these parts";
        float Of(float t) => shortTime > 0 ? t / shortTime * 100 : 0;
        float All(float t) => t / total * 100;
        bool laptop = System.Text.RegularExpressions.Regex.IsMatch(rig.Gpu + rig.Cpu, @"Laptop|Mobile|Max-Q|\b\d{4,5}H[XS]?\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        float gpu = Of(gpuTime), cpu = Of(cpuTime);
        bool matters = All(shortTime) >= 15;
        a.Parts.Add(new("Graphics card", matters ? gpu : 0, matters && gpu >= 20 ? $"It is the reason for {gpu:0}% of your play below the goal" : "It does not hold you back much", rig.Gpu + (rig.VramMB > 0 ? $", {rig.VramMB / 1024:0.#} GB" : ""), matters && gpu >= 50 ? 2 : matters && gpu >= 20 ? 1 : 0));
        a.Parts.Add(new("Processor", matters ? cpu : 0, matters && cpu >= 20 ? $"The processor or the game's own engine is the reason for {cpu:0}% of your play below the goal" : "It does not hold you back much", rig.Cpu, matters && cpu >= 50 ? 2 : matters && cpu >= 20 ? 1 : 0));
        a.Parts.Add(new("Video memory", All(vramTime), vramTime > 0 ? $"It was full in games that take {All(vramTime):0}% of your time" : "It is large enough for your games", vramTime > 0 ? $"Lower textures help now. A next card should have clearly more than {rig.VramMB / 1024:0.#} GB" : "", All(vramTime) >= 30 ? 2 : vramTime > 0 ? 1 : 0));
        a.Parts.Add(new("Memory", All(ramTime), ramTime > 0 ? $"It was nearly full in games that take {All(ramTime):0}% of your time" : "It is large enough for your games", ramTime > 0 ? $"More than {rig.RamGB:0} GB would help, or closing other programs" : "", All(ramTime) >= 30 ? 2 : ramTime > 0 ? 1 : 0));
        a.Parts.Add(new("Drive", All(diskTime), diskTime > 0 ? $"Reading from it goes with the stutters of games that take {All(diskTime):0}% of your time" : "It does not hold you back much", diskTime > 0 ? "Move those games to your fastest SSD first" : "", All(diskTime) >= 30 ? 2 : diskTime > 0 ? 1 : 0));

        var wanting = a.Games.Where(g => g.Power > 0).ToList();
        if (wanting.Count > 0 && card > 0 && !laptop)
            a.Cards = GameList.Current.Power.Where(p => p.Recent && p.Power >= card * 1.3f).OrderBy(p => p.Power)
                .Select(p => new CardChoice(p.Name, p.Power / card, wanting.Count(g => p.Power >= g.Power * 0.97f), wanting.Count)).ToList();

        var worst = a.Parts.Where(p => p.Level == 2).OrderByDescending(p => p.Part is "Graphics card" or "Processor" ? p.Share + 100 : p.Share).FirstOrDefault();
        a.Level = worst != null ? 2 : a.Parts.Any(p => p.Level == 1) ? 1 : 0;
        a.Verdict = !matters && worst == null ? "Nothing needs replacing: your games reach their goals"
            : worst?.Part switch
            {
                "Graphics card" => "The graphics card is what holds you back the most",
                "Processor" => "The processor is what holds you back the most",
                "Video memory" => "Video memory is what holds you back the most",
                "Memory" => "Memory is what holds you back the most",
                "Drive" => "The drive is what holds you back the most",
                _ => "No single part stands out: a new one would help in some games only",
            };
        if (laptop) a.Notes.Add("This looks like a laptop, where the graphics card and processor cannot be replaced. Lower settings do the same job");
        if (a.Cards.Count > 0)
        {
            a.Notes.Add("Expected FPS follow a rough table of how strong cards are, not a benchmark. Past a point the processor becomes the limit instead, and the gain is smaller");
            if (rig.VramMB > 0 && vramTime > 0) a.Notes.Add("Look at the memory of a card too: yours ran full");
            a.Notes.Add("Check that your power supply and case suit a new card");
        }
        if (cpu >= 20 && matters) a.Notes.Add("When the processor is the limit, view distance, crowds and physics are the settings that help");
        if (card == 0 && gpu >= 20) a.Notes.Add("Your graphics card is not in the list yet, so no other cards can be compared with it");
        return a;
    }

    static float Median(IEnumerable<float> v) { var s = v.Order().ToList(); return s.Count == 0 ? 0 : s[s.Count / 2]; }
}

/// <summary>What would be worth replacing, by part and by game.</summary>
sealed class UpgradeForm : Form
{
    public UpgradeForm(UpgradeAdvice a)
    {
        Dark.Apply(this, "What would an upgrade bring?", new Size(1160, 760));
        MinimumSize = new Size(900, 560);
        var good = Theme.Get("Ice");
        Color Of(int level) => level >= 2 ? good.Hot : level == 1 ? good.Warn : good.Good;

        var top = new Panel { Dock = DockStyle.Top, Height = 84 };
        top.Controls.Add(new Label { Left = 16, Top = 12, Width = 1120, Height = 34, Text = a.Verdict, ForeColor = Of(a.Level), Font = new Font("Segoe UI Semibold", 15f), AutoEllipsis = true });
        top.Controls.Add(new Label { Left = 18, Top = 50, Width = 1120, Height = 24, Text = a.Basis, ForeColor = Dark.Dim, AutoEllipsis = true });

        var parts = Make(("Part", 120), ("Your part", 270), ("What your sessions say", 420), ("What helps", 290));
        parts.Dock = DockStyle.Top;
        parts.Height = 176;
        foreach (var p in a.Parts)
            parts.Items.Add(new ListViewItem(new[] { p.Part, p.Part is "Graphics card" or "Processor" ? p.Advice : "", p.Text, p.Part is "Graphics card" or "Processor" ? p.Level > 0 ? "A stronger one, or lower settings" : "" : p.Advice }) { ForeColor = p.Level > 0 ? Of(p.Level) : Dark.Text, ToolTipText = p.Text });

        var games = Make(("Game", 250), ("Played", 80), ("FPS now", 74), ("Goal", 60), ("Limit", 140));
        games.Dock = DockStyle.Fill;
        foreach (var g in a.Games)
            games.Items.Add(new ListViewItem(new[] { g.Game, $"{g.Hours:0.0} h", $"{g.Fps:0}", $"{g.Target}", g.Limit switch { "GPU" => "Graphics card", "CPU" => "Processor or game", _ => "Frame cap" } }) { ForeColor = g.Short ? good.Warn : Dark.Text });

        var cards = Make(("A new graphics card", 180), ("Strength", 110), ("Games that reach their goal", 190));
        cards.Dock = DockStyle.Right;
        cards.Width = 500;
        foreach (var c in a.Cards)
            cards.Items.Add(new ListViewItem(new[] { c.Name, $"{c.Times:0.0} times yours", $"{c.Reached} of {c.Of}" }) { ForeColor = c.Reached == c.Of ? good.Good : Dark.Text });
        if (a.Cards.Count == 0) cards.Items.Add(new ListViewItem(new[] { "Nothing to suggest", "", "" }) { ForeColor = Dark.Dim });

        var notes = new Label { Dock = DockStyle.Bottom, ForeColor = Dark.Dim, Padding = new Padding(16, 8, 16, 8), Text = string.Join("\n", a.Notes.Append("No prices here: NotchHUD does not know them").Select(n => "•  " + n)) };
        notes.Height = 26 + 20 * (a.Notes.Count + 1);
        var middle = new Panel { Dock = DockStyle.Fill, Padding = new Padding(12, 14, 12, 0) };
        middle.Controls.Add(games);
        middle.Controls.Add(cards);
        games.BringToFront();
        var upper = new Panel { Dock = DockStyle.Top, Height = 180, Padding = new Padding(12, 0, 12, 0) };
        upper.Controls.Add(parts);
        Controls.Add(middle);
        Controls.Add(notes);
        Controls.Add(upper);
        Controls.Add(top);
        middle.BringToFront();
    }

    static ListView Make(params (string name, int width)[] columns)
    {
        var l = new ListView
        {
            View = System.Windows.Forms.View.Details, FullRowSelect = true, ShowItemToolTips = true,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };
        foreach (var (name, width) in columns) l.Columns.Add(name, width);
        return l;
    }
}
