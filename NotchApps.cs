using System.Diagnostics;

namespace NotchHUD;

/// <summary>What the notch does for known apps such as Blender and OBS Studio: recognises them, shows their readings, keeps what they did.</summary>
sealed partial class NotchWindow
{
    AppWatch? _app;
    bool _inApp;       // a known app is in front
    float _appFps;
    readonly Dictionary<int, AppInfo?> _appOf = new();
    (string title, string text)? _appNews;

    static bool Everyday(AppInfo a) => a.Kind is "browser" or "player" or "call";

    /// <summary>The known app behind a process, or null. Null too while apps are not to be recognised.</summary>
    AppInfo? AppOf(int pid)
    {
        if (!_config.Apps) return null;
        if (!_appOf.TryGetValue(pid, out var a))
        {
            if (_appOf.Count > 256) _appOf.Clear();
            string name = "";
            try { using var p = Process.GetProcessById(pid); name = p.ProcessName; } catch { }
            _appOf[pid] = a = GameList.Current.AppOf(name);
        }
        return a != null && (_config.AppBrowsers || !Everyday(a)) ? a : null;
    }

    /// <summary>The app closed, or something else started: keep what it did, and say what was found once there is a quiet moment.</summary>
    void EndApp(GameSession s)
    {
        var w = _app;
        _app = null;
        _inApp = false;
        if (w == null) return;
        var rec = w.Record();
        var obs = w.Obs;
        w.Dispose();
        if (rec.Seconds < 60) return;
        ThreadPool.QueueUserWorkItem(_ => AppHistory.Add(rec));
        Log.Write($"app session end: {rec.Name} {rec.Seconds}s gpu={rec.Gpu:0} enc={rec.Enc:0} dec={rec.Dec:0} cpu={rec.Cpu:0} fps={rec.Fps:0} vram={rec.VramPeakMB:0} found={string.Join(",", rec.Found.Select(f => f.Key + ":" + f.Value))}");
        if (_config.Summary && Apps.Findings(s.App!, new[] { rec }, obs).FirstOrDefault() is { } first)
            _appNews = (s.Name, first.Text + " · Games and settings says what helps");
    }

    /// <summary>Called once a second: a finding waits until no game is in front and nothing else is showing.</summary>
    void TellApp()
    {
        if (_appNews is not { } news || _inGame || _alert != null || _panel || !_config.Alerts) return;
        _appNews = null;
        ShowAlert(new Alert("app", news.title, news.text, Theme.Warn), 9000);
    }

    /// <summary>The notch while a known app is in front: its name and kind, then what matters for that kind.</summary>
    void AddApp(List<Item> row, GameSession s, bool wide)
    {
        var a = s.App!;
        var w = _app;
        var m = _sensors;
        Color accent = Theme.Current.Accent;
        if (s.Icon != null) row.Add(new Item { Kind = K.Icon, Img = s.Icon });
        row.Add(new Item { Kind = K.Title, A = Clip(s.Name, 24), Color = Theme.Ink });
        row.Add(new Item { Kind = K.Chip, A = Apps.KindChip(a.Kind), Color = accent });
        if (w == null) return;
        row.Add(new Item { Kind = K.Sep });
        foreach (string id in a.Show)
            switch (id)
            {
                case "fps":
                    if (_appFps > 0) row.Add(new Item { Kind = K.Pair, A = "FPS", B = Num(_appFps), Color = Theme.Ink });
                    break;
                case "gpu":
                    row.Add(new Item { Kind = K.Meter, A = "GPU", B = Pct(w.Gpu), V = w.Gpu, Color = Level(w.Gpu, accent) });
                    break;
                case "cpu":
                    row.Add(new Item { Kind = K.Meter, A = "CPU", B = Pct(w.Cpu), V = w.Cpu, Color = Level(w.Cpu, accent) });
                    break;
                case "enc":
                    row.Add(new Item { Kind = K.Meter, A = "ENC", B = Pct(w.Enc), V = w.Enc, Color = Level(w.Enc, accent) });
                    break;
                case "dec":
                    row.Add(new Item { Kind = K.Meter, A = "DEC", B = Pct(w.Dec), V = w.Dec, Color = Level(w.Dec, accent) });
                    break;
                case "vram":
                {
                    // The app's own share, measured against the whole card.
                    float pct = m.VramTotalMB > 0 && !float.IsNaN(w.VramMB) ? w.VramMB / m.VramTotalMB * 100 : float.NaN;
                    row.Add(new Item { Kind = K.Meter, A = "VRAM", B = float.IsNaN(w.VramMB) ? "–" : $"{w.VramMB / 1024:0.0}G", V = pct, Color = Level(m.VramPct, accent) });
                    break;
                }
                case "ram":
                {
                    float pct = m.RamTotalGB > 0 && !float.IsNaN(w.RamMB) ? w.RamMB / (m.RamTotalGB * 1024) * 100 : float.NaN;
                    row.Add(new Item { Kind = K.Meter, A = "RAM", B = float.IsNaN(w.RamMB) ? "–" : $"{w.RamMB / 1024:0.0}G", V = pct, Color = Level(m.RamPct, accent) });
                    break;
                }
            }
        if (w.NowFound is { Length: > 0 } found)
            row.Add(new Item { Kind = K.Chip, A = Apps.Explain(found, 0, a, w.Obs).Chip, Color = Theme.Warn });
        else if (wide && (m.CpuThrottle.Length > 0 || m.GpuThrottle.Length > 0))
            row.Add(new Item { Kind = K.Chip, A = m.CpuThrottle.Length > 0 ? "CPU THROTTLING" : "GPU THROTTLING", Color = Theme.Hot });
    }
}
