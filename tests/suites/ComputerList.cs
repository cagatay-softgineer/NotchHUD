using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>
/// The list of supported laptops, PCs and motherboards: every name from tools/computers.tsv.gz goes through the app's own recognition, and
/// what comes out is written to docs/computers, docs/SUPPORTED-COMPUTERS.md and server/site/computers.js.
/// NotchHUD.Tests.exe computers [repository]
/// </summary>
static class ComputerListMain
{
    /// <param name="Readings">2 temperature, load, clock and power of the processor; 1 the load only; 0 nothing</param>
    /// <param name="Sure">False when no report says which processor is in it: the worst case counts.</param>
    /// <param name="Cares">Battery wear on what has a battery, named fans on motherboards.</param>
    internal sealed record Entry(ComputerMaker Maker, PcModel Pc, string Kind, int Readings, bool Sure, bool Cares, int Reach, string Page, int Seen)
    {
        public int Rate => Points[0].Points + Points[1].Points + (Readings == 2 ? 25 : Readings == 1 ? 8 : 0) + (Cares ? 10 : 0) + Reach switch { 3 => 25, 2 => 15, 1 => 8, _ => 0 };
    }

    internal static readonly (string Key, string Name, int Points, string What)[] Points =
    {
        ("known", "Recognised by name", 15, "NotchHUD shows the real name of the laptop or PC; of a PC built from parts, the motherboard's."),
        ("checks", "Measured and checked", 25, "FPS, frame times, stutters, alerts and the sanity check. The same on every PC with 64-bit Windows 10 or 11 and an Intel or AMD processor."),
        ("cpu", "Processor readings", 25, "Temperature, load, clock and power. 8 points when only the load can be read yet."),
        ("care", "Battery or fans", 10, "Laptops and handhelds: battery charge and wear. Motherboards: fans by name."),
        ("links", "Drivers and manuals", 25, "A link to the driver page of this very model. 15 points for the maker's own search for the model, 8 for its support page."),
    };

    internal static List<string[]> Data(string root)
    {
        using var z = new GZipStream(File.OpenRead(Path.Combine(root, "tools", "computers.tsv.gz")), CompressionMode.Decompress);
        return new StreamReader(z, Encoding.UTF8).ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('\t')).ToList();
    }

    internal static FirmwareNames Names(string[] r) => new(r[1], r[2], r[3], r[4], r[5], r[6], r[7] switch
    {
        "Notebook" => 10, "Laptop" => 9, "Portable" => 8, "Sub Notebook" => 14, "Convertible" => 31, "Detachable" => 32, "Tablet" => 30, "Hand Held" => 11, "All In One" => 13, "Mini PC" => 35, "Stick PC" => 36,
        "Desktop" => 3, "Low Profile Desktop" => 4, "Mini Tower" => 6, "Tower" => 7, "Space-saving" => 15, "Lunch Box" => 16, _ => 2,
    }, r[8]);

    /// <summary>What the sensor library 0.9.6 reads on a processor; null for one from before 2016 or not known.</summary>
    internal static int? Readings(string cpu)
    {
        if (Hardware.Cpu(cpu, float.NaN).Known is not { Year: >= 2015 } k) return null;
        if (Regex.IsMatch(k.Family, "Excavator|Carrizo|Bristol")) return 0;
        return Regex.IsMatch(k.Family, "Panther|Wildcat|Xeon 600") || Regex.IsMatch(cpu, @"Ultra \d 2\d\dU") ? 1 : 2;
    }

    /// <summary>One name however it is written. Lenovo's machine types and MSI's board numbers do not make another model; the code of a MateBook does.</summary>
    static string Key(string name) => Regex.Replace(Regex.Replace(name, @"\s*\((MS-)?[0-9A-Z]{4}\)$", ""), "[^0-9A-Za-z+]", "").ToUpperInvariant();

    /// <summary>A name somebody can look for, not a bare number.</summary>
    static bool Proper(string name) => name.Length > 1 && name.Any(char.IsLetter) && !Regex.IsMatch(name, @"^([0-9A-F]{4}|\d+[A-Z]?|\W.*|0x.*|LNV.*|[12][0-9][0-9A-Z]{2}([0-9A-Z]{6})?|.{70,})$");

    internal static List<Entry> Build(string root)
    {
        var data = Data(root);
        var fans = data.Where(r => r[0] == "fans").Select(r => r[1]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var by = new Dictionary<(string, string), Entry>();
        var cpus = new Dictionary<string, int?>();
        foreach (var r in data.Where(r => r[0] == "report"))
        {
            if (!cpus.TryGetValue(r[8], out var reads)) cpus[r[8]] = reads = Readings(r[8]);
            if (reads is not int level) continue;
            var pc = PcModel.From(Names(r));
            if (pc.Maker is not { } maker || !Proper(pc.Name)) continue;
            if (pc.Kind.Length == 0 && !pc.Built) continue; // a name without a kind is usually a board somebody gave another name
            string kind = pc.Built ? "motherboard" : pc.Kind;
            bool cares = pc.Built ? fans.Contains(pc.Name) : pc.Portable;
            var e = new Entry(maker, pc, kind, level, true, cares, pc.LinkReach, pc.LinkReach == 3 ? pc.DriversPage : "", int.Parse(r[9]));
            var key = (maker.Name, Key(pc.Name));
            // The same model with other processors: what counts is what every one of them gets. On a motherboard the buyer chooses.
            by[key] = by.TryGetValue(key, out var old) ? (e.Reach > old.Reach ? e : old) with { Readings = pc.Built ? Math.Max(level, old.Readings) : Math.Min(level, old.Readings), Seen = old.Seen + e.Seen } : e;
        }
        foreach (var r in data.Where(r => r[0] == "official"))
        {
            var maker = ComputerList.Current.Makers.First(m => m.Name == r[1]);
            var key = (maker.Name, Key(r[2]));
            // ASUS writes TUF-GAMING-B760-PLUS in addresses and lists many laptops by their code only, which ends the name in Windows.
            if (by.ContainsKey(key) || r[3] == "laptop" && by.Any(x => x.Key.Item1 == maker.Name && maker.Name == "ASUS" && x.Key.Item2.EndsWith(Key(r[2].Split(' ')[^1]), StringComparison.Ordinal))) continue;
            // Samsung's pages go by code, and reports have the name with it: "Galaxy Book4 Pro 360 (960QGK)".
            if (maker.Name == "Samsung" && Regex.Match(r[2], @"\d{3}[A-Z]{3}") is { Success: true } code && by.FirstOrDefault(x => x.Key.Item1 == "Samsung" && x.Key.Item2.Contains(code.Value)) is { Value: { } same } at)
            {
                string better = r[2].StartsWith("Galaxy") && !same.Pc.Name.Contains(' ') ? r[2] : same.Pc.Name, own = same.Page.Length > 0 ? same.Page : r[4];
                by[at.Key] = same with { Pc = same.Pc with { Name = better }, Page = own, Reach = own.Length > 0 ? 3 : same.Reach };
                continue;
            }
            bool board = r[3] == "motherboard";
            var pc = new PcModel(maker, maker.Name, board && r[4].Contains("model2Name") ? r[2].Replace('-', ' ') : r[2], board ? "desktop" : r[3], board);
            string page = r[4].Length > 0 ? r[4] : pc.LinkReach == 3 ? pc.DriversPage : "";
            by[key] = new Entry(maker, pc, r[3], 1, false, board ? fans.Any(f => Key(f) == key.Item2) : pc.Portable, page.Length > 0 ? 3 : pc.LinkReach, page, 0);
        }
        return by.Values.OrderBy(e => e.Maker.Name).ThenBy(e => e.Pc.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    static readonly string[] Kinds = { "laptop", "handheld", "tablet", "all-in-one", "mini PC", "desktop", "motherboard" };

    internal static int Main(string[] a)
    {
        Config.ReadOnly = true;
        string root = a.Length > 0 ? a[0] : TestRunner.Root, docs = Path.Combine(root, "docs", "computers");
        var all = Build(root);
        Directory.CreateDirectory(docs);
        foreach (string old in Directory.GetFiles(docs, "*.md")) File.Delete(old);
        static string N(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        static string Cell(string s) => s.Replace("|", "/").Replace("<", "&lt;");
        static string Many(string kind, int n) => n == 1 ? kind : kind switch { "mini PC" => "mini PCs", "all-in-one" => "all-in-ones", _ => kind + "s" };

        var brands = all.GroupBy(e => e.Maker.Name).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToList();
        var index = new StringBuilder();
        foreach (var g in brands)
        {
            string file = Regex.Replace(g.Key.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-') + ".md", boards = file[..^3] + "-motherboards.md";
            bool apart = g.Count(e => e.Kind == "motherboard") > 400; // GitHub does not show pages over 512 KB
            var m = g.First().Maker;
            var kinds = Kinds.Select(k => (k, n: g.Count(e => e.Kind == k))).Where(x => x.n > 0).ToList();
            index.Append($"| [{g.Key}](computers/{file}) | {N(g.Count())} | {string.Join(", ", kinds.Select(x => $"{N(x.n)} {Many(x.k, x.n)}"))} | {g.Average(e => e.Rate):0}% | {(g.Count(e => e.Reach == 3) is > 0 and var own ? $"{N(own)} models" : g.Any(e => e.Reach == 2) ? "search for the model" : "support page")} | [Support page]({m.Home}) |\n");
            var sb = new StringBuilder($"# {g.Key}\n\n{N(g.Count())} models that NotchHUD recognises: {string.Join(", ", kinds.Select(x => $"{N(x.n)} {Many(x.k, x.n)}"))}. [Support page of {g.Key}]({m.Home}) · [All makers and how *Support* is counted](../SUPPORTED-COMPUTERS.md)\n");
            if (g.Any(e => !e.Sure)) sb.Append("\n**+** after the number: no report says yet which processors are in it, so the worst case counts and it can be higher.\n");
            if (apart) sb.Append($"\nIts motherboards have [a page of their own]({boards}).\n");
            foreach (var (k, n) in kinds)
            {
                string title = Many(k, 2);
                if (apart && k == "motherboard")
                {
                    File.WriteAllText(Path.Combine(docs, file), sb.ToString(), new UTF8Encoding(false));
                    sb = new StringBuilder($"# {g.Key} motherboards\n\n[Laptops and PCs of {g.Key}]({file}) · [All makers and how *Support* is counted](../SUPPORTED-COMPUTERS.md)\n\n**+** after the number: no report says yet which processors are on it, so the worst case counts and it can be higher.\n");
                    file = boards;
                }
                sb.Append($"\n## {char.ToUpperInvariant(title[0])}{title[1..]} ({N(n)})\n\n| Model | Support | Processor | {(k == "motherboard" ? "Fans by name | " : "")}Drivers |\n|---|---:|---|{(k == "motherboard" ? "---|" : "")}---|\n");
                foreach (var e in g.Where(e => e.Kind == k))
                    sb.Append($"| {Cell(e.Pc.Name)} | {e.Rate}%{(e.Sure ? "" : "+")} | {(!e.Sure ? "depends" : e.Readings switch { 2 => "all readings", 1 => "load only", _ => "–" })} | {(k == "motherboard" ? (e.Cares ? "yes" : "–") + " | " : "")}{(e.Page.Length > 0 ? $"[this model]({e.Page})" : e.Reach == 2 ? $"[search]({e.Pc.Support})" : "–")} |\n");
            }
            File.WriteAllText(Path.Combine(docs, file), sb.ToString(), new UTF8Encoding(false));
        }

        string text = $"""
            # Supported laptops, PCs and motherboards

            NotchHUD recognises the **{N(all.Count)} models** of **{brands.Count} makers** below: {string.Join(", ", Kinds.Select(k => (k, n: all.Count(e => e.Kind == k))).Where(x => x.n > 0).Select(x => $"{N(x.n)} {Many(x.k, x.n)}"))}. **{N(all.Count(e => e.Reach == 3))}** of them have a link to the maker's driver page for that very model. On average they are supported **{all.Average(e => e.Rate):0}%**.

            **Your model is not here?** NotchHUD works all the same. FPS, stutters, alerts, history and the sanity check are the same on every PC with 64-bit Windows 10 or 11 and an Intel or AMD processor. The list says what it knows on top of that. Processors and graphics cards have [a list of their own](SUPPORTED-HARDWARE.md).

            **Where is it used?** *Sanity check* (right-click the tray icon, *Health*) names your PC and links to its drivers, its BIOS and its manual, where the maker has such pages.

            ## Makers

            | Maker | Models | Which | Support | Own driver page | |
            |---|---:|---|---:|---|---|
            {index.ToString().TrimEnd('\n')}

            ## How *Support* is counted

            | What | Points | |
            |---|---:|---|
            {string.Join("\n", Points.Select(p => $"| {p.Name} | {p.Points} | {p.What} |"))}

            A model marked with **+** comes from its maker's list, and no report says yet which processors are in it. The worst case counts, so it can be higher. Graphics cards are left out because most models are sold with several.

            ## Where the names come from

            - **{N(all.Count(e => e.Seen > 0))} models** from the reports of real computers that [linux-hardware.org](https://linux-hardware.org) publishes in [linuxhw/DMI](https://github.com/linuxhw/DMI) ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)), shortened and sorted here. They hold what the firmware says, in the words Windows passes on, and each went through NotchHUD's own recognition. They end in January 2025 and only computers with a processor from 2016 or later count.
            - **{N(all.Count(e => e.Seen == 0))} models** from their makers and from open projects: the lists of support pages that ASUS, ROG and Samsung publish, the firmware service [LVFS](https://fwupd.org) for Dell, HP and Lenovo, [msi-ec](https://github.com/MControlSuite/msi-ec) for MSI laptops, the newest [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) for motherboards, the Linux kernel, and the makers' pages for models of 2025 and 2026.
            - **Fans by name**: the motherboards that LibreHardwareMonitor 0.9.6 knows.
            - **Links**: the form of each maker's addresses was tried with real models, not every single page. A maker can move or drop a page.

            No list holds every model ever sold: shops and regions get names of their own. Models that are only sold with ChromeOS, Windows on Arm or as servers are left out.

            ## A model is missing or wrong

            [Open an issue](https://github.com/cagatay-softgineer/NotchHUD/issues) with the line *Computer* from the sanity check. Makers and links are in [`computers.json`](../computers.json), which NotchHUD fetches once a day. This page and the ones per maker are written by `tools/make-computers.py` and `NotchHUD.Tests.exe computers`.

            """;
        File.WriteAllText(Path.Combine(root, "docs", "SUPPORTED-COMPUTERS.md"), text.Replace("\r\n", "\n"), new UTF8Encoding(false));

        // The website: names with what cannot be worked out from the maker's pattern.
        var json = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        object Row(Entry e)
        {
            string own = "";
            if (e.Page.Length > 0)
            {
                var (head, tail) = Ends(e.Maker.Drivers);
                own = e.Page.StartsWith(head, StringComparison.Ordinal) && e.Page.EndsWith(tail, StringComparison.Ordinal) && !e.Page.Contains('?') ? e.Page[head.Length..^tail.Length] : e.Page;
            }
            return new object[] { e.Pc.Name, Array.IndexOf(Kinds, e.Kind), e.Rate, e.Sure ? e.Readings : 3, own };
        }
        var site = new
        {
            kinds = Kinds,
            points = Points.Select(p => new { key = p.Key, points = p.Points }),
            brands = brands.Select(g => { var m = g.First().Maker; return new { name = g.Key, home = m.Home, search = m.Search.Replace("{model}", ""), drivers = Ends(m.Drivers) is var d && m.Drivers.Length > 0 ? new[] { d.Item1, d.Item2 } : null, manual = m.Manual.Length > 0 ? new[] { Ends(m.Manual).Item1, Ends(m.Manual).Item2 } : null, rows = g.OrderByDescending(e => e.Rate).ThenBy(e => e.Pc.Name, StringComparer.OrdinalIgnoreCase).Select(Row) }; }),
        };
        File.WriteAllText(Path.Combine(root, "server", "site", "computers.js"), "// Written by NotchHUD.Tests.exe computers: the laptops, PCs and motherboards on the website. Names partly from linuxhw/DMI, CC BY 4.0.\nwindow.COMPUTERS = " + JsonSerializer.Serialize(site, json) + ";\n", new UTF8Encoding(false));

        Console.WriteLine($"{all.Count} models of {brands.Count} makers, {all.Count(e => e.Reach == 3)} with a page of their own, average {all.Average(e => e.Rate):0.0}%");
        foreach (var g in brands) Console.WriteLine($"{g.Key,-14} {g.Count(),5}  {g.Average(e => e.Rate):0}%  direct {g.Count(e => e.Reach == 3)}  e.g. {string.Join(" · ", g.Where((_, i) => i % Math.Max(1, g.Count() / 6) == 0).Take(6).Select(e => e.Pc.Name))}");
        return 0;
    }

    /// <summary>What stands before and after the part of an address that changes with the model.</summary>
    static (string, string) Ends(string link) => link.Length == 0 ? ("", "") : (link[..link.IndexOf('{')], link[(link.LastIndexOf('}') + 1)..]);
}
