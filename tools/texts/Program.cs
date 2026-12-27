// Lists every text NotchHUD can show, with {0}, {1}… where something is filled in, and compares the language
// files with it.
//
//     dotnet run --project tools/texts                    what each file in lang/ lacks
//     dotnet run --project tools/texts -- all.json        every text, as a JSON list
//     dotnet run --project tools/texts -- all.json tr     only what lang/tr.json lacks
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

string root = Directory.GetCurrentDirectory();
while (!File.Exists(Path.Combine(root, "NotchHUD.csproj"))) root = Path.GetDirectoryName(root) ?? throw new Exception("run it inside the repository");
string[] skip = { "Preview.cs", "CockpitPreview.cs" };
var texts = new SortedDictionary<string, string>(StringComparer.Ordinal); // text -> where

const char Gap = '\uE000';
const int Most = 48;

// Every way an expression can turn out, with a gap where only the running program knows.
List<string> Ways(ExpressionSyntax e)
{
    switch (e)
    {
        case LiteralExpressionSyntax l when l.IsKind(SyntaxKind.StringLiteralExpression): return new() { l.Token.ValueText };
        case ParenthesizedExpressionSyntax p: return Ways(p.Expression);
        case ConditionalExpressionSyntax c: return Join(Ways(c.WhenTrue), Ways(c.WhenFalse));
        case SwitchExpressionSyntax s: return s.Arms.Select(a => Ways(a.Expression)).Aggregate(new List<string>(), Join);
        case BinaryExpressionSyntax b when b.IsKind(SyntaxKind.AddExpression): return Times(Ways(b.Left), Ways(b.Right));
        case InterpolatedStringExpressionSyntax i:
            var all = new List<string> { "" };
            foreach (var part in i.Contents)
                all = Times(all, part is InterpolatedStringTextSyntax t ? new() { t.TextToken.ValueText } : part is InterpolationSyntax { FormatClause: null } h ? Ways(h.Expression) : new() { Gap.ToString() });
            return all;
        default: return new() { Gap.ToString() };
    }
}
List<string> Join(List<string> a, List<string> b) => a.Concat(b).Distinct().Take(Most * 4).ToList();
List<string> Times(List<string> a, List<string> b) => a.Count * b.Count > Most * 4 ? a.Count >= b.Count ? a.Select(x => x + Gap).ToList() : b.Select(x => Gap + x).ToList() : a.SelectMany(x => b.Select(y => x + y)).Distinct().ToList();

// A text of its own: "x", $"x", or one of these added to something. A number plus what a function makes of a text is not.
bool Whole(SyntaxNode n) => n switch
{
    LiteralExpressionSyntax l => l.IsKind(SyntaxKind.StringLiteralExpression),
    InterpolatedStringExpressionSyntax => true,
    ParenthesizedExpressionSyntax p => p.Parent is BinaryExpressionSyntax && Whole(p.Expression),
    ConditionalExpressionSyntax c => c.Parent is ParenthesizedExpressionSyntax && (Whole(c.WhenTrue) || Whole(c.WhenFalse)),
    BinaryExpressionSyntax b => b.IsKind(SyntaxKind.AddExpression) && (Whole(b.Left) || Whole(b.Right)),
    _ => false,
};

// Places whose text nobody sees.
bool Hidden(SyntaxNode n)
{
    for (var p = n.Parent; p != null; p = p.Parent)
    {
        if (p is AttributeSyntax or CaseSwitchLabelSyntax or ConstantPatternSyntax or ElementAccessExpressionSyntax) return true;
        if (p is BinaryExpressionSyntax q && (q.IsKind(SyntaxKind.EqualsExpression) || q.IsKind(SyntaxKind.NotEqualsExpression))) return true;
        if (p is InvocationExpressionSyntax c)
        {
            string name = c.Expression.ToString();
            // A text that is only trimmed is still shown; what is trimmed off is not.
            if (c.Expression.Span.Contains(n.Span) && Regex.IsMatch(name, @"\.(TrimStart|TrimEnd)$")) continue;
            if (Regex.IsMatch(name, @"^(Log\.Write|Regex\.|Path\.|File\.|Directory\.|Registry|Environment\.|Process\.|JsonNode|Convert|Encoding|Run$|Net$|Query$|Send$|Command$|Ask$|S$|B$|D$|Vdf|Try$)|\.(Contains|StartsWith|EndsWith|IndexOf|LastIndexOf|Split|Replace|TrimStart|TrimEnd|GetProperty|TryGetProperty|TryGetValue|GetValueOrDefault|OpenSubKey|GetValue|ToString|Equals|Element|Descendants|Going2)$")) return true;
        }
        if (p is ObjectCreationExpressionSyntax o && Regex.IsMatch(o.Type.ToString(), @"Regex|Font|Guid|Exception|Process|Uri|Mutex|PerformanceCounter|ManagementObjectSearcher|Refused|TraceEventSession")) return o.Type.ToString() != "Refused";
        if (p is StatementSyntax or MemberDeclarationSyntax) return false;
    }
    return false;
}

foreach (string file in Directory.GetFiles(root, "*.cs").Where(f => !skip.Contains(Path.GetFileName(f))).Order())
{
    var tree = CSharpSyntaxTree.ParseText(File.ReadAllText(file));
    foreach (var n in tree.GetRoot().DescendantNodes(x => !Whole(x)).Where(Whole))
        if (!Hidden(n)) Take((ExpressionSyntax)n, file, tree);
}
void Take(ExpressionSyntax n, string file, SyntaxTree tree)
{
    // Texts inside what is filled in can be shown on their own too.
    foreach (string way in Ways(n))
        foreach (string line in way.Split('\n'))
        {
            // ". Froze twice" is a sentence that is added to others.
            string s = Regex.Replace(Regex.Replace(line, "^" + Gap + @"*\. (?=\p{L})", ""), Gap + "+", Gap.ToString()).Trim(' ', '•', '·', '▲', '●', '✓');
            // The app looks up what stands between two dots on its own, for something else can be filled in after it.
            // What is glued to the end, such as a reason that is not always known, may be missing as well.
            string Bare(string p) => p.Length > 6 && p[^1] == Gap && (char.IsLetterOrDigit(p[^2]) || p[^2] is '%' or '°') ? p[..^1] : p;
            foreach (string part in s.Contains(" · ") || Bare(s) != s ? s.Split(" · ").SelectMany(p => new[] { p, Bare(p) }).Append(s).Distinct() : new[] { s })
            {
                string one = part.Trim(' ', '•', '·', '▲', '●', '✓');
                if (!Shown(one)) continue;
                int i = 0;
                one = Regex.Replace(one, Gap.ToString(), _ => $"{{{i++}}}");
                if (i <= 9) texts.TryAdd(one, $"{Path.GetFileName(file)}:{tree.GetLineSpan(n.Span).StartLinePosition.Line + 1}");
            }
        }
    foreach (var inner in n.DescendantNodes().OfType<InterpolationSyntax>().SelectMany(h => h.Expression.DescendantNodesAndSelf(x => !Whole(x)).Where(Whole)).Distinct())
        if (!Hidden(inner)) Take((ExpressionSyntax)inner, file, tree);
}
bool Shown(string s)
{
    string plain = s.Replace(Gap, ' ');
    if (Regex.IsMatch(plain, @"^\p{Lu}[^{}<>=|\\]{50,}$")) return true;               // a whole sentence, whatever it mentions
    if (!Regex.IsMatch(plain, @"\p{L}{3}") || Regex.IsMatch(plain, @"[\\{}<>=;|]|://|^\s*[/.]|\.(exe|dll|json|txt|png|xml|js|ini|log|tmp|bak|gz|ps1)\b|[a-z][A-Z][a-z]\w*[a-z][A-Z]|^#")) return false;
    if (!s.Contains(Gap) && Regex.IsMatch(plain.Trim(), @"^[a-z0-9\-_.:/%]+$")) return false;      // names inside the program
    if (Regex.IsMatch(plain.Trim(), @"^[A-Z]\w*[A-Z]\w*$") && !Regex.IsMatch(plain.Trim(), @"^[A-Z]+$")) return false;
    return true;
}

var json = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
// Names of settings and their steps come from the game list.
using (var games = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "games.json"))))
    foreach (var p in games.RootElement.GetProperty("profiles").EnumerateObject())
        foreach (var s in p.Value.GetProperty("settings").EnumerateArray())
        {
            void Add(string t) { if (Regex.IsMatch(t, @"^\p{L}[\p{L} \-()]{2,}$")) texts.TryAdd(t, "games.json"); }
            Add(s.GetProperty("name").GetString()!);
            foreach (string v in s.GetProperty("values").GetString()!.Split(';')) Add(v[(v.IndexOf('=') + 1)..]);
            if (s.TryGetProperty("note", out var note)) texts.TryAdd(note.GetString()!.TrimEnd('.'), "games.json");
        }
// Where in an app to change something.
using (var games = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "games.json"))))
    if (games.RootElement.TryGetProperty("apps", out var apps))
        foreach (var a in apps.EnumerateArray())
            if (a.TryGetProperty("tips", out var tips))
                foreach (var tip in tips.EnumerateArray()) texts.TryAdd(tip.GetString()!.TrimEnd('.'), "games.json");

HashSet<string> Known(string code)
{
    using var d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "lang", code + ".json")));
    return d.RootElement.GetProperty("text").EnumerateObject().Select(p => p.Name).ToHashSet();
}
string[] codes = Directory.GetFiles(Path.Combine(root, "lang"), "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).ToArray();
if (args.Length > 0)
{
    var known = args.Length > 1 ? Known(args[1]) : new();
    File.WriteAllText(args[0], JsonSerializer.Serialize(texts.Where(t => !known.Contains(t.Key)).ToDictionary(t => t.Key, t => t.Value), json));
}
foreach (string code in codes)
{
    var known = Known(code);
    int lack = texts.Keys.Count(t => !known.Contains(t));
    Console.WriteLine($"{code}: {texts.Count - lack} of {texts.Count} texts" + (known.Count(k => !texts.ContainsKey(k)) is > 0 and var old ? $", {old} of its own" : ""));
}
Console.WriteLine($"{texts.Count} texts, {texts.Keys.Sum(t => t.Length)} letters");
