using System.Diagnostics;
using System.Drawing.Imaging;

namespace NotchHUD;

/// <summary>Pictures of the Cockpit in every theme, with made-up readings. Part of <c>--preview</c>.</summary>
static class CockpitPreview
{
    public static CockpitData Sample(bool game)
    {
        var rnd = new Random(5);
        List<float> Walk(float from, float lo, float hi, float step, int n = 300)
        {
            var v = new List<float>();
            for (int i = 0; i < n; i++) v.Add(from = Math.Clamp(from + (float)(rnd.NextDouble() - 0.5) * step, lo, hi));
            return v;
        }
        var now = new DateTime(2026, 12, 26, 21, 47, 12);
        var d = new CockpitData
        {
            Now = now, InGame = game, Hz = 165, UptimeMin = 5 * 60 + 12, Music = "Sample Artist: Night Drive",
            CpuName = "AMD Ryzen 7 9800X3D", GpuName = "AMD Radeon RX 570 Series", CpuLoad = game ? 46 : 4, CpuTemp = game ? 68 : 44, CpuClock = 5210, CpuPower = game ? 88 : 31, CpuTop = game ? 91 : 12,
            GpuLoad = game ? 97 : 6, GpuTemp = game ? 77 : 41, GpuClock = 1244, GpuPower = game ? 118 : 24, GpuHotSpot = game ? 86 : 46, GpuFan = game ? 1840 : 0,
            VramUsed = game ? 3680 : 900, VramTotal = 4096, RamUsed = game ? 17.4f : 11.2f, RamTotal = 31.1f,
            CpuLoads = Walk(40, game ? 25 : 2, game ? 70 : 16, 9), GpuLoads = Walk(95, game ? 80 : 1, game ? 99 : 22, 6), CpuTemps = Walk(66, game ? 58 : 41, game ? 74 : 50, 2), GpuTemps = Walk(75, game ? 66 : 39, game ? 79 : 47, 1.5f),
            Pings = Walk(22, 16, 58, 9), Ping = 24, PingJitter = 3, PingLoss = 0, RouterPing = 1, Down = 14.2f, Up = 1.8f,
            Threads = Enumerable.Range(0, 16).Select(i => game ? i == 3 ? 97f : 18 + (float)rnd.NextDouble() * 52 : 2 + (float)rnd.NextDouble() * 12).ToArray(),
            Parts = new() { ("Samsung SSD 990 PRO temperature", "47°C", 0), ("Samsung SSD 990 PRO life left", "96%", 0), ("Seagate 2 TB temperature", "52°C", 1), ("CPU fan", "1320 RPM", 0), ("Case fan 1", "880 RPM", 0) },
            Programs = new() { new("browser", 6.4f, 2210), new("Discord", 2.1f, 640), new("Spotify", 1.2f, 410), new("obs64", 0.9f, 380), new("steamwebhelper", 0.6f, 720), new("explorer", 0.3f, 210), new("NotchHUD", 0.3f, 120), new("SearchIndexer", 0.1f, 95), new("audiodg", 0.1f, 40) },
            Sessions = new()
            {
                new("Sample Racer", now.AddHours(-20), 5400, 81, 58), new("Block Builder", now.AddDays(-2), 9100, 164, 88), new("Sample Racer", now.AddDays(-3), 3300, 74, 49),
                new("Arena", now.AddDays(-5), 2650, 196, 121), new("Space Trader", now.AddDays(-9), 7700, 96, 62), new("Sample Racer", now.AddDays(-12), 4000, 70, 41), new("Arena", now.AddDays(-13), 1800, 188, 110),
            },
        };
        if (!game)
        {
            d.Events = new() { "0:41  Loading screen ended · 38 s, left out of the stats", "12:09  Stutter · reading from the disk", "44:30  GPU running hot · 91° · check fans and airflow" };
            d.Insights = new() { ("Seagate 2 TB temperature: 62°C. Add airflow over the drive or a heatsink.", 1), ("No game running. Statistics start on their own when one does.", 0) };
            d.Games = new() { new("Sample Racer", "4 settings to change. 80 FPS, short of the goal of 90. The graphics card is the limit", 1), new("Arena", "Runs at 196 FPS, which meets the goal of 144", 0), new("Block Builder", "Runs at 165 FPS, far above the goal of 90. Settings can go up if you want a better picture", 0), new("Space Trader", "For 90 FPS start with medium settings", 0), new("Night Hunt", "For 60 FPS start with the lowest settings", 2) };
            return d;
        }
        d.Game = "Sample Racer"; d.PlayedSec = 2542; d.Limit = Advisor.GpuBound; d.Score = 82; d.Fps = 84; d.Avg = 81; d.Low1 = 58; d.Low01 = 41; d.Median = 11.9f; d.Jitter = 0.07f; d.Stutters = 1; d.UsualLo = 70; d.UsualHi = 88;
        d.Frames = Enumerable.Range(0, 600).Select(i => 11.9f + (float)(rnd.NextDouble() - 0.5) * 2.4f + (i % 170 == 60 ? 17 : 0) + (i % 263 == 9 ? 11 : 0)).ToArray();
        d.FrameCount = 600;
        d.Timeline = Walk(82, 62, 96, 11, 150); d.TimelineSec = 20;
        d.Sessions = d.Sessions.Where(s => s.Game == "Sample Racer").ToList();
        d.Insights = new() { ("Stutters come 5.8 times as often while video memory is full. Lower the texture quality.", 1), ("The graphics card is the limit (97% load). Resolution scale and shadows win back the most FPS.", 0), ("Running 8% above your usual in this game (81 vs 75 FPS), which is still normal here.", 0) };
        d.Events = new() { "0:41  Loading screen ended · 38 s, left out of the stats", "4:12  Stutter · reading from the disk", "11:30  Cutscene ended · 74 s at 30 FPS, left out of the stats", "19:03  GPU running hot · 91° · check fans and airflow", "27:45  Stutter · 4 frame spikes in 10 s · browser is busy", "38:20  Video memory full · 3.8 / 4.0 GB · lower texture quality" };
        d.Advice = new GameAdvice
        {
            Game = d.Game, Goal = "Balanced", Target = 90, Level = 1, Measured = true, Known = true, Verdict = "80 FPS, short of the goal of 90. The graphics card is the limit", Basis = "Measured on this PC: 80 FPS on average in 5 sessions, graphics card 96% busy",
            Items = new()
            {
                new("Textures", "Very high", "High", -1, "Video memory was 96% full"), new("Grass", "Ultra", "Very high", -1, "Costs the most speed"), new("Reflections", "High", "Normal", -1, "Costs a fair amount of speed"), new("V-Sync", "On", "Off", 2, "Adds delay between mouse and picture"),
                new("Shadows", "Normal", "Normal", 0, ""), new("Post effects", "Normal", "Normal", 0, ""), new("Water", "High", "High", 0, ""), new("Texture filtering", "16x", "16x", 0, ""), new("Population density", "Full", "Full", 0, ""), new("Anti-aliasing", "TAA", "TAA", 0, ""), new("Particles", "High", "High", 0, ""),
            },
        };
        return d;
    }

    /// <summary>Music, voice chat and a stream on top.</summary>
    public static CockpitData Social(CockpitData d)
    {
        d.Extra = new() { "media", "voice", "stream" };
        d.Track = new Track("Night Drive", "Sample Artist", "Spotify", true, 254, 97, d.Now);
        d.Lyrics = Lyrics.Parse("[01:30.00]Streetlights counting down the miles\n[01:35.50]Radio low, the engine hums\n[01:41.20]We chase the morning, nowhere near");
        d.Cover = SampleCover();
        d.Voice = new VoiceRoom("TeamSpeak", "Friday games", new List<Speaker> { new("Ada", false, false, false, true), new("Bora", true, false, false, false), new("Cem", false, true, false, false), new("Deniz", true, false, false, false), new("Eda", false, false, true, false) }, "");
        d.Stream = new StreamState(true, true, 3725, true, 3600, 6012, 0.8f, 60, "samplechannel", 14, new List<ChatLine> { new("viewer_one", "that corner was close"), new("Mert", "nice lap!"), new("driftfan", "what settings do you play on?") }, "");
        return d;
    }

    /// <summary>A made-up cover: a sunset over a road, as a PNG like the ones players give.</summary>
    internal static byte[] SampleCover()
    {
        using var bmp = new Bitmap(300, 300);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var sky = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, 300, 300), Color.FromArgb(40, 20, 90), Color.FromArgb(240, 110, 80), 90f)) g.FillRectangle(sky, 0, 0, 300, 300);
            using (var sun = new SolidBrush(Color.FromArgb(255, 210, 90))) g.FillEllipse(sun, 90, 110, 120, 120);
            using (var ground = new SolidBrush(Color.FromArgb(25, 15, 40))) g.FillRectangle(ground, 0, 190, 300, 110);
            using var road = new SolidBrush(Color.FromArgb(70, 60, 90));
            g.FillPolygon(road, new[] { new Point(140, 190), new Point(160, 190), new Point(260, 300), new Point(40, 300) });
        }
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    /// <summary>
    /// The music card at moments around a change of line, top to bottom: once with lines only (a long one
    /// scrolls), once with timed words (they light up). For looking at how lyrics move.
    /// </summary>
    static void Frames(string dir)
    {
        const string corner = "cpu 0 0 3.4 4.4|mem 0 4.4 3.4 1.8|net 0 6.2 3.4 2.6|parts 0 8.8 3.4 1.6|hero 3.4 0 5.2 5.8|frames 3.4 5.8 5.2 2.6|timeline 3.4 8.4 5.2 1.6|programs 3.4 10 2.6 2|recent 6 10 2.6 2|gpu 8.6 0 3.4 4.4|settings 8.6 4.4 3.4 1.9|insight 8.6 8.2 3.4 2|events 8.6 10.2 3.4 1.8|media 0 10.4 3.4 1.6|voice 8.6 6.3 3.4 1.9";
        var kinds = new (string name, string lrc, string? plan, string theme)[]
        {
            ("lines", "[00:10.00]Short line before\n[00:14.00]A much longer line that cannot fit into the card at all, so it has to move along\n[00:22.00]And the next one", null, "Glass"),
            ("lines-short-card", "[00:10.00]Short line before\n[00:14.00]A much longer line that cannot fit into the card at all, so it has to move along\n[00:22.00]And the next one", corner, "Glass"),
            ("words", "[00:10.00]Short line before\n[00:14.00]<00:14.00>Every <00:14.60>word <00:15.20>has <00:15.70>a <00:16.00>time <00:16.80>of <00:17.10>its <00:17.50>own <00:18.40>here <00:19.30>\n[00:22.00]And the next one", null, "Glass"),
            ("words-cyberpunk", "[00:10.00]Short line before\n[00:14.00]<00:14.00>Every <00:14.60>word <00:15.20>has <00:15.70>a <00:16.00>time <00:16.80>of <00:17.10>its <00:17.50>own, <00:18.00>and <00:18.30>this <00:18.60>one <00:18.90>is <00:19.20>long <00:19.50>enough <00:19.90>to <00:20.10>move <00:20.60>\n[00:22.00]And the next one", corner, "Cyberpunk"),
        };
        float[] at = { 13.9f, 14.05f, 14.15f, 14.3f, 14.5f, 15.4f, 16.5f, 18f, 19.5f, 21.5f };
        foreach (var (name, lrc, plan, theme) in kinds)
        {
            // During a benchmark, so that the music card shows them and not the main card.
            var d = Social(Sample(true));
            d.Benching = true;
            d.Lyrics = Lyrics.Parse(lrc);
            using var view = new CockpitView();
            view.Setup(new Size(2560, 1440), theme, d.InGame, plan == null ? null : _ => plan, d.Extra);
            using var bmp = new Bitmap(2560, 1440, PixelFormat.Format32bppPArgb);
            var card = Rectangle.Ceiling(view.Boxes().First(b => b.id == "media").r);
            using var strip = new Bitmap(card.Width + 90, card.Height * at.Length, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(strip);
            g.Clear(Color.Black);
            using var label = new Font("Segoe UI", 15, GraphicsUnit.Pixel);
            for (int k = 0; k < at.Length; k++)
            {
                d.Track = d.Track with { Position = at[k], At = d.Now, Playing = true };
                view.Draw(bmp, d, all: true, slow: true, time: 0);
                g.DrawImage(bmp, new Rectangle(90, k * card.Height, card.Width, card.Height), card, GraphicsUnit.Pixel);
                g.DrawString($"{at[k]:0.00} s", label, Brushes.White, 6, k * card.Height + 8);
            }
            strip.Save(Path.Combine(dir, $"cockpit-lyrics-{name}.png"), ImageFormat.Png);
        }
        // Without a game the main card sings in place of the clock: one theme of every style.
        const string karaoke = "[00:10.00]Short line before\n[00:14.00]Welcome to the party where everybody dies at the end\n[00:22.00]<00:22.00>Every <00:22.50>word <00:23.00>timed\n[00:26.00]And the next one";
        float[] when = { 13.9f, 14.1f, 14.4f, 15.2f, 16.4f, 17.6f, 19.5f, 22.6f };
        foreach (string theme in new[] { "Cyberpunk", "Glass", "Matrix", "Synthwave", "Aurora", "Nord" })
        {
            var d = Social(Sample(false));
            d.Lyrics = Lyrics.Parse(karaoke);
            using var view = new CockpitView();
            view.Setup(new Size(2560, 1440), theme, false, null, d.Extra);
            using var bmp = new Bitmap(2560, 1440, PixelFormat.Format32bppPArgb);
            var card = Rectangle.Ceiling(view.Boxes().First(b => b.id == "hero").r);
            int cw = card.Width / 2, ch = card.Height / 2;
            using var strip = new Bitmap(cw * 2, ch * when.Length / 2, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(strip);
            g.Clear(Color.Black);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            using var label = new Font("Segoe UI", 15, GraphicsUnit.Pixel);
            for (int k = 0; k < when.Length; k++)
            {
                d.Track = d.Track with { Position = when[k], At = d.Now, Playing = true };
                view.Draw(bmp, d, all: true, slow: true, time: view.T.Animated ? 8.4f : 0);
                var to = new Rectangle(k % 2 * cw, k / 2 * ch, cw, ch);
                g.DrawImage(bmp, to, card, GraphicsUnit.Pixel);
                g.DrawString($"{when[k]:0.00} s", label, Brushes.White, to.X + 6, to.Y + 6);
            }
            strip.Save(Path.Combine(dir, $"cockpit-karaoke-{theme}.png"), ImageFormat.Png);
        }
        // The word sung now inflating, a picture every 0.2 s through one word timed to last 2 s, in two themes.
        foreach (string theme in new[] { "Glass", "Cyberpunk" })
        {
            var d = Social(Sample(false));
            d.Lyrics = Lyrics.Parse("[00:08.00]Short line before\n[00:10.00]<00:10.00>Big <00:10.40>inflating <00:12.40>balloons <00:14.00>\n[00:16.00]And the next one");
            using var view = new CockpitView();
            view.Setup(new Size(2560, 1440), theme, false, null, d.Extra);
            using var bmp = new Bitmap(2560, 1440, PixelFormat.Format32bppPArgb);
            var card = Rectangle.Ceiling(view.Boxes().First(b => b.id == "hero").r);
            var band = new Rectangle(card.X, card.Y + card.Height * 22 / 100, card.Width, card.Height * 42 / 100);
            float[] t = { 10.3f, 10.45f, 10.7f, 10.95f, 11.2f, 11.45f, 11.7f, 11.95f, 12.2f, 12.45f, 12.9f };
            using var strip = new Bitmap(band.Width / 2, band.Height / 2 * t.Length, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(strip);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            using var label = new Font("Segoe UI", 15, GraphicsUnit.Pixel);
            for (int k = 0; k < t.Length; k++)
            {
                d.Track = d.Track with { Position = t[k], At = d.Now, Playing = true };
                view.Moment = d.Now;
                view.Draw(bmp, d, all: true, slow: true, time: 0);
                g.DrawImage(bmp, new Rectangle(0, k * band.Height / 2, band.Width / 2, band.Height / 2), band, GraphicsUnit.Pixel);
                g.DrawString($"{t[k]:0.00} s", label, Brushes.White, 6, k * band.Height / 2 + 6);
            }
            strip.Save(Path.Combine(dir, $"cockpit-inflate-{theme}.png"), ImageFormat.Png);
        }
        // In a game they stay, the frame rate small above them: the main card of one theme of every style.
        {
            string[] themes = { "Cyberpunk", "Glass", "Matrix", "Synthwave", "Aurora", "Nord" };
            Bitmap? all = null;
            for (int k = 0; k < themes.Length; k++)
            {
                var d = Social(Sample(true));
                d.Lyrics = Lyrics.Parse(karaoke);
                d.Track = d.Track with { Position = 15.2f, At = d.Now, Playing = true };
                using var view = new CockpitView();
                view.Setup(new Size(2560, 1440), themes[k], true, null, d.Extra);
                using var bmp = new Bitmap(2560, 1440, PixelFormat.Format32bppPArgb);
                var card = Rectangle.Ceiling(view.Boxes().First(b => b.id == "hero").r);
                const int cw = 900, ch = 560;
                all ??= new Bitmap(cw * 2, ch * 3, PixelFormat.Format32bppArgb);
                view.Draw(bmp, d, all: true, slow: true, time: view.T.Animated ? 8.4f : 0);
                using var g = Graphics.FromImage(all);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                float fit = Math.Min((float)cw / card.Width, (float)ch / card.Height);
                g.DrawImage(bmp, new Rectangle(k % 2 * cw, k / 2 * ch, (int)(card.Width * fit), (int)(card.Height * fit)), card, GraphicsUnit.Pixel);
            }
            all!.Save(Path.Combine(dir, "cockpit-karaoke-game.png"), ImageFormat.Png);
            all.Dispose();
        }
    }

    public static Bitmap Shot(string theme, Size size, CockpitData d, string? plan = null)
    {
        using var view = new CockpitView();
        view.Setup(size, theme, d.InGame, plan == null ? null : _ => plan, d.Extra);
        var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        view.Draw(bmp, d, all: true, slow: true, time: view.T.Animated ? 8.4f : 0);
        return bmp;
    }

    public static void Render(string dir)
    {
        var games = Sample(true);
        var desk = Sample(false);
        foreach (string name in Theme.AccentNames)
        {
            using var a = Shot(name, new Size(2560, 1440), games);
            using var half = new Bitmap(a, 1280, 720);
            half.Save(Path.Combine(dir, $"cockpit-{name}.png"), ImageFormat.Png);
            using var b = Shot(name, new Size(1920, 1080), desk);
            using var small = new Bitmap(b, 1280, 720);
            small.Save(Path.Combine(dir, $"cockpit-{name}-desktop.png"), ImageFormat.Png);
        }
        foreach (string name in new[] { "Glass", "Cyberpunk", "Synthwave", "Matrix", "Aurora", "Nord" })
        {
            using var c = Shot(name, new Size(2560, 1440), Social(Sample(true)));
            using var half = new Bitmap(c, 1280, 720);
            half.Save(Path.Combine(dir, $"cockpit-{name}-social.png"), ImageFormat.Png);
        }
        using (var view = new CockpitView())
        {
            view.Setup(new Size(1920, 1080), "Ice", true);
            using var bmp = new Bitmap(1920, 1080, PixelFormat.Format32bppPArgb);
            view.Draw(bmp, games, all: true, slow: true, time: 8);
            using var editor = new CockpitEditor(view, "Sample Racer", false, () => { });
            using (var g = Graphics.FromImage(bmp)) editor.Draw(g);
            bmp.Save(Path.Combine(dir, "cockpit-arrange.png"), ImageFormat.Png);
        }
        using var tall = Shot("Nebula", new Size(1080, 1920), games);
        tall.Save(Path.Combine(dir, "cockpit-upright.png"), ImageFormat.Png);
        using var little = Shot("Cyberpunk", new Size(1280, 720), games);
        little.Save(Path.Combine(dir, "cockpit-small.png"), ImageFormat.Png);
        Frames(dir);
        // A short music card in a corner: the lyrics still show.
        const string corner = "cpu 0 0 3.4 4.4|mem 0 4.4 3.4 1.8|net 0 6.2 3.4 2.6|parts 0 8.8 3.4 1.6|hero 3.4 0 5.2 5.8|frames 3.4 5.8 5.2 2.6|timeline 3.4 8.4 5.2 1.6|programs 3.4 10 2.6 2|recent 6 10 2.6 2|gpu 8.6 0 3.4 4.4|settings 8.6 4.4 3.4 1.9|insight 8.6 8.2 3.4 2|events 8.6 10.2 3.4 1.8|media 0 10.4 3.4 1.6|voice 8.6 6.3 3.4 1.9";
        foreach (var (name, size) in new[] { ("Glass", new Size(2560, 1440)), ("Matrix", new Size(1920, 1080)) })
        {
            using var shortCard = Shot(name, size, Social(Sample(false)), corner);
            shortCard.Save(Path.Combine(dir, $"cockpit-{name}-short-media.png"), ImageFormat.Png);
        }
    }

    /// <summary>How long drawing takes: once in full, then with numbers changing as in a game.</summary>
    public static string Measure(string theme, Size size)
    {
        using var view = new CockpitView();
        var t = Stopwatch.StartNew();
        view.Setup(size, theme, true);
        double setup = t.Elapsed.TotalMilliseconds;
        using var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        var d = Sample(true);
        view.Draw(bmp, d, true, true, 1);
        t.Restart();
        view.Draw(bmp, d, true, true, 2);
        double full = t.Elapsed.TotalMilliseconds;
        t.Restart();
        var rnd = new Random(1);
        for (int i = 1; i <= 40; i++) // ten seconds of play
        {
            d.Fps = 80 + rnd.Next(12);
            d.Frames[rnd.Next(600)] += 0.5f;
            if (i % 4 == 0) { d.PlayedSec++; d.CpuLoad = rnd.Next(100); d.GpuLoad = 90 + rnd.Next(9); d.CpuTemp = 60 + rnd.Next(9); d.RamUsed = 17 + rnd.Next(9) / 10f; d.VramUsed += 60; d.Ping = 20 + rnd.Next(9); d.Threads[2] = rnd.Next(100); }
            view.Draw(bmp, d, false, i % 4 == 0, 2 + i / 4f);
        }
        return $"{theme,-10} setup {setup,5:0} ms, full {full,4:0} ms, playing {t.Elapsed.TotalMilliseconds / 10,5:0.0} ms per second";
    }
}
