namespace NotchHUD;

/// <summary>
/// The sanity check says nothing wrong: most of these cases come from a real report of an MSI Cyborg 15 A13VE, where 4 of 5 problems were none.
/// Plus recognising computers, against the names tens of thousands of real ones have in their firmware.
/// </summary>
static class SaneTestsMain
{
    static int ok, bad;
    static void Is(bool c, string what)
    {
        if (c) ok++;
        else { bad++; Console.WriteLine("FAIL " + what); }
    }

    static readonly DateTime Today = new(2027, 1, 2);

    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Config.ReadOnly = true;
        L.Use("en");
        Drives(); Dates(); Signatures(); Offers(); Graphics(); Old(); Page(); Names(); Lists(); Real(a.Length > 0 ? a[0] : TestRunner.Root);
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }

    static void Drives()
    {
        static List<(string, float)> V(params (string, float)[] x) => x.ToList();
        static string Say(List<HealthItem> l) => string.Join(" | ", l.Select(i => $"{i.Name}={i.Value}/{i.Level}"));
        var nonsense = (V(("Composite Temperature", 0), ("Warning Temperature", 69), ("Critical Temperature", 74)), V(("Life", 101), ("Available Spare", 0), ("Available Spare Threshold", 255), ("Percentage Used", 255)));
        string s = Say(Sensors.DriveItems("Micron 2400", nonsense.Item1, nonsense.Item2, () => new DriveHealth(41, 100, 5, 3)));
        Is(s == "Micron 2400 temperature=41°C/0 | Micron 2400 life left=97%/0 | Micron 2400 spare capacity=100%/0", "behind Intel's RAID driver Windows is asked: " + s);
        s = Say(Sensors.DriveItems("Micron 2400", nonsense.Item1, nonsense.Item2, () => null));
        Is(s == "Micron 2400 life left=the drive does not tell/0", "and when it does not know either, nothing is claimed: " + s);
        var good = (V(("Composite Temperature", 38), ("Temperature #1", 38), ("Warning Temperature", 82)), V(("Life", 95), ("Available Spare", 100), ("Available Spare Threshold", 10), ("Percentage Used", 5)));
        s = Say(Sensors.DriveItems("980 PRO", good.Item1, good.Item2, () => throw new InvalidOperationException("asked for nothing")));
        Is(s == "980 PRO temperature=38°C/0 | 980 PRO life left=95%/0 | 980 PRO spare capacity=100%/0", "a drive that answers is not asked again: " + s);
        s = Say(Sensors.DriveItems("Worn", V(("Composite Temperature", 45)), V(("Available Spare", 3), ("Available Spare Threshold", 10), ("Percentage Used", 255)), () => null));
        Is(s == "Worn temperature=45°C/0 | Worn life left=0%/2 | Worn spare capacity=3%/2", "a drive that is really worn out is still told: " + s);
        s = Say(Sensors.DriveItems("Dead", V(("Composite Temperature", 45)), V(("Available Spare", 0), ("Available Spare Threshold", 10), ("Percentage Used", 100)), () => null));
        Is(s.Contains("spare capacity=0%/2"), "and one without any spare blocks left: " + s);
        Is(Say(Sensors.DriveItems("Virtual", V(("Composite Temperature", 0)), V(("Available Spare", 0), ("Available Spare Threshold", 0), ("Percentage Used", 0)), () => null)) == "", "a virtual drive answers 0 to everything: no line");
        Is(Say(Sensors.DriveItems("SATA", V(("Temperature", 31)), V(("Life", 20)), () => null)) == "SATA temperature=31°C/0 | SATA life left=20%/1", "SATA drives have no spare blocks to tell");
        var log = new byte[512];
        Is(DriveHealth.Parse(log) == null && DriveHealth.Parse(Enumerable.Repeat((byte)255, 512).ToArray()) == null, "an empty log and one full of ones are no answer");
        (log[1], log[2], log[3], log[4], log[5]) = (57, 1, 100, 10, 5); // 313 Kelvin
        Is(DriveHealth.Parse(log) is { Temp: 40, Spare: 100, Least: 10, Used: 5, Left: 95 }, "a real one is read");
        Is(DriveHealth.Ask(99) == null && DriveHealth.Name(99) == "", "a disk that is not there");
        Is(SanityCheck.Full(137e9, 1023e9, true) == 0 && SanityCheck.Full(186e9, 999e9, true) == 0, "137 GB free is room enough");
        Is(SanityCheck.Full(60e9, 500e9, true) == 1 && SanityCheck.Full(95e9, 1000e9, false) == 1 && SanityCheck.Full(300e9, 4000e9, false) == 1, "time to tidy up");
        Is(SanityCheck.Full(15e9, 250e9, true) == 2 && SanityCheck.Full(40e9, 1000e9, false) == 2, "about to cause trouble");
    }

    static void Dates()
    {
        Is(SanityCheck.RealDate(new DateTime(1968, 7, 18)) == null, "Intel's birthday is no date of a driver");
        Is(SanityCheck.RealDate(new DateTime(2022, 6, 9)) == new DateTime(2022, 6, 9) && SanityCheck.RealDate(null) == null, "others are");
        Is(SanityCheck.Nvidia("32.0.16.1078") == "610.78" && SanityCheck.Nvidia("32.0.16.2147") == "621.47" && SanityCheck.Nvidia("1.2") == "", "NVIDIA's own number");
    }

    static void Signatures()
    {
        Is(Signature.Meaning(0xE0000242, "Intel Corporation") == true && Signature.Meaning(0xE0000241, "Tobias Erichsen") == true, "signed by its maker is signed");
        Is(Signature.Meaning(0xE000022F, "") == false && Signature.Meaning(0x800B0100, "") == false, "nobody signed it");
        Is(Signature.Meaning(5, "") == null && Signature.Of("nothere.inf") == null && Signature.Of(@"..\..\x.inf") == null && Signature.Of("") == null, "not being able to look is no verdict");
        // Every package on this PC: what Windows itself uses has to be signed.
        string inf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "INF");
        Is(Signature.Of("usb.inf") == true, "a driver of Windows");
        var own = Directory.GetFiles(inf, "oem*.inf").Select(f => (Name: Path.GetFileName(f), Signed: Signature.Of(Path.GetFileName(f)))).ToList();
        Console.WriteLine($"  packages on this PC: {own.Count}, signed {own.Count(x => x.Signed == true)}, not {own.Count(x => x.Signed == false)}, unknown {own.Count(x => x.Signed == null)}");
    }

    static void Offers()
    {
        const string Rst = @"PCI\VEN_8086&DEV_A77F&CC_0104", Bios = "{11111111-2222-3333-4444-555555555555}";
        var installed = new List<DriverInfo> { new("Intel RST VMD Controller A77F", "SCSIADAPTER", "Intel Corporation", "20.8.0.1002", new(2026, 2, 19), true, "oem1.inf", "x", new[] { @"PCI\VEN_8086&DEV_A77F", Rst }) };
        var older = new DriverOffer("Intel Corporation SCSIAdapter Driver Update (20.5.0.1002)", Rst, "SCSIAdapter", "Intel Corporation", new(2025, 1, 1));
        var bios = new DriverOffer("Micro-Star International Co., Ltd. - Firmware - 1.0.1.4", $@"UEFI\RES_{Bios}", "Firmware", "Micro-Star International Co., Ltd.", new(2024, 12, 1));
        DateTime built = new(2024, 9, 10);
        (bool?, string) Ask(DriverOffer o, string version = "E15K1IMS.114") => SanityCheck.Compare(o, installed, version, built, Bios);
        Is(Ask(older) is (false, "20.8.0.1002 is installed"), "an older driver is not an update: " + Ask(older));
        Is(Ask(older with { Title = "Intel Corporation - SCSIAdapter - 20.9.1.1000" }) is (true, "20.8.0.1002"), "a newer one is");
        Is(Ask(older with { Id = @"PCI\VEN_1" }).Item1 == null && Ask(older with { Provider = "Microsoft" }).Item1 == null && Ask(older with { Class = "Extension" }).Item1 == null, "another device, maker or kind is not compared");
        Is(Ask(bios).Item1 == false, "the BIOS in use is not an update: " + Ask(bios));
        Is(Ask(bios with { Title = "Micro-Star International Co., Ltd. - Firmware - 1.0.1.5" }).Item1 == null, "one with other digits cannot be judged");
        Is(Ask(bios with { Title = "Micro-Star International Co., Ltd. - Firmware - 1.0.1.2", Date = new(2024, 3, 1) }).Item1 == false, "one that is older than the one in use can");
        Is(Ask(bios with { Title = "Maker - Firmware - 9.9", Id = @"UEFI\RES_{dock}", Date = new(2020, 1, 1) }).Item1 == null, "that of a dock is not measured by the BIOS");
        Is(Ask(bios with { Title = "Dell Inc. - Firmware - 0.1.23.0" }, "1.23.0").Item1 == false && Ask(bios with { Title = "Dell Inc. - Firmware - 0.1.24.0" }, "1.23.0").Item1 == null, "Dell's way to write it");
        var said = SanityCheck.JudgeOffers(new() { older, bios }, installed, "E15K1IMS.114", built, Bios);
        Is(said.Count == 1 && said[0].Level == 0 && said[0].Title == "2 offers of Windows Update are not needed", "both in one calm line: " + string.Join(" | ", said.Select(f => f.Title)));
        said = SanityCheck.JudgeOffers(new() { older with { Title = "Intel SCSIAdapter Driver Update (21.0.0.1)" } }, installed, "", null, "");
        Is(said.Single() is { Level: 1 } u && u.Title.StartsWith("Driver update available") && u.Detail.Contains("20.8.0.1002"), "a real update names both versions");
    }

    static void Graphics()
    {
        Finding G(string name, string version, DateTime? date) => SanityCheck.JudgeGraphics(name, version, date, Today, "l", "s");
        const string Rtx = "NVIDIA GeForce RTX 4050 Laptop GPU";
        var known = ComputerList.Current.Driver(Rtx)!;
        string newest = known.Version.Replace(".", "");
        var f = G(Rtx, "32.0.16.1078", new(2026, 7, 12));
        Is(f.Level == 1 && f.Title.Contains("a newer driver is out") && f.Detail.Contains("610.78") && f.Detail.Contains("2026-07-12"), "half a year behind is not current: " + f.Title + " / " + f.Detail);
        f = G(Rtx, $"32.0.1{newest[0]}.{newest[1..]}", DateTime.Parse(known.Date));
        Is(f.Level == 0 && f.Title.EndsWith("up to date"), "the newest one is: " + f.Title);
        f = G("Intel(R) UHD Graphics", "32.0.101.7095", new(2026, 11, 24));
        Is(f.Level == 0 && f.Title.EndsWith("driver is recent"), "a new one without a list to compare: " + f.Title);
        f = G("AMD Radeon RX 9070 XT", "32.0.21000.1", new(2026, 7, 1));
        Is(f.Level == 0 && !f.Title.Contains("current") && f.Detail.Contains("may be a newer one"), "nobody knows, so nobody says current: " + f.Title);
        Is(G("AMD Radeon RX 9070 XT", "32.0.21000.1", new(2025, 7, 1)).Level == 1, "an old one is worth a look");
        Is(G("AMD Radeon RX 9070 XT", "32.0.21000.1", null).Level == 0, "no date, no alarm");
        Is(ComputerList.Current.Driver("NVIDIA GeForce GTX 1060 6GB")!.Version != known.Version && ComputerList.Current.Driver("Radeon RX 570") == null, "older cards have a branch of their own");
    }

    static void Old()
    {
        static DriverInfo D(string device, string provider, DateTime? date, string type = "SYSTEM") => new(device, type, provider, "1.0", date, true, "x.inf");
        SanityReport Report(bool asked, params DriverInfo[] d) { var r = new SanityReport { Offers = asked ? new() : null }; r.Drivers.AddRange(d); SanityCheck.OldDrivers(r); return r; }
        var old = D("Serial IO GPIO", "Intel Corporation", DateTime.Now.AddYears(-5));
        var two = D("High Definition Audio", "Realtek", DateTime.Now.AddYears(-4), "MEDIA");
        Is(Report(true, old, two).Findings is [{ Level: 0 } f] && f.Title == "2 drivers are over 3 years old, and Windows Update has nothing newer" && f.Detail.Contains("Serial IO GPIO"), "old, but the newest for this PC: one line, no alarm");
        Is(Report(false, old).Findings is [{ Level: 1, Title: "1 driver is over 3 years old" }], "not compared: worth one look");
        Is(Report(true, D("SPI", "INTEL", null), D("USB", "Microsoft", DateTime.Now.AddYears(-20))).Findings is [{ Level: 0 } g] && g.Title.StartsWith("No important driver"), "no real date and Microsoft's own are not counted");
    }

    /// <summary>The links stand at the top of a report, whole and safe.</summary>
    static void Page()
    {
        var r = new SanityReport();
        r.Links.Add(("Drivers for MSI \"A\" & <B>", "https://www.msi.com/search/A%20B?x=1&y=2"));
        r.System.Add(("Windows", "11"));
        string html = r.ToHtml(), text = r.ToText();
        Is(html.IndexOf("class=\"go\"", StringComparison.Ordinal) is > 0 and var at && at < html.IndexOf("<table>", StringComparison.Ordinal), "links come first");
        Is(html.Contains("href=\"https://www.msi.com/search/A%20B?x=1&amp;y=2\"") && !html.Contains("<B>"), "nothing in a name becomes part of the page");
        Is(text.IndexOf("== Drivers and downloads", StringComparison.Ordinal) is > 0 and var t && t < text.IndexOf("== System", StringComparison.Ordinal), "in the text as well");
        Is(!new SanityReport().ToHtml().Contains("class=\"go\""), "no links, no heading");
    }

    static PcModel Pc(string maker, string product, string version = "", string family = "", string boardMaker = "", string board = "", int chassis = 10, string cpu = "Intel") => PcModel.From(new(maker, product, version, family, boardMaker, board, chassis, cpu));

    static void Names()
    {
        void Same(PcModel pc, string full, string kind, string page, int reach)
        {
            Is(pc.Full == full && pc.Kind == kind && pc.LinkReach == reach && pc.Support == page, $"{full}: {pc.Full} / {pc.Kind} / {pc.LinkReach} / {pc.Support}");
            Is(pc.Support.StartsWith("https://") && !pc.Support.Contains('{') && !pc.BiosPage.Contains('{') && !pc.ManualPage.Contains('{') && !pc.Support.Contains(' '), full + ": a whole link");
        }
        Same(Pc("Micro-Star International Co., Ltd.", "Cyborg 15 A13VE", "REV:1.0", "Cyborg", "Micro-Star International Co., Ltd.", "MS-15K1"), "MSI Cyborg 15 A13VE", "laptop", "https://www.msi.com/search/Cyborg%2015%20A13VE", 2);
        Same(Pc("LENOVO", "82RC", "Legion 5 15IAH7", "Legion 5 15IAH7", "LENOVO", "LNVNB161216"), "Lenovo Legion 5 15IAH7 (82RC)", "laptop", "https://pcsupport.lenovo.com/products/82rc/downloads/driver-list", 3);
        Same(Pc("LENOVO", "21KCCTO1WW", "ThinkPad X1 Carbon Gen 12"), "Lenovo ThinkPad X1 Carbon Gen 12 (21KC)", "laptop", "https://pcsupport.lenovo.com/products/21kc/downloads/driver-list", 3);
        Same(Pc("LENOVO", "10NK001XIV", "", "", chassis: 3), "Lenovo 10NK001XIV", "desktop", "https://pcsupport.lenovo.com/products/10nk/downloads/driver-list", 3);
        Same(Pc("ASUSTeK COMPUTER INC.", "ROG Strix G533QS_G533QS"), "ASUS ROG Strix G533QS", "laptop", "https://www.asus.com/supportonly/g533qs/helpdesk_download/", 3);
        Same(Pc("ASUSTeK COMPUTER INC.", "VivoBook_ASUSLaptop X515EA_X515EA"), "ASUS VivoBook X515EA", "laptop", "https://www.asus.com/supportonly/x515ea/helpdesk_download/", 3);
        Same(Pc("Acer", "Nitro AN515-58"), "Acer Nitro AN515-58", "laptop", "https://www.acer.com/us-en/support/product-support/AN515-58", 3);
        Same(Pc("Acer", "Predator PHN16-I71"), "Acer Predator PHN16-I71", "laptop", "https://www.acer.com/us-en/support/product-support/PHN16-I71", 3);
        Same(Pc("HP", "OMEN by HP Laptop 17-ck1xxx"), "OMEN by HP Laptop 17-ck1xxx", "laptop", "https://support.hp.com/us-en/search?q=OMEN%20by%20HP%20Laptop%2017-ck1xxx", 2);
        Same(Pc("Dell Inc.", "G15 5520"), "Dell G15 5520", "laptop", "https://www.dell.com/support/home/en-us?app=products", 1);
        Same(Pc("HUAWEI", "BOM-WXX9", "M1010", "MateBook D"), "Huawei MateBook D (BOM-WXX9)", "laptop", "https://consumer.huawei.com/en/support/", 1);
        Same(Pc("System manufacturer", "System Product Name", boardMaker: "ASUSTeK COMPUTER INC.", board: "ROG STRIX B550-F GAMING", chassis: 3, cpu: "AMD"), "ASUS ROG STRIX B550-F GAMING", "desktop", "https://www.asus.com/supportonly/rog%20strix%20b550-f%20gaming/helpdesk_download/", 3);
        Same(Pc("Micro-Star International Co., Ltd.", "MS-7C56", boardMaker: "Micro-Star International Co., Ltd.", board: "B550-A PRO (MS-7C56)", chassis: 3, cpu: "AMD"), "MSI B550-A PRO (MS-7C56)", "desktop", "https://www.msi.com/search/B550-A%20PRO", 2);
        Same(Pc("To Be Filled By O.E.M.", "B650M Pro RS", boardMaker: "ASRock", board: "B650M Pro RS", chassis: 3, cpu: "AuthenticAMD AMD Ryzen 7"), "ASRock B650M Pro RS", "desktop", "https://www.asrock.com/mb/AMD/B650M%20Pro%20RS/index.asp#Download", 3);
        Is(Pc("To Be Filled By O.E.M.", "", boardMaker: "ASRock", board: "B650M Pro RS", chassis: 3, cpu: "").LinkReach == 1, "without a processor ASRock's address is not known, so its support page it is");
        Is(Pc("Nobody Knows", "Thing 15").LinkReach == 0 && Pc("Nobody Knows", "Thing 15").Support.Contains("Nobody%20Knows%20Thing%2015"), "an unknown maker: a search");
        var nothing = Pc("", "", chassis: 0);
        Is(nothing is { Full: "", LinkReach: 0 } && nothing.Support.StartsWith("https://"), "firmware that says nothing");
        Is(Pc("LENOVO", "20UD", "1S20UDCT01WWPF1ABCDE", "1S20UDCT01WWPF1ABCDE").Full == "Lenovo 20UD", "a label with a serial number is not shown: " + Pc("LENOVO", "20UD", "1S20UDCT01WWPF1ABCDE", "1S20UDCT01WWPF1ABCDE").Full);
        foreach (string hand in new[] { "Claw 8 AI+ A2VM", "Claw A1M", "Legion Go 8APU1 (83E1)", "ROG Ally RC71L", "ROG Xbox Ally X RC73XA" }) Is(ComputerList.Fits(ComputerList.Current.Handhelds, hand), "a handheld: " + hand);
        foreach (string not in new[] { "Legion 5 15IAH7", "Cyborg 15 A13VE", "Clawson 15", "ROG Strix G533QS" }) Is(!ComputerList.Fits(ComputerList.Current.Handhelds, not), "no handheld: " + not);
    }

    static void Lists()
    {
        var list = ComputerList.Current;
        Is(list.Makers.Count >= 40 && list.Makers.Select(m => m.Name).Distinct().Count() == list.Makers.Count && list.Makers.All(m => m.Home.Length > 0), "every maker once, with a support page");
        Is(list.Makers.SelectMany(m => new[] { m.Drivers, m.Bios, m.Manual }).Where(l => l.Length > 0).All(l => l.Contains('{')) && list.Makers.Where(m => m.Search.Length > 0).All(m => m.Search.EndsWith("{model}")), "links that change with the model");
        Is(list.Drivers.Count == 2 && list.Drivers.All(d => Version.TryParse(d.Version, out _) && DateTime.TryParse(d.Date, out var t) && t.Year >= 2026), "newest drivers");
        const string Good = """{"updated":"2030-01-01","makers":[{"name":"X","match":"^X","home":"http://bad.example","search":"file:///c:/"}],"drivers":[]}""";
        Is(ComputerList.Parse(Good) is { } p && p.Makers[0].Home == "" && p.Makers[0].Search == "", "links that are not secure web pages are dropped");
        Is(ComputerList.Parse("{}") == null && ComputerList.Parse("x") == null && ComputerList.Parse(Good.Replace("2030-01-01", "soon")) == null && ComputerList.Parse(Good.Replace("[{", "[],\"x\":[{")) == null, "a broken list is not taken");
        Is(!ComputerList.Fits("(", "x") && !ComputerList.Fits("", "x"), "a broken pattern fits nothing");
    }

    /// <summary>What real computers say, from tools/computers.tsv.gz.</summary>
    static void Real(string root)
    {
        var rows = ComputerListMain.Data(root).Where(r => r[0] == "report").ToList();
        int named = 0, broken = 0, label = 0, slow = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var r in rows)
        {
            var pc = PcModel.From(ComputerListMain.Names(r));
            if (pc.Name.Length > 0) named++;
            if (!Uri.TryCreate(pc.Support, UriKind.Absolute, out var u) || u.Scheme != "https" || pc.Support.Contains('{') || pc.Support.Contains(' ')) { if (broken++ < 5) Console.WriteLine("  broken link: " + pc.Support); }
            if (System.Text.RegularExpressions.Regex.IsMatch(pc.Name, "^1S[0-9A-Z]{12,}")) label++;
        }
        slow = (int)clock.ElapsedMilliseconds;
        Console.WriteLine($"  {rows.Count} real computers, {named} with a name ({100.0 * named / rows.Count:0.0}%), {slow} ms");
        Is(rows.Count > 30_000 && named > rows.Count * .97, $"real computers get a name: {named} of {rows.Count}");
        Is(broken == 0, $"every link is whole, {broken} are not");
        Is(label == 0, "no serial numbers");
        // The pages and the website say what the code says.
        var all = ComputerListMain.Build(root);
        Is(all.Count > 10_000 && all.All(e => e.Rate is >= 40 and <= 100), $"{all.Count} models, rates from {all.Min(e => e.Rate)} to {all.Max(e => e.Rate)}");
        Is(ComputerListMain.Points.Sum(p => p.Points) == 100, "the points add up to 100");
        string page = File.ReadAllText(Path.Combine(root, "docs", "SUPPORTED-COMPUTERS.md"));
        Is(page.Contains($"**{all.Count.ToString("N0", System.Globalization.CultureInfo.InvariantCulture)} models**"), "docs/SUPPORTED-COMPUTERS.md is up to date: run NotchHUD.Tests.exe computers");
        string site = File.ReadAllText(Path.Combine(root, "server", "site", "computers.js"));
        Is(site.Contains("Cyborg 15 A13VE") && site.Split("\n")[1].Length > 300_000, "and so is the website");
    }
}
