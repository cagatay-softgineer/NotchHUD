using System.Text.Json;

namespace NotchHUD;

/// <summary>Lists what stays English in the timelines of a history: "events history.json [language]". Names of games and programs are expected.</summary>
static class EventTextsMain
{
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        L.Use(a.Length > 1 ? a[1] : "tr");
        var left = new Dictionary<string, (int n, string whole)>();
        foreach (var r in JsonSerializer.Deserialize<List<SessionRecord>>(File.ReadAllText(a[0]))!)
        {
            var lines = r.Events.Select(e => ReportHead.Parse(e) is { Text.Length: > 0 } m ? m.Text : e).Append(r.Note).Concat(SessionReport.Explain(r).Select(x => x.text));
            foreach (string line in lines)
            {
                string t = L.T(line);
                foreach (string part in line.Split(new[] { " · ", ". " }, StringSplitOptions.None).Where(p => p.Any(char.IsLetter) && t.Contains(p)))
                {
                    string key = System.Text.RegularExpressions.Regex.Replace(part, @"\d+([.,]\d+)?", "#");
                    left[key] = (left.GetValueOrDefault(key).n + 1, line);
                }
            }
        }
        foreach (string note in JsonSerializer.Deserialize<List<SessionRecord>>(File.ReadAllText(a[0]))!.Select(r => r.Note).Where(n => n.Length > 0).Take(a.Length > 2 ? int.Parse(a[2]) : 0)) Console.WriteLine($"      {L.T(note)}");
        foreach (var (k, (n, whole)) in left.OrderByDescending(x => x.Value.n)) Console.WriteLine($"{n,5}  {k}      <- {whole}");
        return 0;
    }
}
