using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;

namespace NotchHUD;

/// <summary>One program in the "busiest programs" list.</summary>
sealed record Busy(string Name, float Cpu, float RamMB);

/// <summary>One line about a game: its last numbers and what the advice says.</summary>
sealed record GameLine(string Name, string Text, int Level);

/// <summary>A row of the session list.</summary>
sealed record Played(string Game, DateTime Start, int Seconds, float Avg, float Low1);

/// <summary>Everything the Cockpit shows, gathered once so that drawing never waits for anything.</summary>
sealed class CockpitData
{
    public DateTime Now;
    public bool InGame, Benching;
    public string Game = "", Phase = "", Limit = "", Error = "";
    public Bitmap? Icon;
    public int PlayedSec;

    public float Fps, Avg, Low1, Low01, Median, Jitter;
    public float AppFps = float.NaN;
    public bool Inflate = true;      // how the word sung now moves, for the phone // a known app's own frame rate, while it is in front and draws
    public int Stutters, Score = -1;
    public float UsualLo, UsualHi;
    public float[] Frames = Array.Empty<float>();
    public int FrameCount;
    public List<float> Timeline = new();
    public int TimelineSec = 10;

    public string CpuName = "", GpuName = "", CpuThrottle = "", GpuThrottle = "";
    public float CpuLoad = float.NaN, CpuTemp = float.NaN, CpuClock = float.NaN, CpuPower = float.NaN, CpuTop = float.NaN;
    public float GpuLoad = float.NaN, GpuTemp = float.NaN, GpuClock = float.NaN, GpuPower = float.NaN, GpuHotSpot = float.NaN, GpuFan = float.NaN;
    public float VramUsed = float.NaN, VramTotal = float.NaN, RamUsed, RamTotal;
    public float[] Threads = Array.Empty<float>();
    public float CpuWarn = 75, CpuHot = 88, GpuWarn = 75, GpuHot = 85, PingWarn = 60, PingHot = 120;

    // One value a second, oldest first.
    public List<float> CpuLoads = new(), GpuLoads = new(), CpuTemps = new(), GpuTemps = new(), Pings = new();

    public float Ping = float.NaN, PingJitter = float.NaN, PingLoss, RouterPing = float.NaN, Down = float.NaN, Up = float.NaN;
    public List<(string Name, string Value, int Level)> Parts = new();   // drives, fans, battery
    public List<Busy> Programs = new();
    public List<(string Text, int Level)> Insights = new();
    public List<string> Events = new();                                  // "m:ss  what", oldest first
    public GameAdvice? Advice;
    public List<GameLine> Games = new();
    public List<Played> Sessions = new();
    public string Music = "";
    public Track Track = Track.None;
    /// <summary>Timed lyrics of <see cref="Track"/>, when they are switched on and found.</summary>
    public Lyrics? Lyrics;
    public byte[]? Cover;              // the picture of what plays, as the player gave it
    public VoiceRoom Voice = VoiceRoom.None;
    public StreamState Stream = StreamState.None;
    public List<string> Extra = new();                                   // cards that are switched on and have a place of their own
    public Alert? Alert;
    public int UptimeMin;
    public float Hz;
}

/// <summary>How the Cockpit is built up. Every theme uses one of these, with its own backdrop, colours and parts.</summary>
enum Look
{
    Glass,     // panes of glass side by side
    Terminal,  // a text console split into panes
    Hud,       // the number in the middle of a visor, instruments left and right
    Cluster,   // three dials, like behind a steering wheel
    Orbit,     // rings around the number
    Editorial, // a printed page: large type, thin rules, no boxes
}

/// <summary>
/// Draws the Cockpit. What never changes (backdrop, frames, titles) is drawn once per size and theme;
/// after that only cards whose content changed are drawn again, so it costs little next to a game.
/// </summary>
sealed partial class CockpitView : IDisposable
{
    sealed class Card
    {
        public string Id = "";
        public RectangleF Outer, In;
        public int Sign;
    }

    public ThemeSpec T { get; private set; } = Theme.Get("Ice");
    public Look Style { get; private set; }
    public Size Size { get; private set; }
    public bool Ready => _still != null;

    float _s = 1;
    Bitmap? _still;
    readonly List<Card> _cards = new();
    readonly Dictionary<(string, int, FontStyle), Font> _fonts = new();
    readonly StringFormat _line, _wrap;
    Graphics _g = null!;
    int _headSign;

    public Rectangle CloseBox { get; private set; }

    public CockpitView()
    {
        _line = (StringFormat)StringFormat.GenericTypographic.Clone();
        _line.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
        _wrap = (StringFormat)StringFormat.GenericTypographic.Clone();
        _wrap.Trimming = StringTrimming.EllipsisWord;
        _wrap.FormatFlags |= StringFormatFlags.LineLimit;
    }

    public static Look LookOf(string theme) => theme switch
    {
        "Matrix" or "Phosphor" => Look.Terminal,
        "Cyberpunk" or "Tactical" or "Stealth" => Look.Hud,
        "Amber" or "Inferno" or "Synthwave" => Look.Cluster,
        "Aurora" or "Nebula" or "Holo" or "Ice" => Look.Orbit,
        "Luxe" or "Daylight" or "Nord" or "White" => Look.Editorial,
        _ => Look.Glass, // Mint, Violet, Rose, Glass, Dracula
    };

    // ------------------------------------------------------------ layout

    // Card, column, row, width, height on a grid of 12 columns.
    const string GlassPlan = "hero 0 0 4 4|frames 4 0 5 4|settings 9 0 3 7.6|cpu 0 4 3 4|gpu 3 4 3 4|mem 6 4 3 1.6|net 6 5.6 3 2.4|timeline 0 8 4 2|recent 0 10 4 2|insight 4 8 3 2.1|events 4 10.1 3 1.9|programs 7 8 2 4|parts 9 7.6 3 4.4";
    const string TerminalPlan = "hero 0 0 4 4|cpu 0 4 4 4|mem 0 8 4 1.7|net 0 9.7 4 2.3|frames 4 0 5 2.8|timeline 4 2.8 5 2|gpu 4 4.8 5 3|programs 4 7.8 2.6 4.2|parts 6.6 7.8 2.4 4.2|settings 9 0 3 5.4|events 9 5.4 3 2.4|insight 9 7.8 3 2.4|recent 9 10.2 3 1.8";
    const string HudPlan = "cpu 0 0 3.4 4.4|mem 0 4.4 3.4 1.8|net 0 6.2 3.4 2.6|parts 0 8.8 3.4 3.2|hero 3.4 0 5.2 5.8|frames 3.4 5.8 5.2 2.6|timeline 3.4 8.4 5.2 1.6|programs 3.4 10 2.6 2|recent 6 10 2.6 2|gpu 8.6 0 3.4 4.4|settings 8.6 4.4 3.4 3.8|insight 8.6 8.2 3.4 2|events 8.6 10.2 3.4 1.8";
    const string ClusterPlan = "gpu 0 0 3.5 5.6|hero 3.5 0 5 6.4|cpu 8.5 0 3.5 5.6|mem 0 5.6 3.5 1.7|net 0 7.3 3.5 2.3|parts 0 9.6 3.5 2.4|frames 3.5 6.4 5 2.3|timeline 3.5 8.7 5 1.4|programs 3.5 10.1 2.5 1.9|recent 6 10.1 2.5 1.9|settings 8.5 5.6 3.5 3.4|insight 8.5 9 3.5 1.6|events 8.5 10.6 3.5 1.4";
    const string OrbitPlan = "hero 0 0 4.8 7.4|timeline 0 7.4 4.8 1.9|recent 0 9.3 4.8 2.7|frames 4.8 0 7.2 2.6|gpu 4.8 2.6 3.6 3.2|cpu 8.4 2.6 3.6 3.2|mem 4.8 5.8 2.5 1.9|net 7.3 5.8 2.5 1.9|parts 9.8 5.8 2.2 1.9|settings 4.8 7.7 2.8 4.3|insight 7.6 7.7 2.4 2.2|events 7.6 9.9 2.4 2.1|programs 10 7.7 2 4.3";
    const string EditorialPlan = "hero 0 0 6.6 4.6|frames 0 4.6 6.6 2.6|timeline 0 7.2 6.6 1.7|cpu 0 8.9 2.2 3.1|gpu 2.2 8.9 2.2 3.1|mem 4.4 8.9 2.2 3.1|settings 6.6 0 2.9 6|insight 6.6 6 2.9 3|events 6.6 9 2.9 3|net 9.5 0 2.5 2.4|recent 9.5 2.4 2.5 3.2|programs 9.5 5.6 2.5 3.4|parts 9.5 9 2.5 3";
    const string SmallPlan = "hero 0 0 4.4 6|frames 4.4 0 7.6 2.6|cpu 4.4 2.6 3.8 3.4|gpu 8.2 2.6 3.8 3.4|mem 0 6 3.2 2.4|net 0 8.4 3.2 3.6|settings 3.2 6 4.6 6|insight 7.8 6 4.2 3.2|timeline 7.8 9.2 4.2 2.8";
    const string TallPlan = "hero 0 0 12 6|frames 0 6 12 3|cpu 0 9 6 3.6|gpu 6 9 6 3.6|mem 0 12.6 6 1.8|net 6 12.6 6 2.4|settings 0 14.4 6 5.6|insight 6 15 6 3|timeline 6 18 6 2|recent 0 20 6 3|programs 6 20 6 3|parts 0 23 6 3|events 6 23 6 3";

    bool _game = true;

    /// <param name="game">Whether a game runs: some cards show something else without one.</param>
    /// <param name="own">The player's own arrangement for a shape of screen, or null.</param>
    /// <param name="extra">Cards that are not in the standard arrangement but have something to show.</param>
    public void Setup(Size size, string theme, bool game, Func<string, string?>? own = null, IEnumerable<string>? extra = null)
    {
        _game = game;
        _sheet = null;
        T = Theme.Get(theme);
        Style = LookOf(T.Name);
        Size = size;
        foreach (var f in _fonts.Values) f.Dispose();
        _fonts.Clear();
        _cards.Clear();
        _spots.Clear();
        _headSign = 0;

        bool tall = size.Height > size.Width * 1.1f;
        bool small = !tall && Math.Min(size.Width / 2560f, size.Height / 1440f) < 0.62f;
        Kind = tall ? "tall" : small ? "small" : "wide";
        string plan = tall ? TallPlan : small ? SmallPlan : Style switch
        {
            Look.Terminal => TerminalPlan, Look.Hud => HudPlan, Look.Cluster => ClusterPlan,
            Look.Orbit => OrbitPlan, Look.Editorial => EditorialPlan, _ => GlassPlan,
        };
        _s = tall ? Math.Min(size.Width / 1440f, size.Height / 2560f) : small ? Math.Min(size.Width / 1700f, size.Height / 956f) : Math.Min(size.Width / 2560f, size.Height / 1440f);
        _s = Math.Max(_s, 0.45f);

        float rows = tall ? 26 : 12;
        Plan = CockpitPlan.Read(own?.Invoke(Kind), rows) ?? new CockpitPlan(plan, rows);
        if (own?.Invoke(Kind) is not { Length: > 0 }) foreach (string id in extra ?? Array.Empty<string>()) Plan.Add(id);
        float edge = Style switch { Look.Terminal => U(14), Look.Editorial => U(56), _ => U(26) }, gap = Style switch { Look.Terminal => U(10), Look.Editorial => U(40), _ => U(16) };
        (_edge, _gap) = (edge, gap);
        _field = new RectangleF(edge, HeadHeight, size.Width - 2 * edge + gap, size.Height - HeadHeight - edge * (Style == Look.Editorial ? 0.6f : 1) + gap);
        foreach (var cell in Plan.Cells)
        {
            var card = new Card { Id = cell.Id, Outer = Place(cell) };
            card.In = Inside(card);
            _cards.Add(card);
        }
        float box = U(34);
        CloseBox = Rectangle.Round(new RectangleF(size.Width - edge - box, (HeadHeight - box) / 2, box, box));
        EditBox = Rectangle.Round(new RectangleF(size.Width - edge - 2 * box - U(8), (HeadHeight - box) / 2, box, box));

        _still?.Dispose();
        _still = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(_still);
        Prepare(g);
        Backdrop();
        foreach (var c in _cards) Frame(c);
        HeadStill();
        SetupMusic();
    }

    float _edge, _gap;
    RectangleF _field;
    public CockpitPlan Plan { get; private set; } = new("", 12);
    public string Kind { get; private set; } = "wide";
    public Rectangle EditBox { get; private set; }
    public float Top => HeadHeight;

    /// <summary>Where a card of the arrangement is on the screen. Whole pixels, so hairlines stay sharp and neighbours line up.</summary>
    public RectangleF Place(Cell c)
    {
        float w = _field.Width / 12, h = _field.Height / Plan.Rows;
        return RectangleF.FromLTRB(MathF.Round(_field.X + c.X * w), MathF.Round(_field.Y + c.Y * h), MathF.Round(_field.X + c.R * w - _gap), MathF.Round(_field.Y + c.B * h - _gap));
    }

    public PointF ToGrid(PointF p) => new((p.X - _field.X + _gap / 2) / (_field.Width / 12), (p.Y - _field.Y + _gap / 2) / (_field.Height / Plan.Rows));

    float HeadHeight => U(Style == Look.Editorial ? 92 : 76);
    float U(float v) => v * _s;

    RectangleF Inside(Card c)
    {
        var r = c.Outer;
        bool bare = c.Id == "hero" && Style is Look.Hud or Look.Cluster or Look.Orbit;
        if (c.Id == "hero") return RectangleF.Inflate(r, bare ? 0 : -U(20), bare ? 0 : -U(Style == Look.Terminal ? 26 : 16));
        if (Style == Look.Cluster && c.Id is "cpu" or "gpu") return r;
        return Style switch
        {
            Look.Terminal => new(r.X + U(16), r.Y + U(26), r.Width - U(32), r.Height - U(38)),
            Look.Editorial => new(r.X, r.Y + U(42), r.Width, r.Height - U(42)),
            Look.Hud => new(r.X + U(18), r.Y + U(44), r.Width - U(36), r.Height - U(58)),
            _ => new(r.X + U(20), r.Y + U(46), r.Width - U(40), r.Height - U(62)),
        };
    }

    string TitleOf(string id) => id switch
    {
        "cpu" => "Processor", "gpu" => "Graphics card", "mem" => "Memory", "net" => "Network", "frames" => _game ? "Frame times" : "Load", "timeline" => _game ? "This session" : "Temperatures",
        "programs" => "Busiest programs", "insight" => "What stands out", "events" => _game ? "What happened" : "In the last session", "settings" => _game ? "Game settings" : "Your games", "recent" => "Sessions", "parts" => "Drives and cooling", "media" => "Music and video", "voice" => "Voice chat", "stream" => "Stream", _ => "",
    };

    // ------------------------------------------------------------ what to draw

    /// <summary>Where every card sits, for the tests.</summary>
    internal List<(string id, RectangleF r)> Boxes() => _cards.Select(c => (c.Id, c.Outer)).ToList();

    /// <summary>The card under a point, for clicks. "" when there is none.</summary>
    public string CardAt(Point p) => _cards.FirstOrDefault(c => c.Outer.Contains(p))?.Id ?? "";

    void Prepare(Graphics g)
    {
        _g = g;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.PixelOffsetMode = PixelOffsetMode.Half;
    }

    /// <summary>
    /// The moment being drawn, to the millisecond, for what moves with the song. Unset (as in previews) it is
    /// the moment of the readings.
    /// </summary>
    public DateTime? Moment;

    /// <summary>Whether lyrics move on their own: lines slide in, a long one scrolls, timed words light up.</summary>
    public bool Lively = true;

    DateTime NowOf(CockpitData d) => Moment ?? d.Now;

    /// <summary>Draws what changed and returns where. With <paramref name="all"/> the whole picture; with <paramref name="only"/> just that card.</summary>
    public List<Rectangle> Draw(Bitmap target, CockpitData d, bool all, bool slow, float time, string? only = null)
    {
        var dirty = new List<Rectangle>();
        if (_still == null) return dirty;
        using var g = Graphics.FromImage(target);
        Prepare(g);
        if (all)
        {
            Copy(new Rectangle(Point.Empty, Size));
            dirty.Add(new Rectangle(Point.Empty, Size));
        }
        if ((all || slow) && only == null)
        {
            int sign = HeadSign(d);
            if (all || sign != _headSign)
            {
                _headSign = sign;
                var r = new Rectangle(0, 0, Size.Width, (int)HeadHeight);
                if (!all) { Copy(r); dirty.Add(r); }
                Head(d);
            }
        }
        foreach (var c in _cards)
        {
            if (only != null && c.Id != only) continue;
            bool fast = c.Id is "hero" or "frames" || c.Id == "media" && d.Lyrics != null || only != null;
            if (!all && !fast && !slow) continue;
            int sign = Sign(c.Id, d, time);
            if (!all && sign == c.Sign) continue;
            c.Sign = sign;
            var r = Rectangle.Intersect(Rectangle.Ceiling(RectangleF.Inflate(c.Outer, 1, 1)), new Rectangle(Point.Empty, Size));
            var state = g.Save();
            if (!all) { Copy(r); dirty.Add(r); }
            g.SetClip(r);
            Content(c, d, time);
            g.Restore(state);
        }
        return dirty;
    }

    void Copy(Rectangle r)
    {
        var mode = _g.CompositingMode;
        var offset = _g.PixelOffsetMode;
        _g.CompositingMode = CompositingMode.SourceCopy;
        _g.PixelOffsetMode = PixelOffsetMode.None;
        _g.InterpolationMode = InterpolationMode.NearestNeighbor;
        // The whole picture through a clip: a part of it on its own gets blended edges, which leaves a thin line around the card.
        var whole = new Rectangle(Point.Empty, Size);
        var state = _g.Save();
        _g.SetClip(r);
        _g.DrawImage(_still!, whole, whole, GraphicsUnit.Pixel);
        _g.Restore(state);
        _g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        _g.PixelOffsetMode = offset;
        _g.CompositingMode = mode;
    }

    /// <summary>A number that changes when the card would look different.</summary>
    int Sign(string id, CockpitData d, float time)
    {
        var h = new HashCode();
        void F(float v, float step = 1) => h.Add(float.IsNaN(v) ? int.MinValue : (int)MathF.Round(v / step));
        h.Add(d.InGame);
        switch (id)
        {
            case "hero":
                h.Add(KaraokeFrame(d)); h.Add(time); F(d.Fps); F(d.AppFps); F(d.Avg); F(d.Low1); F(d.Low01); F(d.Median, 0.1f); h.Add(d.Score); h.Add(d.Stutters); h.Add(d.Limit); h.Add(d.Phase);
                F(d.GpuLoad); F(d.CpuLoad); F(d.VramUsed, 50); F(d.RamUsed, 0.1f); h.Add(d.InGame ? 0 : d.Now.Hour * 60 + d.Now.Minute); h.Add(d.InGame || Style != Look.Cluster ? 0 : d.Now.Second);
                break;
            case "frames": if (d.InGame) { h.Add(d.FrameCount); foreach (float f in d.Frames.AsSpan(0, d.FrameCount)) h.Add(f); } else { h.Add(d.Now.Second); h.Add(d.Now.Minute); } break;
            case "timeline": h.Add(d.InGame ? d.Timeline.Count : d.Now.Second / 5); h.Add(d.TimelineSec); if (d.Timeline.Count > 0) F(d.Timeline[^1]); break;
            case "cpu": F(d.CpuLoad); F(d.CpuTemp); F(d.CpuClock, 10); F(d.CpuPower); h.Add(d.CpuName); h.Add(d.CpuThrottle); foreach (float t in d.Threads) F(t, 2); h.Add(d.CpuLoads.Count); break;
            case "gpu": F(d.GpuLoad); F(d.GpuTemp); F(d.GpuClock, 10); F(d.GpuPower); F(d.GpuFan, 10); F(d.GpuHotSpot); h.Add(d.GpuName); h.Add(d.GpuThrottle); h.Add(d.GpuLoads.Count); foreach (float t in d.GpuLoads.TakeLast(3)) F(t); break;
            case "mem": F(d.RamUsed, 0.1f); F(d.RamTotal); F(d.VramUsed, 50); F(d.VramTotal); break;
            case "net": F(d.Ping); F(d.PingJitter); F(d.PingLoss, 0.1f); F(d.RouterPing); F(d.Down, 0.1f); F(d.Up, 0.1f); foreach (float t in d.Pings.TakeLast(3)) F(t); break;
            case "programs": foreach (var p in d.Programs) { h.Add(p.Name); F(p.Cpu, 0.1f); F(p.RamMB, 10); } break;
            case "parts": foreach (var p in d.Parts) { h.Add(p.Name); h.Add(p.Value); } h.Add(d.UptimeMin); break;
            case "insight": foreach (var p in d.Insights) h.Add(p.Text); break;
            case "events": h.Add(d.Events.Count); if (d.Events.Count > 0) h.Add(d.Events[^1]); break;
            case "settings": h.Add(d.Advice?.Verdict); h.Add(d.Advice?.Basis); foreach (var i in d.Advice?.Items ?? new()) { h.Add(i.Now); h.Add(i.Want); } foreach (var x in d.Games) { h.Add(x.Name); h.Add(x.Text); } break;
            case "media": h.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(d.Cover)); h.Add(d.Track.Title); h.Add(d.Track.Artist); h.Add(d.Track.Playing); h.Add(d.Track.Length); h.Add(d.Track.PositionNow(d.Now)); h.Add(d.Lyrics); h.Add(LyricFrame(d)); break;
            case "voice": h.Add(d.Voice); break;
            case "stream": h.Add(d.Stream); break;
            case "recent": h.Add(d.Sessions.Count); if (d.Sessions.Count > 0) h.Add(d.Sessions[0].Start); break;
        }
        return h.ToHashCode();
    }

    int HeadSign(CockpitData d) => HashCode.Combine(HashCode.Combine(d.Now.Minute, d.Now.Hour, d.Now.Day), d.InGame ? d.PlayedSec : 0, d.Game, d.Music, d.Alert, HashCode.Combine(d.Benching ? d.Now.Second : -1, d.Phase), d.Error);

    // ------------------------------------------------------------ drawing kit

    Font F(string family, float size, FontStyle style = FontStyle.Regular)
    {
        if (size < 20) size *= 1.12f; // small print is read from further away than on the main screen
        int px = Math.Max(7, (int)MathF.Round(U(size)));
        if (_fonts.TryGetValue((family, px, style), out var f)) return f;
        return _fonts[(family, px, style)] = new Font(Theme.Font(family, "Segoe UI"), px, style, GraphicsUnit.Pixel);
    }

    Font Num(float size) => F(T.NumBold, size * T.NumScale);
    Font NumThin(float size) => F(T.NumRegular, size * T.NumScale);
    Font Body(float size = 17) => F(T.TextFont, Mono ? size * 0.9f : size);
    Font Strong(float size = 17) => F(Mono ? T.TitleFont : "Segoe UI Semibold", Mono ? size * 0.9f : size);
    bool Mono => T.TextFont.Contains("Mono");

    static float Ascent(Font f) => f.Size * f.FontFamily.GetCellAscent(f.Style) / f.FontFamily.GetEmHeight(f.Style);

    float Wide(string text, Font f) => _g.MeasureString(L.T(text), f, PointF.Empty, _line).Width;

    /// <summary>Text on a baseline. Align: 0 from x, 1 centred on x, 2 ending at x. Cut with "…" beyond <paramref name="max"/>.</summary>
    float Say(string text, Font f, Color c, float x, float baseline, int align = 0, float max = float.MaxValue)
    {
        if (text.Length == 0 || max <= 0) return 0;
        text = L.T(text);
        float w = _g.MeasureString(text, f, PointF.Empty, _line).Width;
        if (w > max)
        {
            int lo = 0, hi = text.Length;
            while (lo < hi) { int mid = (lo + hi + 1) / 2; if (_g.MeasureString(text[..mid].TrimEnd() + "…", f, PointF.Empty, _line).Width <= max) lo = mid; else hi = mid - 1; }
            if (lo == 0) return 0;
            text = text[..lo].TrimEnd() + "…";
            w = _g.MeasureString(text, f, PointF.Empty, _line).Width;
        }
        using var b = new SolidBrush(c);
        _g.DrawString(text, f, b, x - (align == 1 ? w / 2 : align == 2 ? w : 0), baseline - Ascent(f), _line);
        return w;
    }

    /// <summary>Text over several lines. Returns the height it took.</summary>
    float Tell(string text, Font f, Color c, RectangleF r)
    {
        if (r.Height < f.Height * 0.9f || text.Length == 0) return 0;
        r.Height = Math.Max(r.Height, f.Height);
        text = L.T(text);
        var size = _g.MeasureString(text, f, r.Size, _wrap);
        using var b = new SolidBrush(c);
        _g.DrawString(text, f, b, r, _wrap);
        return size.Height;
    }

    static Color A(Color c, int alpha) => Color.FromArgb(Math.Clamp(alpha, 0, 255), c.R, c.G, c.B);
    static Color Mix(Color a, Color b, float t) => Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    Color Rule(int alpha) => Color.FromArgb(T.Light ? Math.Min(255, alpha * 3 / 2) : alpha, T.Ink);
    Color CpuColor => T.Accent;
    Color GpuColor => T.Accent2;
    Color Level(float v, float warn, float hot) => float.IsNaN(v) ? T.Faint : v >= hot ? T.Hot : v >= warn ? T.Warn : T.Ink;
    Color LevelOf(int l) => l >= 2 ? T.Hot : l == 1 ? T.Warn : T.Good;

    void Fill(Color c, RectangleF r) { using var b = new SolidBrush(c); _g.FillRectangle(b, r); }
    void Line(Color c, float x1, float y1, float x2, float y2, float w = 1) { using var p = new Pen(c, Math.Max(1, U(w))); _g.DrawLine(p, x1, y1, x2, y2); }

    static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2);
        if (rad < 0.5f) { p.AddRectangle(r); return p; }
        float d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    /// <summary>A box with cut corners: a at the top left and bottom right, b at the others.</summary>
    static GraphicsPath Cut(RectangleF r, float a, float b)
    {
        var p = new GraphicsPath();
        p.AddPolygon(new PointF[] { new(r.X + a, r.Y), new(r.Right - b, r.Y), new(r.Right, r.Y + b), new(r.Right, r.Bottom - a), new(r.Right - a, r.Bottom), new(r.X + b, r.Bottom), new(r.X, r.Bottom - b), new(r.X, r.Y + a) });
        return p;
    }

    void Meter(RectangleF r, float pct, Color c)
    {
        pct = float.IsNaN(pct) ? 0 : Math.Clamp(pct, 0, 100);
        if (T.Meter == MeterStyle.Segments)
        {
            float gap = Math.Max(1, U(3)), seg = U(Mono ? 9 : 11);
            int n = Math.Max(6, (int)((r.Width + gap) / (seg + gap)));
            seg = (r.Width + gap) / n - gap;
            int on = (int)MathF.Round(pct / 100 * n);
            using var full = new SolidBrush(c);
            using var none = new SolidBrush(Rule(24));
            for (int i = 0; i < n; i++)
            {
                var s = new RectangleF(r.X + i * (seg + gap), r.Y, seg, r.Height);
                if (T.Shape == Shape.Blade) // leaning blocks
                    _g.FillPolygon(i < on ? full : none, new PointF[] { new(s.X + s.Height * 0.35f, s.Y), new(s.Right + s.Height * 0.35f, s.Y), new(s.Right, s.Bottom), new(s.X, s.Bottom) });
                else _g.FillRectangle(i < on ? full : none, s);
            }
            return;
        }
        if (T.Meter == MeterStyle.Line) r = new RectangleF(r.X, r.Y + r.Height * 0.3f, r.Width, Math.Max(2, r.Height * 0.4f));
        using (var track = Round(r, r.Height / 2)) using (var b = new SolidBrush(Rule(26))) _g.FillPath(b, track);
        float w = r.Width * pct / 100;
        if (w < 1) return;
        w = Math.Max(w, r.Height);
        var bar = new RectangleF(r.X, r.Y, w, r.Height);
        using var path = Round(bar, r.Height / 2);
        using (var b = new LinearGradientBrush(RectangleF.Inflate(bar, 1, 1), Mix(c, T.BodyBottom, 0.35f), c, 0f)) _g.FillPath(b, path);
        if (T.Meter == MeterStyle.Capsule && r.Height > 5)
            using (var top = Round(new RectangleF(bar.X + r.Height * 0.3f, bar.Y + r.Height * 0.15f, Math.Max(1, w - r.Height * 0.6f), r.Height * 0.3f), r.Height * 0.15f))
            using (var b = new SolidBrush(Color.FromArgb(60, 255, 255, 255))) _g.FillPath(b, top);
    }

    /// <summary>A line over time with a soft fill, or bars or steps where the theme draws them so.</summary>
    void Plot(RectangleF r, IReadOnlyList<float> v, int slots, float max, Color c, bool fill = true)
    {
        int n = Math.Min(v.Count, slots);
        if (n < 2 || max <= 0) return;
        float dx = r.Width / (slots - 1), x0 = r.Right - (n - 1) * dx;
        float Y(int i) { float f = v[v.Count - n + i]; return r.Bottom - (float.IsNaN(f) ? 0 : Math.Clamp(f / max, 0, 1)) * r.Height; }
        var pts = new List<PointF>(n * 2);
        for (int i = 0; i < n; i++)
        {
            if (T.Spark == SparkStyle.Step && i > 0) pts.Add(new(x0 + i * dx, Y(i - 1)));
            pts.Add(new(x0 + i * dx, Y(i)));
        }
        var line = pts.ToArray();
        if (fill)
        {
            using var area = new GraphicsPath();
            area.AddLines(line);
            area.AddLine(line[^1].X, r.Bottom, line[0].X, r.Bottom);
            using var b = new LinearGradientBrush(RectangleF.Inflate(r, 1, 1), A(c, T.Light ? 60 : 80), A(c, 4), 90f);
            _g.FillPath(b, area);
        }
        using var pen = new Pen(c, Math.Max(1.5f, U(2))) { LineJoin = LineJoin.Round };
        _g.DrawLines(pen, line);
    }

    void Grid(RectangleF r, params float[] at)
    {
        using var p = new Pen(Rule(20), 1);
        if (Style is Look.Terminal or Look.Hud) p.DashStyle = DashStyle.Dot;
        foreach (float f in at) { float y = MathF.Round(r.Bottom - f * r.Height) + 0.5f; _g.DrawLine(p, r.X, y, r.Right, y); }
    }

    /// <summary>A small label with a value under it. Returns the width used.</summary>
    float Stat(string label, string value, Color c, float x, float y, float size = 26, float max = float.MaxValue)
    {
        float a = Say(label, Strong(13), T.Label, x, y + U(13), 0, max);
        float b = Say(value, Num(size), c, x, y + U(17 + size * 0.86f), 0, max);
        return Math.Max(a, b);
    }

    void Dot(Color c, float x, float y, float size)
    {
        using var b = new SolidBrush(c);
        size = U(size);
        if (T.Dot == DotStyle.Square) _g.FillRectangle(b, x, y - size / 2, size, size);
        else if (T.Dot == DotStyle.Diamond) _g.FillPolygon(b, new PointF[] { new(x + size / 2, y - size * 0.65f), new(x + size * 1.15f, y), new(x + size / 2, y + size * 0.65f), new(x - size * 0.15f, y) });
        else _g.FillEllipse(b, x, y - size / 2, size, size);
    }

    /// <summary>A tag like GPU-BOUND. Returns its width.</summary>
    float Tag(string text, Color c, float x, float y, int align = 0)
    {
        var f = Strong(14);
        float w = Wide(text, f) + U(22), h = U(26);
        if (align > 0) x -= align == 1 ? w / 2 : w;
        var r = new RectangleF(x, y, w, h);
        Color ink = c;
        switch (T.Chip)
        {
            case ChipStyle.Tag: using (var p = Cut(r, 0, h * 0.35f)) using (var b = new SolidBrush(c)) _g.FillPath(b, p); ink = T.OnAccent; break;
            case ChipStyle.Outline: using (var p = Round(r, h / 2 * T.Round)) using (var pen = new Pen(A(c, 170), Math.Max(1, U(1.2f)))) _g.DrawPath(pen, p); break;
            case ChipStyle.Bracket: using (var pen = new Pen(c, Math.Max(1, U(1.5f)))) { float k = U(6); _g.DrawLines(pen, new PointF[] { new(r.X + k, r.Y), new(r.X, r.Y), new(r.X, r.Bottom), new(r.X + k, r.Bottom) }); _g.DrawLines(pen, new PointF[] { new(r.Right - k, r.Y), new(r.Right, r.Y), new(r.Right, r.Bottom), new(r.Right - k, r.Bottom) }); } break;
            default: using (var p = Round(r, h / 2)) using (var b = new SolidBrush(A(c, T.Light ? 34 : 46))) _g.FillPath(b, p); break;
        }
        Say(text, f, ink, x + w / 2, y + h * 0.5f + f.Size * 0.36f, 1);
        return w;
    }

    static string N0(float v, string unit = "") => float.IsNaN(v) ? "–" : MathF.Round(v).ToString("0") + unit;
    static string Fps(float v) => v > 0 && !float.IsNaN(v) && !float.IsInfinity(v) ? MathF.Round(v).ToString("0") : "–";
    static string Clock(int sec) => sec >= 3600 ? $"{sec / 3600}:{sec / 60 % 60:00}:{sec % 60:00}" : $"{sec / 60}:{sec % 60:00}";
    static string Span(int sec) => sec >= 3600 ? $"{sec / 3600} h {sec / 60 % 60} min" : $"{Math.Max(1, sec / 60)} min";

    public void Dispose()
    {
        _still?.Dispose();
        _air?.Dispose();
        foreach (var h in _halos) h.Path.Dispose();
        DisposeMusic();
        foreach (var f in _fonts.Values) f.Dispose();
        _line.Dispose();
        _lineBmp?.Dispose();
        _trail?.Dispose();
        _cover?.Dispose();
        _wrap.Dispose();
    }
}
