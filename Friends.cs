using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NotchHUD;

/// <summary>A benchmark result somebody sent, under the name you gave it.</summary>
public sealed class Friend
{
    public string Name { get; set; } = "";
    public BenchResult Result { get; set; } = new();
}

/// <summary>
/// Comparing benchmark results without a server: a result becomes a short code to paste into a chat, and the
/// other side adds it. The code holds the parts and the scores, nothing else, and is read as untrusted text.
/// </summary>
static class Friends
{
    const string Mark = "NHB1.";
    const int Most = 50, Top = 100_000;
    static string FilePath => Path.Combine(Log.Folder, "friends.json");
    static List<Friend>? _all;

    public static List<Friend> All() => (_all ??= (SafeFile.Read<List<Friend>>(FilePath) ?? new()).Where(f => f?.Result != null).ToList()).ToList();

    /// <summary>What to paste into a chat: a line for people and the code for NotchHUD.</summary>
    public static string Code(BenchResult r)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes(new object[] { r.Gpu, r.Cpu, r.RamGB, r.Graphics, r.Single, r.Multi, r.Memory, r.Drive, Math.Round(r.CopyGBs, 1), Math.Round(r.LatencyNs, 1), Math.Round(r.ReadMBs), Math.Round(r.RandomMBs, 1) });
        return $"NotchHUD benchmark: {r.Total} points · {r.Gpu} · {r.Cpu}\r\n{Mark}{Convert.ToBase64String(body).TrimEnd('=')}.{Sum(body)}";
    }

    /// <returns>The result, or null and why not.</returns>
    public static BenchResult? Read(string? text, out string why)
    {
        why = "There is no result in the clipboard. Copy the message you were sent, then press this again";
        if (text == null || text.Length > 100_000 || !text.Contains(Mark)) return null;
        why = "The code is not complete. Copy the whole message";
        var m = Regex.Match(text, @"NHB1\.([A-Za-z0-9+/]{20,2000})\.([0-9A-F]{8})(?![0-9A-Fa-f])");
        if (!m.Success) return null;
        try
        {
            string b = m.Groups[1].Value;
            var body = Convert.FromBase64String(b.PadRight((b.Length + 3) / 4 * 4, '='));
            if (Sum(body) != m.Groups[2].Value) return null;
            using var doc = JsonDocument.Parse(body);
            var a = doc.RootElement;
            why = "This code is from another version of NotchHUD";
            if (a.ValueKind != JsonValueKind.Array || a.GetArrayLength() < 12) return null;
            int Score(int i) => a[i].GetInt32() is >= 0 and <= Top and var v ? v : throw new FormatException();
            float Unit(int i) => a[i].GetDouble() is >= 0 and <= 1e6 and var v ? (float)v : throw new FormatException();
            var r = new BenchResult { Gpu = Clean(a[0].GetString(), 80), Cpu = Clean(a[1].GetString(), 80), RamGB = Score(2), Graphics = Score(3), Single = Score(4), Multi = Score(5), Memory = Score(6), Drive = Score(7), CopyGBs = Unit(8), LatencyNs = Unit(9), ReadMBs = Unit(10), RandomMBs = Unit(11) };
            r.Sum(); // worked out here, not believed
            if (r.Total == 0) return null;
            why = "";
            return r;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or InvalidOperationException) { return null; }
    }

    /// <summary>Keeps a result. The same name again replaces the earlier one.</summary>
    public static void Keep(string name, BenchResult r)
    {
        All();
        name = Clean(name, 40);
        _all!.RemoveAll(f => f.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));
        _all.Add(new Friend { Name = name, Result = r });
        if (_all.Count > Most) _all.RemoveAt(0);
        Save();
    }

    public static void Remove(string name) { All(); _all!.RemoveAll(f => f.Name == name); Save(); }

    static void Save()
    {
        if (Config.ReadOnly) return;
        try { SafeFile.Write(FilePath, JsonSerializer.Serialize(_all, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) { History.SaveFailed("the benchmark", ex); }
    }

    static string Clean(string? s, int most)
    {
        s = new string((s ?? "").Where(c => !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).ToArray()).Trim();
        return s.Length > most ? s[..most] : s;
    }

    // Finds a code that was cut or changed on the way. It proves nothing about who made it.
    static string Sum(byte[] body)
    {
        uint h = 2166136261;
        foreach (byte b in body) h = (h ^ b) * 16777619;
        return h.ToString("X8");
    }
}
