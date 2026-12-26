using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>One setting that was changed: what it was and what it became, as in the file and as the player reads it.</summary>
public sealed class AppliedSetting
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string FromText { get; set; } = "";
    public string ToText { get; set; } = "";
}

public sealed class AppliedFile
{
    public string Path { get; set; } = "";
    public string Backup { get; set; } = "";   // copy of the file as it was
    public string Written { get; set; } = "";  // SHA-256 of what was written, to see whether the game changed it since
}

/// <summary>Settings changed in one go, with everything needed to take them back.</summary>
public sealed class Applied
{
    public string Game { get; set; } = "";
    public string Key { get; set; } = "";
    public string Format { get; set; } = "";
    public DateTime At { get; set; }
    public bool Undone { get; set; }
    public List<AppliedSetting> Settings { get; set; } = new();
    public List<AppliedFile> Files { get; set; } = new();
    public string Text => string.Join(", ", Settings.Select(s => $"{s.Name} {s.FromText} → {s.ToText}"));
}

/// <summary>
/// Writes recommended settings into a game's own file and takes them back. The file is copied first, only the
/// values themselves are replaced, and the result is read again before it counts. Games with anti-cheat, games
/// that are running and files that look different from what is known are left alone.
/// </summary>
static class GameWriter
{
    static string Folder => Path.Combine(Log.Folder, "backups");
    static string FilePath => Path.Combine(Log.Folder, "applied.json");
    static readonly object Gate = new();
    static List<Applied>? _all;

    public static List<Applied> All()
    {
        lock (Gate) return (_all ??= (SafeFile.Read<List<Applied>>(FilePath) ?? new()).Where(a => a?.Settings != null && a.Files != null).ToList()).ToList();
    }

    /// <summary>The change that "undo" takes back, or null.</summary>
    public static Applied? Last(string key) => All().LastOrDefault(a => !a.Undone && string.Equals(a.Key, key, StringComparison.OrdinalIgnoreCase));

    static void Save()
    {
        if (Config.ReadOnly) return;
        SafeFile.Write(FilePath, JsonSerializer.Serialize(_all, new JsonSerializerOptions { WriteIndented = true }));
    }

    // Folders and files that anti-cheat programs put next to a game.
    static readonly Regex Guards = new(@"^(EasyAntiCheat(_EOS)?|BattlEye|EAAntiCheat.*|EA AntiCheat|AntiCheatExpert|ACE-.*|mhyprot.*|GameGuard|XIGNCODE.*|FACEIT.*|PunkBuster|pbsvc.*|start_protected_game\.exe|Ricochet.*)$", RegexOptions.IgnoreCase);

    /// <summary>"" when the settings of this game may be written, else why not.</summary>
    public static string Refusal(FoundGame g)
    {
        if (g.Profile == null) return "NotchHUD does not know this game's settings file";
        if (g.Info?.Protected == true) return "This game has anti-cheat, so NotchHUD leaves its files alone. Change these in the game's own menu";
        try
        {
            if (g.Folder.Length > 0 && Directory.Exists(g.Folder) && g.Key != "Minecraft")
            {
                var look = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true };
                if (Directory.EnumerateFileSystemEntries(g.Folder, "*", look).Take(20_000).Any(f => Guards.IsMatch(Path.GetFileName(f))))
                    return "This game comes with anti-cheat, so NotchHUD leaves its files alone. Change these in the game's own menu";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return "The game's folder cannot be read, so NotchHUD leaves its files alone"; }
        return "";
    }

    static bool Runs(FoundGame g)
    {
        var all = Processes.All();
        if (g.Key != "Minecraft") return all.Any(p => string.Equals(p.Name, g.Key, StringComparison.OrdinalIgnoreCase) || g.Info?.Exe.Contains(p.Name, StringComparer.OrdinalIgnoreCase) == true);
        // Every Java may be this one: the folder on its command line tells.
        return all.Where(p => p.Name is "java" or "javaw").Any(p => GameLibrary.InstanceOf(p.Pid) is var f && (f.Length == 0 || string.Equals(f, g.Folder, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>Writes the changes. Returns what was done, or why nothing was.</summary>
    public static (Applied? Done, string Trouble) Apply(FoundGame g, List<SettingAdvice> wanted, DateTime now)
    {
        lock (Gate)
        {
            if (Refusal(g) is { Length: > 0 } no) return (null, no);
            if (Runs(g)) return (null, $"{g.Name} is running and would write its own settings over these when it closes. Close it first");
            var current = GameLibrary.Read(g);
            if (current == null) return (null, "The settings file is gone. Start the game once and try again");
            var set = new List<AppliedSetting>();
            foreach (var w in wanted.Where(w => w.Dir != 0 && w.Key.Length > 0))
            {
                var (def, raw) = current.Items.FirstOrDefault(i => i.Def.Key == w.Key);
                if (def == null || def.NameOf(raw) != w.Now && def.Role != "cap") return (null, $"{w.Name} is no longer set to {w.Now}. Close this window and open it again to see the settings as they are now");
                if (!Regex.IsMatch(w.Raw, @"^[\w\-. ]{1,60}$")) return (null, $"{w.Name} cannot be written");
                set.Add(new AppliedSetting { Key = w.Key, Name = w.Name, From = raw, To = def.Role == "cap" ? Like(raw, w.Raw) : w.Raw, FromText = w.Now, ToText = w.Want });
            }
            if (set.Count == 0) return (null, "There is nothing to change");
            var done = new Applied { Game = g.Name, Key = NotchWindow.GoalKey(g), Format = g.Profile!.Format, At = now, Settings = set };
            string why = Write(done, current.Files, set.ToDictionary(s => s.Key, s => s.To), backup: true);
            if (why.Length > 0) return (null, why);
            All();
            _all!.Add(done);
            Tidy();
            Save();
            Log.Write($"settings of {g.Name} changed: {done.Text}");
            return (done, "");
        }
    }

    /// <summary>A number written the way the game writes it: 144.000000 stays with six places.</summary>
    internal static string Like(string old, string value)
    {
        int dot = old.IndexOf('.');
        return dot >= 0 && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v.ToString("F" + (old.Length - dot - 1), CultureInfo.InvariantCulture) : value;
    }

    /// <summary>
    /// Takes a change back. A file the game has not touched since gets its copy back; in one that changed, only
    /// the settings that are still as they were written are put back.
    /// </summary>
    public static string Undo(Applied a, FoundGame? g)
    {
        lock (Gate)
        {
            if (g != null && Runs(g)) return $"{g.Name} is running. Close it first";
            var kept = new List<string>();
            foreach (var f in a.Files)
            {
                try
                {
                    if (!File.Exists(f.Path)) { kept.Add(Path.GetFileName(f.Path) + " is gone"); continue; }
                    if (Unsafe(f.Path) is { Length: > 0 } no) return no;
                    byte[] data = File.ReadAllBytes(f.Path);
                    if (File.Exists(f.Backup) && Hash(data) == f.Written) { Put(f.Path, File.ReadAllBytes(f.Backup)); continue; }
                    if (!Text(data, out string text, out var encoding, out bool mark)) return $"{Path.GetFileName(f.Path)} cannot be read any more";
                    var values = GameLibrary.Parse(a.Format, text);
                    var back = new Dictionary<string, string>();
                    foreach (var s in a.Settings.Where(s => values.ContainsKey(s.Key)))
                        if (values[s.Key] == s.To) back[s.Key] = s.From; else if (values[s.Key] != s.From) kept.Add($"{s.Name} was changed again since");
                    if (back.Count == 0) continue;
                    if (Replace(a.Format, text, back) is not { } fresh) return "The settings file looks different now. Its copy from before is in " + Path.GetDirectoryName(f.Backup);
                    Put(f.Path, Bytes(fresh, encoding, mark));
                }
                catch (Exception ex) { return $"{Path.GetFileName(f.Path)}: {Explain.File(ex).Why}"; }
            }
            var own = _all?.FirstOrDefault(x => x.At == a.At && x.Key == a.Key);
            if (own != null) own.Undone = true;
            a.Undone = true;
            Save();
            Log.Write($"settings of {a.Game} put back: {a.Text}{(kept.Count > 0 ? " · " + string.Join(", ", kept) : "")}");
            return kept.Count > 0 ? "|" + string.Join(". ", kept) : ""; // done, with a remark
        }
    }

    static string Write(Applied done, List<string> files, Dictionary<string, string> values, bool backup)
    {
        // Everything is worked out before the first file is touched.
        var plan = new List<(string path, byte[] old, byte[] fresh)>();
        var left = values.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string path in files)
        {
            try
            {
                if (Unsafe(path) is { Length: > 0 } no) return no;
                byte[] data = File.ReadAllBytes(path);
                if (!Text(data, out string text, out var encoding, out bool mark)) return $"{Path.GetFileName(path)} is not a plain text file";
                var before = GameLibrary.Parse(done.Format, text);
                var here = values.Where(v => before.ContainsKey(v.Key)).ToDictionary(v => v.Key, v => v.Value);
                if (here.Count == 0) continue;
                if (Replace(done.Format, text, here) is not { } fresh) return $"{Path.GetFileName(path)} is built up differently from what NotchHUD knows, so nothing was changed";
                // Read it again: the wanted values are there and nothing else moved.
                var after = GameLibrary.Parse(done.Format, fresh);
                if (after.Count != before.Count || after.Any(v => v.Value != (here.TryGetValue(v.Key, out string? want) ? want : before.GetValueOrDefault(v.Key))))
                    return $"{Path.GetFileName(path)} did not read back as it should, so nothing was changed";
                plan.Add((path, data, Bytes(fresh, encoding, mark)));
                left.ExceptWith(here.Keys);
            }
            catch (Exception ex) { return $"{Path.GetFileName(path)}: {Explain.File(ex).Why}"; }
        }
        if (left.Count > 0 || plan.Count == 0) return "Not every setting is in the file any more, so nothing was changed";

        string folder = Path.Combine(Folder, done.At.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + " " + Regex.Replace(done.Game, @"[^\w \-]+", "").Trim());
        try
        {
            Directory.CreateDirectory(folder);
            for (int i = 0; i < plan.Count; i++)
            {
                string copy = Path.Combine(folder, $"{i + 1} {Path.GetFileName(plan[i].path)}");
                File.WriteAllBytes(copy, plan[i].old);
                done.Files.Add(new AppliedFile { Path = plan[i].path, Backup = copy, Written = Hash(plan[i].fresh) });
            }
        }
        catch (Exception ex) { return "The copy of the old settings could not be made, so nothing was changed. " + Explain.File(ex).Why; }

        int written = 0;
        try { foreach (var (path, _, fresh) in plan) { Put(path, fresh); written++; } }
        catch (Exception ex)
        {
            foreach (var (path, old, _) in plan.Take(written)) try { Put(path, old); } catch { }
            return $"{Path.GetFileName(plan[written].path)}: {Explain.File(ex).Why}";
        }
        return "";
    }

    /// <summary>NotchHUD runs as administrator, so it only follows the path it was given and never into Windows' own folders.</summary>
    static string Unsafe(string path)
    {
        var f = new FileInfo(path);
        if (f.LinkTarget != null) return $"{f.Name} is a link to another file, so NotchHUD leaves it alone";
        if (path.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase)) return "That is not a game's file";
        if (f.IsReadOnly) return $"{f.Name} is write-protected. Someone did that on purpose, or a tool did. Remove the write protection in its properties first";
        return "";
    }

    static void Put(string path, byte[] data)
    {
        string tmp = path + ".notchhud";
        try
        {
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write)) { f.Write(data); f.Flush(flushToDisk: true); }
            File.Replace(tmp, path, null, ignoreMetadataErrors: true);
        }
        finally { try { File.Delete(tmp); } catch { } }
    }

    static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

    /// <summary>The text with its encoding, only when writing it again gives the very same bytes.</summary>
    static bool Text(byte[] data, out string text, out Encoding encoding, out bool mark)
    {
        mark = false;
        encoding = new UTF8Encoding(false, true);
        int skip = 0;
        if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE) (encoding, skip) = (new UnicodeEncoding(false, false, true), 2);
        else if (data.Length >= 2 && data[0] == 0xFE && data[1] == 0xFF) (encoding, skip) = (new UnicodeEncoding(true, false, true), 2);
        else if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) skip = 3;
        mark = skip > 0;
        try { text = encoding.GetString(data, skip, data.Length - skip); }
        catch (DecoderFallbackException) { (encoding, text) = (Encoding.Latin1, Encoding.Latin1.GetString(data, skip, data.Length - skip)); }
        return !text.Contains('\0') && Bytes(text, encoding, mark).AsSpan().SequenceEqual(data);
    }

    static byte[] Bytes(string text, Encoding e, bool mark)
    {
        byte[] body = e.GetBytes(text);
        if (!mark) return body;
        byte[] head = e is UnicodeEncoding ? e.CodePage == 1201 ? new byte[] { 0xFE, 0xFF } : new byte[] { 0xFF, 0xFE } : new byte[] { 0xEF, 0xBB, 0xBF };
        return head.Concat(body).ToArray();
    }

    /// <summary>The text with new values and nothing else changed. Null when a key is not where it should be.</summary>
    internal static string? Replace(string format, string text, Dictionary<string, string> values)
    {
        foreach (var (key, value) in values)
        {
            string k = Regex.Escape(key);
            Match m;
            switch (format)
            {
                case "valve": // the last one counts, as in the reader
                    m = Regex.Matches(text, "(\"" + k + "\"[ \\t]+\")([^\"]*)(?=\")", RegexOptions.IgnoreCase).LastOrDefault() ?? Match.Empty;
                    break;
                case "ini":
                    m = Regex.Match(text, @"^([ \t]*" + k + @"[ \t]*=[ \t]*""?)([^""\r\n]*?)(?=""?[ \t]*\r?$)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
                    break;
                case "colon":
                    m = Regex.Match(text, @"^([ \t]*" + k + @"[ \t]*[:=][ \t]*""?)([^""\r\n]*?)(?=""?[ \t]*\r?$)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
                    break;
                case "cfg":
                    m = Regex.Matches(text, @"^([ \t]*seta?[ \t]+" + k + "[ \\t]+\")([^\"]*)(?=\")", RegexOptions.Multiline | RegexOptions.IgnoreCase).LastOrDefault() ?? Match.Empty;
                    break;
                case "xml":
                    m = Regex.Match(text, "(<" + k + @"\b[^<>]*?\bvalue\s*=\s*"")([^""]*)(?="")", RegexOptions.IgnoreCase);
                    if (!m.Success) m = Regex.Match(text, "(<" + k + @"(?:\s[^<>/]*)?>\s*)([^<>]*?)(?=\s*</" + k + ">)", RegexOptions.IgnoreCase);
                    break;
                case "options":
                    if (Option(text, key, value) is not { } changed) return null;
                    text = changed;
                    continue;
                default: return null;
            }
            if (!m.Success) return null;
            text = text[..m.Groups[2].Index] + value + text[(m.Groups[2].Index + m.Groups[2].Length)..];
        }
        return text;
    }

    /// <summary>
    /// Cyberpunk 2077 keeps the position in the list next to each value. Lists the game puts together while it
    /// runs are not in the file, so their position is not known and they are left alone.
    /// </summary>
    static string? Option(string text, string key, string value)
    {
        var at = Regex.Match(text, "\"name\"\\s*:\\s*\"" + Regex.Escape(key) + "\"");
        if (!at.Success) return null;
        int end = text.IndexOf('}', at.Index), start = text.LastIndexOf('{', at.Index);
        if (end < 0 || start < 0) return null;
        string part = text[start..(end + 1)];
        using var doc = JsonDocument.Parse(part);
        var old = doc.RootElement.GetProperty("value");
        string? fresh;
        if (doc.RootElement.TryGetProperty("values", out var list) && doc.RootElement.TryGetProperty("index", out _))
        {
            int i = list.EnumerateArray().ToList().FindIndex(v => v.ToString() == value);
            if (i < 0) return null;
            fresh = Regex.Replace(part, "(\"index\"\\s*:\\s*)-?\\d+", m => m.Groups[1].Value + i);
        }
        else if (old.ValueKind is JsonValueKind.True or JsonValueKind.False) fresh = part;
        else return null;
        string json = old.ValueKind switch { JsonValueKind.String => JsonSerializer.Serialize(value), JsonValueKind.True or JsonValueKind.False => value.ToLowerInvariant(), _ => value };
        fresh = Regex.Replace(fresh, "(\"value\"\\s*:\\s*)(\"(?:[^\"\\\\]|\\\\.)*\"|[^,\\s}\\]]+)", m => m.Groups[1].Value + json);
        return text[..start] + fresh + text[(end + 1)..];
    }

    /// <summary>Whether one setting can be written, for the tick box next to it.</summary>
    public static bool Can(FoundGame g, GameSettings now, SettingAdvice a)
    {
        if (a.Dir == 0 || a.Key.Length == 0 || a.Raw.Length == 0) return false;
        if (g.Profile?.Format != "options") return true;
        try { return Option(File.ReadAllText(now.Files[0]), a.Key, a.Raw) != null; } catch { return false; }
    }

    /// <summary>Copies are kept for the last forty changes.</summary>
    static void Tidy()
    {
        while (_all!.Count > 40)
        {
            foreach (var f in _all[0].Files)
                try
                {
                    string? dir = Path.GetDirectoryName(f.Backup);
                    if (dir == null || !dir.StartsWith(Folder + "\\", StringComparison.OrdinalIgnoreCase)) continue;
                    File.Delete(f.Backup);
                    if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
                }
                catch { }
            _all.RemoveAt(0);
        }
    }

    internal static void Forget() { lock (Gate) _all = null; }
}
