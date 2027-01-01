using System.Diagnostics;
using System.Drawing.Imaging;

namespace NotchHUD;

/// <summary>
/// The Cockpit moving with the music: the beat found in made-up songs whose beat is known, at any volume and
/// sample rate, no beats in noise, tones or silence; and the drawing, which must stay off the cards, put the room
/// around them back exactly, and be quick enough for 60 pictures a second. "live" also listens to this PC's speakers.
/// </summary>
static class MusicTestsMain
{
    static int ok, bad;
    static void Is(bool c, string w)
    {
        if (c) ok++;
        else { bad++; Console.WriteLine("FAIL " + w); }
    }

    /// <summary>A song: a kick on every beat, a hi-hat between, a chord under it all. Returns the times of the kicks.</summary>
    static (float[] samples, List<double> kicks) Song(int rate, double bpm, double seconds, float volume, int seed = 1, bool swing = false, bool bassline = false)
    {
        var rnd = new Random(seed);
        var s = new float[(int)(rate * seconds)];
        var kicks = new List<double>();
        double beat = 60 / bpm;
        for (double t = 0.05; t < seconds; t += beat) kicks.Add(t);
        foreach (double k in kicks)
        {
            int at = (int)(k * rate);
            for (int i = 0; i < rate * 0.25 && at + i < s.Length; i++)
            {
                double x = i / (double)rate, f = 50 + 90 * Math.Exp(-x * 30);
                s[at + i] += (float)(0.9 * Math.Sin(Math.Tau * f * x) * Math.Exp(-x * 14));
            }
            int hat = (int)((k + beat * (swing ? 0.62 : 0.5)) * rate);
            for (int i = 0; i < rate * 0.04 && hat + i < s.Length; i++) s[hat + i] += (float)((rnd.NextDouble() * 2 - 1) * 0.25 * Math.Exp(-i / (double)rate * 90));
        }
        for (int i = 0; i < s.Length; i++)
        {
            double x = i / (double)rate;
            s[i] += (float)(0.12 * (Math.Sin(Math.Tau * 220 * x) + Math.Sin(Math.Tau * 277.2 * x) + Math.Sin(Math.Tau * 329.6 * x)));
            if (bassline)
            {
                // A held bass that changes note every half beat, as loud as the kick: only the kick is a beat.
                double[] notes = { 55, 65.4, 49, 73.4 };
                double f = notes[(int)(x / (60 / bpm / 2)) % 4], ph = x * f % 1;
                s[i] += (float)(0.35 * (2 * ph - 1));
            }
            s[i] *= volume;
        }
        return (s, kicks);
    }

    /// <summary>Feeds the samples in pieces of 10 ms, as the listener does, and notes when each beat was found.</summary>
    static List<double> Found(Beat b, float[] s)
    {
        var found = new List<double>();
        int piece = b.Rate / 100, seen = 0;
        for (int i = 0; i < s.Length; i += piece)
        {
            b.Add(s.AsSpan(i, Math.Min(piece, s.Length - i)));
            var p = b.Now();
            if (p.Beats != seen) { seen = p.Beats; found.Add(b.Clock - p.SinceBeat); }
        }
        return found;
    }

    static void Check(string name, int rate, double bpm, float volume, bool swing = false, bool bassline = false, double share = 0.9, double stray = 0.05)
    {
        var (s, kicks) = Song(rate, bpm, 24, volume, swing: swing, bassline: bassline);
        var found = Found(new Beat(rate), s).Where(t => t > 6).ToList();
        var want = kicks.Where(t => t > 6).ToList();
        int hit = want.Count(k => found.Any(f => Math.Abs(f - k) < 0.07));
        int wrong = found.Count(f => !want.Any(k => Math.Abs(f - k) < 0.07));
        var tb = new Beat(rate); Found(tb, s);
        var offs = found.Select(f => want.Select(k => f - k).OrderBy(Math.Abs).First()).ToList();
        Console.WriteLine($"{name}: {want.Count} kicks, {found.Count} beats found, {hit} on a kick, {wrong} off, tempo {tb.Tempo.Bpm:0.0} clear {tb.Tempo.Sure:0.00} rise {tb.Tempo.Rise:0.00}, typical offset {(offs.Count > 0 ? offs.OrderBy(x => x).ElementAt(offs.Count / 2) * 1000 : 0):0} ms");
        Is(hit >= want.Count * share, $"{name}: {share:P0} of the kicks found ({hit} of {want.Count})");
        Is(wrong <= want.Count * stray, $"{name}: few beats where there is none ({wrong})");
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint SendMessage(IntPtr h, int m, nint w, nint l);

    static IEnumerable<Control> All(Control c) { foreach (Control x in c.Controls) { yield return x; foreach (var y in All(x)) yield return y; } }

    /// <summary>The delay on the Cockpit page as a user sets it, and the page following settings changed elsewhere.</summary>
    static void DelayPage()
    {
        var was = Listener.Pretend;
        Listener.Pretend = ("Sonix Z7", true);
        try
        {
            var host = new ComboHost();
            using var sf = new SettingsForm(host) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, -4000), ShowInTaskbar = false };
            sf.Show();
            sf.Open("Cockpit");
            for (int i = 0; i < 5; i++) Application.DoEvents();
            Button? Find(string text) => All(sf).OfType<Button>().FirstOrDefault(b => b.Text == text && !b.IsDisposed);
            Is(All(sf).OfType<TrackBar>().All(b => b.Maximum != 500), "delay: no slider for it any more");
            var combo = All(sf).OfType<ComboBox>().FirstOrDefault(c => c.Items.Contains("Sonix Z7 (in use)"));
            Is(combo != null && combo.Items.Contains("Vexa S40"), "delay: every output can be chosen, the one in use first");
            var mic = All(sf).OfType<ComboBox>().FirstOrDefault(c => c.Items.Contains("Automatic"));
            Is(mic != null && mic.Items.Contains("Kalo M2") && !mic.Items.Contains("Sonix Z7 HF"), "delay: microphones to choose from, none of a Bluetooth headset");
            for (int i = 0; i < 3; i++) { Find("+ 10 ms")?.PerformClick(); for (int k = 0; k < 5; k++) Application.DoEvents(); }
            Is(host.Config.MusicDelay.GetValueOrDefault("Sonix Z7", -1) == 230, $"delay: + 10 ms three times from 200 gives 230 ({host.Config.MusicDelay.GetValueOrDefault("Sonix Z7", -1)})");
            Is(All(sf).OfType<Label>().Any(l => l.Text == "230 ms"), "delay: the page shows 230 ms");
            Find("− 10 ms")?.PerformClick(); for (int k = 0; k < 5; k++) Application.DoEvents();
            Is(host.Config.MusicDelay["Sonix Z7"] == 220, "delay: − 10 ms takes it back");
            if (combo != null)
            {
                combo = All(sf).OfType<ComboBox>().First(c => c.Items.Contains("Vexa S40"));
                combo.SelectedItem = "Vexa S40";
                for (int k = 0; k < 8; k++) Application.DoEvents();
                Is(All(sf).OfType<Label>().Any(l => l.Text == "0 ms"), "delay: a wired output shows its own delay, 0 ms");
                Find("+ 10 ms")?.PerformClick(); for (int k = 0; k < 5; k++) Application.DoEvents();
                Is(host.Config.MusicDelay.GetValueOrDefault("Vexa S40", -1) == 10 && host.Config.MusicDelay["Sonix Z7"] == 220, "delay: each output keeps its own");
            }
            // a shortcut changes a setting while the page is open
            sf.Open("Appearance");
            for (int k = 0; k < 5; k++) Application.DoEvents();
            bool before = host.Config.Wide;
            host.Config.Wide = !before; // as the shortcut for the wide bar does
            var until = Environment.TickCount64 + 2000;
            while (Environment.TickCount64 < until) { Application.DoEvents(); Thread.Sleep(20); }
            var box = All(sf).OfType<CheckBox>().FirstOrDefault(c => c.Text.StartsWith("Wide detail bar") && !c.IsDisposed);
            Is(box != null && box.Checked == !before, "settings: a change made elsewhere shows on the open page within a second");
        }
        finally { Listener.Pretend = was; }
    }

    public static int Main(string[] args)
    {
        if (args.Contains("delay")) { DelayPage(); return 0; }
        if (args.Contains("tune"))
        {
            var rnd0 = new Random(3);
            var noise0 = Enumerable.Range(0, 48000 * 15).Select(_ => (float)(rnd0.NextDouble() * 2 - 1) * 0.3f).ToArray();
            var songs = new[] { (48000, 120.0, 0.8f, false, false), (44100, 96, 0.5f, false, false), (96000, 140, 0.7f, true, false), (48000, 174, 0.6f, false, false), (48000, 128, 0.6f, false, true) }
                .Select(x => (x.Item1, Song(x.Item1, x.Item2, 24, x.Item3, swing: x.Item4, bassline: x.Item5))).ToList();
            foreach (float hz in new[] { 160f, 220f })
                foreach (float sure in new[] { 1.3f, 1.6f, 2f, 2.5f })
                {
                    (Beat.LowHz, Beat.Sure) = (hz, sure);
                    int hits = 0, want = 0, off = 0;
                    foreach (var (rate, (s, kicks)) in songs)
                    {
                        var f = Found(new Beat(rate), s).Where(x => x > 6).ToList(); var w = kicks.Where(x => x > 6).ToList();
                        want += w.Count; hits += w.Count(k => f.Any(x => Math.Abs(x - k) < 0.07)); off += f.Count(x => !w.Any(k => Math.Abs(x - k) < 0.07));
                    }
                    var nb = new Beat(48000);
                    int n = Found(nb, noise0).Count(x => x > 6);
                    Console.WriteLine($"{hz,4} Hz  sure {sure}:  kicks {hits}/{want}  off {off}  noise {n} in 9 s (clear {nb.Tempo.Sure:0.00})");
                }
            return 0;
        }
        if (args.Length >= 2 && args[0] == "pictures")
        {
            // The Cockpit at a beat, a fifth of a second later and without music, for looking at.
            foreach (string theme in new[] { "Ice", "Synthwave", "Cyberpunk", "Matrix", "Luxe", "Glass" })
            {
                var d = CockpitPreview.Social(CockpitPreview.Sample(false));
                using var view = new CockpitView();
                view.Setup(new Size(2560, 1440), theme, false, null, d.Extra);
                using var bmp = new Bitmap(2560, 1440, PixelFormat.Format32bppPArgb);
                view.Draw(bmp, d, true, true, 1);
                var bands = Enumerable.Range(0, Beat.BandCount).Select(i => 0.9f - i * 0.025f + 0.15f * MathF.Sin(i * 1.7f)).ToArray();
                foreach (var (name, since) in new[] { ("beat", 0.02), ("wave", 0.2) })
                {
                    view.DrawMusic(bmp, new Pulse(0.8f, 0.85f, 0.5f, MathF.Exp(-(float)since / 0.16f), 3, bands, since), 1);
                    using var small = new Bitmap(bmp, 1280, 720);
                    small.Save(Path.Combine(args[1], $"{theme}-{name}.png"), ImageFormat.Png);
                }
            }
            return 0;
        }
        if (args.Contains("trace"))
        {
            foreach (double bpm in new[] { 174.0, 120 })
            {
                var (s, kicks) = Song(48000, bpm, 12, 0.6f);
                var lines = new List<string>(); Beat.Trace = lines.Add;
                var f = Found(new Beat(48000), s);
                Beat.Trace = null;
                Console.WriteLine($"--- {bpm}: beats at " + string.Join(" ", f.Select(x => x.ToString("0.00"))));
                Console.WriteLine("missed kicks after 6 s: " + string.Join(" ", kicks.Where(k => k > 6 && !f.Any(x => Math.Abs(x - k) < 0.07)).Select(k => k.ToString("0.00"))));
                foreach (var l in lines.Where((_, i) => i % 2 == 0).Take(22)) Console.WriteLine(l);
            }
            return 0;
        }
        if (args.Contains("tunelive"))
        {
            var heard = new List<float>(); int heardRate = 48000;
            using (var ear = new Listener()) { ear.Tap = (m, n, r) => { lock (heard) { heard.AddRange(m.AsSpan(0, n).ToArray()); heardRate = r; } }; ear.Wanted = true; Thread.Sleep(30000); }
            float[] all; lock (heard) all = heard.ToArray();
            Console.WriteLine($"heard {all.Length / (double)heardRate:0.0} s at {heardRate} Hz, loudest sample {all.Select(Math.Abs).DefaultIfEmpty().Max():0.00}");
            foreach (var (hz, sure) in new[] { (160f, 1.6f), (220f, 1.3f), (220f, 1.6f), (220f, 2f) })
            {
                (Beat.LowHz, Beat.Sure) = (hz, sure);
                var b = new Beat(heardRate);
                var tempos = new List<double>();
                int piece = heardRate / 100;
                var f = new List<double>(); int seen = 0;
                for (int i = 0; i < all.Length; i += piece)
                {
                    b.Add(all.AsSpan(i, Math.Min(piece, all.Length - i)));
                    var p = b.Now(); if (p.Beats != seen) { seen = p.Beats; f.Add(b.Clock - p.SinceBeat); }
                    if (i % (heardRate * 2) < piece) tempos.Add(Math.Round(b.Tempo.Bpm));
                }
                f = f.Where(x => x > 6).ToList();
                Console.WriteLine($"{hz,4} Hz sure {sure}: {f.Count} beats after 6 s, tempo every 2 s: {string.Join(" ", tempos)}, clear {b.Tempo.Sure:0.00}, rise {b.Tempo.Rise:0.00}");
            }
            return 0;
        }

        // ---- the FFT itself: a tone lands in its bin
        var re = new float[1024]; var im = new float[1024];
        for (int i = 0; i < 1024; i++) re[i] = MathF.Sin(MathF.Tau * 64 * i / 1024);
        Beat.Fft(re, im);
        int top = Enumerable.Range(1, 511).OrderByDescending(i => re[i] * re[i] + im[i] * im[i]).First();
        Is(top == 64, $"a tone of 64 cycles is in bin 64 (found {top})");

        // ---- beats in songs
        Check("120 a minute, 48 kHz", 48000, 120, 0.8f);
        Check("120 a minute, very quiet", 48000, 120, 0.02f);
        Check("96 a minute, 44.1 kHz", 44100, 96, 0.5f);
        Check("140 a minute with swing, 96 kHz", 96000, 140, 0.7f, swing: true);
        Check("174 a minute (drum and bass)", 48000, 174, 0.6f);
        Check("128 a minute over a loud bass line", 48000, 128, 0.6f, bassline: true, share: 0.9, stray: 0.08);

        // ---- no beats without one
        {
            var rnd = new Random(3);
            var noise = Enumerable.Range(0, 48000 * 15).Select(_ => (float)(rnd.NextDouble() * 2 - 1) * 0.3f).ToArray();
            int n = Found(new Beat(48000), noise).Count(t => t > 2);
            Console.WriteLine($"steady noise: {n} beats in 13 s");
            Is(n <= 6, $"steady noise gives hardly any beats ({n} in 13 s)");
            var tone = Enumerable.Range(0, 48000 * 10).Select(i => 0.5f * MathF.Sin(MathF.Tau * 80 * i / 48000f)).ToArray();
            var toneBeats = Found(new Beat(48000), tone).Where(t => t > 1).ToList();
            { var tbx = new Beat(48000); Found(tbx, tone); Console.WriteLine($"tone: biggest rise {tbx.Tempo.Rise:0.000}"); }
            { var tbx = new Beat(48000); Found(tbx, noise); Console.WriteLine($"noise: biggest rise {tbx.Tempo.Rise:0.000}"); }
            Is(toneBeats.Count == 0, "a steady low tone gives no beats: " + string.Join(" ", toneBeats.Take(8).Select(t => t.ToString("0.00"))));
            var b = new Beat(48000);
            Is(Found(b, new float[48000 * 5]).Count == 0 && b.Now().Level == 0 && b.Now().Quiet, "silence: no beats, no level");
        }

        // ---- after the music stops, it goes quiet soon
        {
            var b = new Beat(48000);
            Found(b, Song(48000, 120, 6, 0.8f).samples);
            Is(b.Now().Level > 0.2f, $"level while playing ({b.Now().Level:0.00})");
            b.Silence(1.0);
            var p = b.Now();
            Is(p.Level < 0.02f && p.Bands.All(v => v < 0.05f), $"level and bars fall within a second of silence ({p.Level:0.000})");
            Is(p.Kick < 0.01f && p.Quiet, "no kick left after a second");
            Is(b.Now(0.5).Kick < b.Now().Kick + 1e-6f, "the kick only fades while no samples come");
        }
        // ---- the kick is strongest right on the beat and gone before the next
        {
            var b = new Beat(48000);
            var (s, _) = Song(48000, 120, 8, 0.8f);
            float right = 0, late = 1;
            int piece = 480, seen = 0;
            for (int i = 0; i < s.Length; i += piece)
            {
                b.Add(s.AsSpan(i, Math.Min(piece, s.Length - i)));
                var p = b.Now();
                if (p.Beats != seen) { seen = p.Beats; right = Math.Max(right, p.Kick); }
                if (p.SinceBeat is > 0.45 and < 0.5) late = Math.Min(late, p.Kick);
            }
            Is(right > 0.7f, $"kick near 1 when a beat is found ({right:0.00})");
            Is(late < 0.1f, $"kick nearly gone half a beat later ({late:0.00})");
        }

        // ---- drawing
        var loud = new Pulse(0.9f, 0.9f, 0.6f, 1f, 5, Enumerable.Range(0, Beat.BandCount).Select(i => 1 - i / (float)Beat.BandCount).ToArray(), 0.15);
        var times = new List<(string, double)>();
        foreach (string theme in Theme.AccentNames)
            foreach (var size in new[] { new Size(2560, 1440), new Size(1920, 1080), new Size(1080, 1920) })
                foreach (bool game in new[] { false, true })
                {
                    string what = $"{theme} {size.Width}x{size.Height}{(game ? " game" : "")}";
                    var d = CockpitPreview.Social(CockpitPreview.Sample(game));
                    using var view = new CockpitView();
                    view.Setup(size, theme, game, null, d.Extra);
                    using var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                    view.Draw(bmp, d, true, true, 1);
                    using var before = (Bitmap)bmp.Clone();
                    Is(view.DrawMusic(bmp, loud, 1), $"{what}: loud music is drawn");
                    using var g = Graphics.FromHwnd(IntPtr.Zero);
                    var air = view.Air!;
                    var (changedOut, changedIn) = Compare(before, bmp, air, g);
                    Is(changedOut > 0, $"{what}: the room around the cards moves ({changedOut} pixels)");
                    Is(changedIn == 0, $"{what}: no pixel of a card or the header is touched ({changedIn})");
                    var sw = Stopwatch.StartNew();
                    for (int i = 0; i < 20; i++) view.DrawMusic(bmp, loud with { SinceBeat = i * 0.03, Kick = MathF.Exp(-i * 0.03f / 0.16f) }, 1);
                    times.Add((what, sw.Elapsed.TotalMilliseconds / 20));
                    Is(view.DrawMusic(bmp, Pulse.None, 1) && !view.MusicShown, $"{what}: drawn once more when it stops");
                    var (left, _) = Compare(before, bmp, air, g);
                    Is(left == 0, $"{what}: the room around the cards is as it was after the music ({left} pixels differ)");
                    Is(!view.DrawMusic(bmp, Pulse.None, 1), $"{what}: nothing drawn while nothing plays");
                    Is(!view.DrawMusic(bmp, loud, 0) , $"{what}: nothing drawn when it is off");
                }
        var slow = times.OrderByDescending(t => t.Item2).First();
        double avg = times.Average(t => t.Item2);
        Console.WriteLine($"drawing the music: {avg:0.0} ms on average, slowest {slow.Item1} {slow.Item2:0.0} ms");
        // GitHub's machines have no graphics card and run suites side by side: times are only shown there.
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true")
            Console.WriteLine($"time: {avg:0.0} ms on average, slowest {slow.Item1}: {slow.Item2:0.0} ms (not checked on GitHub)");
        else
        {
            Is(avg < 8, $"quick enough for 60 a second ({avg:0.0} ms on average)");
            Is(slow.Item2 < 16, $"the slowest under a frame at 60 a second ({slow.Item1}: {slow.Item2:0.0} ms)");
        }

        // ---- later flashes for Bluetooth: the music as it was a while ago
        {
            long f = System.Diagnostics.Stopwatch.Frequency, t0 = 1_000_000 * f / 1000;
            var past = new (long, Pulse)[160];
            int n = 0;
            for (int i = 0; i < 100; i++) past[n++ % past.Length] = (t0 + i * f / 100, Pulse.None with { Level = i / 100f, Beats = i, Kick = 1, SinceBeat = 0 });
            var p = Listener.Past(past, n, t0 + 99 * f / 100 - 250 * f / 1000)!.Value;
            Is(Math.Abs(p.Level - 0.74f) < 0.011f, $"250 ms back gives the step from then ({p.Level:0.00})");
            var q = Listener.Past(past, n, t0 + 505 * f / 1000)!.Value;
            Is(q.Beats == 50 && Math.Abs(q.SinceBeat - 0.005) < 0.001 && q.Kick < 1 && q.Kick > 0.95f, "between two steps, the kick fades on to the moment");
            Is(Listener.Past(past, n, t0 - f) == null, "before anything was heard: nothing");
            for (int i = 0; i < 300; i++) past[n++ % past.Length] = (t0 + (100 + i) * f / 100, Pulse.None);
            Is(Listener.Past(past, n, t0 + 390 * f / 100 - 500 * f / 1000) != null && Listener.Past(past, n, t0 + 390 * f / 100 - 1700 * f / 1000) == null, "the ring keeps a second and a half");
        }
        // ---- each output keeps its own delay
        {
            var c = new Config();
            Is(c.MusicDelayFor("Speakers (Realtek)", false) == 0 && c.MusicDelayFor("WH-1000XM5", true) == Config.BluetoothStart, "new outputs: none for wired, a start for Bluetooth");
            c.MusicDelay["WH-1000XM5"] = 240; c.MusicDelay["Speakers (Realtek)"] = 15;
            Is(c.MusicDelayFor("WH-1000XM5", true) == 240 && c.MusicDelayFor("Speakers (Realtek)", false) == 15 && c.MusicDelayFor("TV", true) == Config.BluetoothStart, "each keeps its own");
            var back = System.Text.Json.JsonSerializer.Deserialize<Config>(System.Text.Json.JsonSerializer.Serialize(c))!;
            back.MusicDelay[""] = 5; back.MusicDelay["Far"] = 9000;
            back.Upgrade();
            Is(back.MusicDelay["WH-1000XM5"] == 240 && back.MusicDelay["Far"] == 500 && !back.MusicDelay.ContainsKey(""), "saved, read back, kept within 0 to 500 ms");
        }
        // ---- measuring with a microphone: the shift between the clicks sent and heard
        {
            var wav = Sync.Wave(48000);
            Is(wav.Length == 44 + (48000 * 3 + 24000) * 2 && wav[0] == 'R' && wav[8] == 'W', "the clicks as a WAV file");
            float[] Env(double shiftMs, float noise, int seed, float loud = 1, bool echo = false, bool dropFirst = false)
            {
                var r = new Random(seed); var e = new float[4500];
                for (int i = 0; i < e.Length; i++) e[i] = (float)r.NextDouble() * noise;
                foreach (double c in Sync.Clicks.Skip(dropFirst ? 1 : 0))
                    for (int k = 0; k < 8; k++)
                    {
                        int at = (int)(250 + c * 1000 + shiftMs) + k;
                        e[at] += loud;
                        if (echo) e[at + 23] += loud * 0.6f;
                    }
                return e;
            }
            var sent = Env(0, 0, 1);
            foreach (var (ms, noise, level, echo, drop, name) in new[] { (0.0, 0.01f, 1f, false, false, "wired"), (187, 0.05f, 0.2f, false, false, "Bluetooth"), (243, 0.1f, 0.3f, true, true, "Bluetooth, room echo, first click lost as the device wakes"), (612, 0.05f, 0.5f, false, false, "a slow TV") })
            {
                var (got, sure) = Sync.Align(sent, Env(ms, noise, 7, level, echo, drop));
                Is(sure && Math.Abs(got - ms) <= 2, $"{name}: {ms} ms measured as {got}, sure {sure}");
            }
            var (_, unsure) = Sync.Align(sent, Env(0, 0.3f, 9, 0));
            Is(!unsure, "nothing heard but noise: not sure");
        }

        DelayPage();

        if (args.Contains("live"))
        {
            var outs = Sync.Devices(false); var mics = Sync.Devices(true);
            Console.WriteLine("outputs: " + string.Join(", ", outs.Select(d => d.Name + (d.Bluetooth ? " (Bluetooth)" : ""))));
            Console.WriteLine("microphones: " + string.Join(", ", mics.Select(d => d.Name + (d.Bluetooth ? " (Bluetooth)" : ""))));
            Is(outs.Count > 0 && outs[0].Name == Listener.Output().Name, "live: the output in use is listed first");
            using var ear = new Listener { Wanted = true };
            float most = 0; int beats = 0;
            for (int i = 0; i < 80; i++) { Thread.Sleep(50); var p = ear.Now(); most = Math.Max(most, p.Level); beats = p.Beats; }
            Console.WriteLine($"live: loudest {most:0.00}, {beats} beats in 4 s, output {ear.Device.Name} (Bluetooth: {ear.Device.Bluetooth}), trouble: {(ear.Trouble.Length > 0 ? ear.Trouble : "none")}");
            Is(ear.Device.Name.Length > 0 && ear.Device == Listener.Output(), "the output is named, the same both ways");
            Is(ear.Trouble.Length == 0, "the speakers can be listened to: " + ear.Trouble);
        }

        Console.WriteLine($"{ok} passed, {bad} failed");
        return bad == 0 ? 0 : 1;
    }

    /// <summary>Pixels that differ outside and inside the region.</summary>
    static unsafe (int outside, int inside) Compare(Bitmap a, Bitmap b, Region air, Graphics g)
    {
        var r = new Rectangle(0, 0, a.Width, a.Height);
        var da = a.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        var db = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        var mask = new bool[a.Width * a.Height];
        foreach (var s in air.GetRegionScans(new System.Drawing.Drawing2D.Matrix()))
            for (int y = Math.Max(0, (int)s.Top); y < Math.Min(a.Height, (int)s.Bottom); y++)
                for (int x = Math.Max(0, (int)s.Left); x < Math.Min(a.Width, (int)s.Right); x++) mask[y * a.Width + x] = true;
        int outside = 0, inside = 0;
        for (int y = 0; y < a.Height; y++)
        {
            uint* pa = (uint*)((byte*)da.Scan0 + y * da.Stride), pb = (uint*)((byte*)db.Scan0 + y * db.Stride);
            for (int x = 0; x < a.Width; x++)
                if (pa[x] != pb[x]) { if (mask[y * a.Width + x]) outside++; else inside++; }
        }
        a.UnlockBits(da); b.UnlockBits(db);
        return (outside, inside);
    }
}
