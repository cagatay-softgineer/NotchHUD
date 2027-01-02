using System.Management;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>A maker of computers or motherboards in computers.json.</summary>
sealed class ComputerMaker
{
    public string Match { get; set; } = "";     // how the maker writes its name into the firmware
    public string Name { get; set; } = "";
    public string Drivers { get; set; } = "";   // the page of one model, with {type}, {code}, {part}, {cpu} or {model} to fill in
    public string Bios { get; set; } = "";
    public string Manual { get; set; } = "";
    public string Search { get; set; } = "";    // the maker's own search for a model
    public string Home { get; set; } = "";      // its support page
    public bool Boards { get; set; }            // also sells motherboards for PCs people build themselves
    public bool Codes { get; set; }             // writes "BOM-WXX9" as the name and "MateBook D" as the family
}

/// <summary>The newest graphics driver known for some cards. An older list only misses a newer one, it never says anything wrong.</summary>
sealed class KnownDriver
{
    public string Match { get; set; } = "";     // the cards it is for
    public string Version { get; set; } = "";
    public string Date { get; set; } = "";
}

/// <summary>Makers, handhelds and newest drivers, shipped in the exe and refreshed from GitHub.</summary>
sealed class ComputerList
{
    public string Updated { get; set; } = "";
    public string Handhelds { get; set; } = "";
    public List<ComputerMaker> Makers { get; set; } = new();
    public List<KnownDriver> Drivers { get; set; } = new();

    static string FilePath => Path.Combine(Log.Folder, "computers.json");
    static ComputerList? _current;
    public static ComputerList Current => _current ??= Load();

    static ComputerList Load()
    {
        ComputerList shipped = new();
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("computers.json");
            if (s != null) shipped = Parse(new StreamReader(s).ReadToEnd()) ?? shipped;
        }
        catch (Exception ex) { Log.Write("computer list: " + ex.Message); }
        try
        {
            if (File.Exists(FilePath) && Parse(File.ReadAllText(FilePath)) is { } saved && saved.IsNewerThan(shipped)) return saved;
        }
        catch (Exception ex) { Log.Write("saved computer list: " + ex.Message); }
        return shipped;
    }

    bool IsNewerThan(ComputerList other) => string.CompareOrdinal(Updated, other.Updated) > 0;

    /// <summary>Null unless the text is a complete list. Links other than to secure web pages are dropped: they are opened with a click.</summary>
    internal static ComputerList? Parse(string json)
    {
        if (json.Length > 512 * 1024) return null;
        ComputerList? list;
        try { list = JsonSerializer.Deserialize<ComputerList>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
        catch (JsonException) { return null; }
        if (list?.Makers is not { Count: > 0 } || list.Drivers == null || !Regex.IsMatch(list.Updated ?? "", @"^\d{4}-\d\d-\d\d$")) return null;
        static string Safe(string? link) => link?.StartsWith("https://", StringComparison.Ordinal) == true ? link : "";
        foreach (var m in list.Makers) (m.Drivers, m.Bios, m.Manual, m.Search, m.Home) = (Safe(m.Drivers), Safe(m.Bios), Safe(m.Manual), Safe(m.Search), Safe(m.Home));
        return list;
    }

    /// <summary>Takes over a downloaded list when it is valid and newer. True when it was.</summary>
    public static bool Accept(string json)
    {
        if (Parse(json) is not { } list || !list.IsNewerThan(Current)) return false;
        _current = list;
        SafeFile.Write(FilePath, json);
        return true;
    }

    internal static bool Fits(string pattern, string text)
    {
        try { return pattern.Length > 0 && Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)); }
        catch { return false; }
    }

    public ComputerMaker? Maker(string name) => Makers.FirstOrDefault(m => Fits(m.Match, name));

    /// <summary>The newest driver known for a card, or null.</summary>
    public KnownDriver? Driver(string gpu) => Drivers.FirstOrDefault(d => Fits(d.Match, gpu));
}

/// <summary>What the firmware says about a PC, in the words Windows passes on.</summary>
sealed record FirmwareNames(string Maker, string Product, string Version, string Family, string BoardMaker, string Board, int Chassis, string Cpu = "");

/// <summary>Which computer this is: a laptop or a ready-made PC by its model, a PC somebody built by its motherboard.</summary>
/// <param name="Name">"Cyborg 15 A13VE", without the maker.</param>
/// <param name="Kind">laptop, handheld, tablet, all-in-one, mini PC or desktop; "" when the firmware does not say</param>
/// <param name="Built">Known by its motherboard only.</param>
sealed partial record PcModel(ComputerMaker? Maker, string MakerName, string Name, string Kind, bool Built)
{
    /// <summary>"MSI Cyborg 15 A13VE".</summary>
    public string Full => Name.Length == 0 ? MakerName
        : MakerName.Length == 0 || Regex.IsMatch(Name, $@"(^|\W){Regex.Escape(MakerName)}(\W|$)", RegexOptions.IgnoreCase) ? Name : $"{MakerName} {Name}";

    public bool Portable => Kind is "laptop" or "handheld" or "tablet";

    /// <summary>"AMD" or "Intel": ASRock sorts its boards by it. "" when not known.</summary>
    public string Cpu { get; init; } = "";

    /// <summary>A link of the maker with this model filled in, or "" when something it needs is not known: a page that does not exist helps nobody.</summary>
    string Fill(string? link)
    {
        if (string.IsNullOrEmpty(link)) return "";
        string plain = Regex.Replace(Name, @"\s*\((MS-)?[0-9A-Z-]+\)$", ""), last = plain.Split(' ')[^1];
        foreach (var (hole, value) in new[]
        {
            ("{type}", LenovoTail().Match(Name) is { Success: true } t ? t.Groups[1].Value.ToLowerInvariant() : LenovoType().IsMatch(Name) ? Name[..4].ToLowerInvariant() : ""),
            ("{code}", (Kind is "desktop" or "mini PC" or "" && Built ? plain : Regex.IsMatch(last, @"[A-Z]+\d") ? last : "").ToLowerInvariant()),
            ("{part}", AcerPart().Match(plain) is { Success: true } p ? p.Value : ""),
            ("{cpu}", Cpu), ("{model}", plain.Contains('/') && link.Contains("{cpu}") ? "" : plain),
        })
        {
            if (!link.Contains(hole)) continue;
            if (value.Length == 0) return "";
            link = link.Replace(hole, Uri.EscapeDataString(value));
        }
        return link;
    }

    /// <summary>The maker's page with the drivers of this very model, or "".</summary>
    public string DriversPage => Fill(Maker?.Drivers);
    public string BiosPage => Fill(Maker?.Bios);
    public string ManualPage => Fill(Maker?.Manual);

    /// <summary>How far the link for drivers goes: 3 the model's own page, 2 the maker's search for it, 1 the maker's support page, 0 a web search.</summary>
    public int LinkReach => DriversPage.Length > 0 ? 3 : Fill(Maker?.Search).Length > 0 ? 2 : Maker is { Home.Length: > 0 } ? 1 : 0;

    /// <summary>The best place for drivers and BIOS versions there is.</summary>
    public string Support => LinkReach switch
    {
        3 => DriversPage, 2 => Fill(Maker!.Search), 1 => Maker!.Home,
        _ => "https://www.google.com/search?q=" + Uri.EscapeDataString($"{(Full.Length > 0 ? Full : "motherboard")} support drivers BIOS"),
    };
    public string SupportText => LinkReach switch { 3 => $"Drivers for {Full}", 2 => $"Find {Name} at {Maker!.Name}", 1 => $"{Maker!.Name} support page", _ => "Search for the maker's support page" };

    /// <summary>What firmware holds when nobody filled it in, and labels of Lenovo and Acer that end in the serial number: no name, and nobody else's business.</summary>
    [GeneratedRegex(@"^(\W*|1S[0-9A-Z]{12,}|NX[0-9A-Z]{18,}|to be filled.*|default( string)?|system (product name|name|manufacturer|version|serial number)|product( name)?|all series|.*\b(platform|chipset)( .*)?|.*\$\(.*|.*modified by.*|.*\bsku[_ ]?(name|number).*|not (specified|applicable|available|defined)|none|null|n/?a|o\.?e\.?m\.?( .*)?|unknown|undefined|empty|invalid|type1.*|standard|notebook|laptop|computer|desktop|pc|x\.x+|[0.x]+|\d\.\d+|rev.*|v\d.*|sku.*|.*\bo\.e\.m\.?|123456789|(system|base ?board)_.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Blank();
    [GeneratedRegex(@"^[0-9A-Z]{4}([0-9A-Z]{6})?$")] private static partial Regex LenovoType();
    [GeneratedRegex(@"\(([0-9A-Z]{4})\)$")] private static partial Regex LenovoTail();
    [GeneratedRegex(@"\b(?=[0-9A-Z]*[A-Z])[0-9A-Z]{2,7}-[A-Z]?\d{1,3}[0-9A-Z]{0,3}\b")] private static partial Regex AcerPart();
    [GeneratedRegex(@"\bMS-[0-9A-Z]{4}\b")] private static partial Regex MsiBoard();

    static string Clean(string? s)
    {
        s = Regex.Replace(s ?? "", @"[\s\p{C}]+", " ").Trim();
        return Blank().IsMatch(s) ? "" : s;
    }

    public static PcModel From(FirmwareNames f, ComputerList? list = null)
    {
        list ??= ComputerList.Current;
        string maker = Clean(f.Maker), name = Clean(f.Product), version = Clean(f.Version), family = Clean(f.Family), boardMaker = Clean(f.BoardMaker), board = Clean(f.Board);
        var known = list.Maker(maker);

        // Lenovo puts the machine type where others put the name, and the name into the version or the family.
        if (known?.Name == "Lenovo" && LenovoType().IsMatch(name) && new[] { version, family }.FirstOrDefault(s => s.Length > 3 && s.Any(char.IsLetter) && !LenovoType().IsMatch(s) && !Regex.IsMatch(s, "^(lenovo|lenovo product|invalid.*)$", RegexOptions.IgnoreCase)) is { } real)
            name = $"{real} ({name[..4]})";
        if (known is { Codes: true } && family.Length > 2 && name.Length > 0 && !name.Contains(' ') && name.Any(char.IsAsciiLetterUpper) && !family.Contains("PC")) name = $"{family} ({name})";
        // "ROG Strix G533QS_G533QS" and "VivoBook_ASUSLaptop X515EA_X515EA"
        if (known?.Name == "ASUS") name = Regex.Replace(Regex.Replace(name, @"_ASUS(Laptop|PC|_Desktop)?\b", ""), @"_[0-9A-Z]+(_[0-9A-Z]+)?$", "");
        name = Regex.Replace(name, @"^(Dell System|Lenovo|ASUS(?= (ROG|TUF|Vivobook|Zenbook|Expert|ProArt))|Micro-Star|SAMSUNG|Acer)\s+(?=\S)|\s+(Notebook|Desktop)? ?PC$", "", RegexOptions.IgnoreCase).Trim();

        string kind = f.Chassis switch
        {
            8 or 9 or 10 or 14 or 31 or 32 => "laptop", 11 => "handheld", 30 => "tablet", 13 => "all-in-one", 35 or 36 => "mini PC", 3 or 4 or 5 or 6 or 7 or 15 or 16 or 24 => "desktop", _ => "",
        };
        if (name.Equals(known?.Name ?? maker, StringComparison.OrdinalIgnoreCase)) name = ""; // only the maker once more
        // Made by somebody at home or in a shop: the board is what has a support page.
        var boardKnown = list.Maker(boardMaker);
        bool same = name.Length > 0 && board.Length > 0 && (board.StartsWith(name, StringComparison.OrdinalIgnoreCase) || name.StartsWith(board, StringComparison.OrdinalIgnoreCase));
        bool built = kind is not ("laptop" or "handheld" or "tablet" or "all-in-one") && board.Length > 0 && (name.Length == 0 || boardKnown is { Boards: true } && (same || MsiBoard().IsMatch(name)));
        if (built) (known, maker, name) = (boardKnown, boardMaker, board);
        else if (name.Length == 0) (known, maker, name) = (known ?? boardKnown, maker.Length > 0 ? maker : boardMaker, board);
        else known ??= maker.Length == 0 ? boardKnown : null;

        if (ComputerList.Fits(list.Handhelds, name)) kind = "handheld";
        return new PcModel(known, known?.Name ?? maker, name, kind, built) { Cpu = f.Cpu.Contains("AMD", StringComparison.OrdinalIgnoreCase) ? "AMD" : f.Cpu.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? "Intel" : "" };
    }

    static PcModel? _this;
    /// <summary>This PC. Takes a moment the first time; call from a worker thread.</summary>
    public static PcModel This => _this ??= From(Read());

    static FirmwareNames Read()
    {
        var all = new Dictionary<string, string>();
        void Query(string what, string from)
        {
            try
            {
                using var s = new ManagementObjectSearcher(@"root\cimv2", $"SELECT {what} FROM {from}") { Options = { Timeout = TimeSpan.FromSeconds(15) } };
                foreach (ManagementObject o in s.Get())
                    using (o)
                        foreach (var p in o.Properties) all.TryAdd($"{from}.{p.Name}", p.Value is Array { Length: > 0 } a ? a.GetValue(0)?.ToString() ?? "" : p.Value?.ToString() ?? "");
            }
            catch (Exception ex) { Log.Write("computer: " + ex.Message); }
        }
        Query("Manufacturer, Model, SystemFamily", "Win32_ComputerSystem");
        Query("Version", "Win32_ComputerSystemProduct");
        Query("Manufacturer, Product", "Win32_BaseBoard");
        Query("ChassisTypes", "Win32_SystemEnclosure");
        Query("Manufacturer, Name", "Win32_Processor");
        string V(string key) => all.GetValueOrDefault(key, "");
        return new(V("Win32_ComputerSystem.Manufacturer"), V("Win32_ComputerSystem.Model"), V("Win32_ComputerSystemProduct.Version"), V("Win32_ComputerSystem.SystemFamily"),
            V("Win32_BaseBoard.Manufacturer"), V("Win32_BaseBoard.Product"), int.TryParse(V("Win32_SystemEnclosure.ChassisTypes"), out int c) ? c : 0, V("Win32_Processor.Manufacturer") + " " + V("Win32_Processor.Name"));
    }
}
