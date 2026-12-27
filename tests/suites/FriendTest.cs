using System.Reflection;

namespace NotchHUD;
static class FriendTestMain
{
    static int ok, bad;
    static void Is(bool c, string w)
    {
        if (c)
            ok++;
        else
        {
            bad++;
            Console.WriteLine("FAIL " + w);
        }
    }

    [STAThread]
    internal static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        ApplicationConfiguration.Initialize();
        Application.SetColorMode(SystemColorMode.Dark);
        Config.ReadOnly = false;
        string file = Path.Combine(Log.Folder, "friends.json");
        foreach (var x in Directory.GetFiles(Log.Folder, "friends.json*"))
            File.Delete(x);
        Console.WriteLine(Log.Folder);
        var r = new BenchResult
        {
            At = DateTime.Now,
            Cpu = "AMD Ryzen 7 9800X3D",
            Gpu = "Radeon RX 570 Series",
            RamGB = 32,
            Single = 1001,
            Multi = 987,
            Memory = 1010,
            Graphics = 995,
            Drive = 1003,
            CopyGBs = 59.3f,
            LatencyNs = 74.6f,
            ReadMBs = 3712,
            RandomMBs = 72.4f,
            Remark = "private remark"
        };
        r.Sum();
        string code = Friends.Code(r);
        Console.WriteLine(code + "\n" + code.Length + " characters");
        var b = Friends.Read(code, out var why)!;
        Is(b != null && why == "" && b.Gpu == r.Gpu && b.Cpu == r.Cpu && b.Total == r.Total && b.Drive == 1003 && b.LatencyNs == 74.6f && b.RamGB == 32, "there and back " + why);
        Is(b!.Remark == "" && b.At == default, "nothing else in it");
        Is(Friends.Read("hey look:\n> " + code.Replace("\r\n", "\n> ") + "  nice!", out _)?.Total == r.Total, "inside a chat message");
        foreach (var t in new[]
        {
            null,
            "",
            "hello",
            "NHB1.",
            "NHB1.abc.12345678",
            new string ('N', 200000)
        }

        )
            Is(Friends.Read(t, out why) == null && why.Length > 10, "not a code: " + t?[..Math.Min(12, t.Length)]);
        int cut = 0, n = 0;
        string line = code.Split('\n')[1];
        for (int i = 6; i < line.Length; i++)
        {
            n++;
            if (Friends.Read(line[..i], out _) == null)
                cut++;
        }

        Is(cut == n, $"cut codes refused {cut}/{n}");
        var rnd = new Random(1);
        int took = 0;
        for (int i = 0; i < 20000; i++)
        {
            var c = line.ToCharArray();
            c[rnd.Next(5, c.Length)] = "ABCxyz019+/."[rnd.Next(12)];
            var s = new string (c);
            if (s != line && Friends.Read(s, out _)is { } q && (q.Total != r.Total || q.Gpu != r.Gpu))
                took++;
        }

        Is(took == 0, "changed codes taken: " + took);
        string Make(string json)
        {
            var body = System.Text.Encoding.UTF8.GetBytes(json);
            var sum = (string)typeof(Friends).GetMethod("Sum", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, new object[] { body })!;
            return "NHB1." + Convert.ToBase64String(body).TrimEnd('=') + "." + sum;
        }

        foreach (var j in new[]
        {
            "{\"a\":\"object instead of a list\"}",
            "[1,2,3,4,5,6,7,8,9,10,11,12]",
            "[\"g\",\"c\",32,-5,1,1,1,1,1,1,1,1]",
            "[\"g\",\"c\",32,999999999999,1,1,1,1,1,1,1,1]",
            "[\"g\",\"c\",32,0,0,0,0,0,0,0,0,0]",
            "[\"g\",\"c\",32,1.5,1,1,1,1,1,1,1,1]",
            "[\"g\",\"c\",32,1,1,1,1,1,1e300,1,1,1]",
            "[null,null,null,null,null,null,null,null,null,null,null,null]",
            "this is not json at all, not even close"
        }

        )
            Is(Friends.Read(Make(j), out why) == null && why.Length > 5, "refused: " + j);
        var odd = Friends.Read(Make("[\"Bad\\u0000\\u202e\\ncard " + new string ('x', 300) + "\",\"c\",32,900,900,900,900,900,1,1,1,1]"), out _);
        Is(odd != null && odd.Gpu.Length == 80 && odd.Gpu.StartsWith("Badcard"), "odd names cleaned: " + odd?.Gpu[..12]);
        var f = new BenchForm(new Config(), r.Cpu, r.Gpu, 32, () => "")
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-4000, -4000),
            ShowInTaskbar = false
        };
        f.Show();
        Application.DoEvents();
        ListView L1() => (ListView)typeof(BenchForm).GetField("_old", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(f)!;
        f.Add("Ada", b);
        f.Add("Bora", Friends.Read(code, out _)!);
        f.Add("ada", Friends.Read(code, out _)!);
        Application.DoEvents();
        Is(Friends.All().Count == 2 && L1().SelectedItems.Count == 1 && L1().SelectedItems[0].Text == "ada", "kept, replaced and chosen");
        Is(System.Text.Json.JsonSerializer.Deserialize<List<Friend>>(File.ReadAllText(file))!.Count == 2, "on disk");
        typeof(BenchForm).GetMethod("RemoveFriend", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(f, null);
        Is(Friends.All().Single().Name == "Bora", "removed");
        f.Close();
        for (int i = 0; i < 60; i++)
            Friends.Keep("n" + i, b);
        Is(Friends.All().Count == 50, "fifty at most");
        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad;
    }
}
