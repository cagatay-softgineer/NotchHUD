using System.Globalization;

namespace NotchHUD;

/// <summary>Where one card is, on a grid of 12 columns.</summary>
sealed class Cell
{
    public string Id = "";
    public float X, Y, W, H;
    public float R => X + W;
    public float B => Y + H;
    public Cell Copy() => (Cell)MemberwiseClone();
}

enum Side { Left, Right, Top, Bottom }

/// <summary>
/// The arrangement of the Cockpit's cards. Every change keeps the cards side by side: an edge moves together
/// with the neighbours that touch it, a card that goes leaves its room to them, and one that comes shares a card's room.
/// </summary>
sealed class CockpitPlan
{
    public const float Columns = 12;
    const float Near = 0.06f;

    public readonly List<Cell> Cells = new();
    public readonly float Rows;

    public static readonly (string Id, string Name)[] Cards =
    {
        ("hero", "Frame rate or clock"), ("frames", "Frame times"), ("timeline", "This session"), ("cpu", "Processor"), ("gpu", "Graphics card"), ("mem", "Memory"), ("net", "Network"), ("programs", "Busiest programs"),
        ("parts", "Drives and cooling"), ("insight", "What stands out"), ("events", "What happened"), ("settings", "Game settings"), ("recent", "Sessions"), ("media", "Music and video"), ("voice", "Voice chat"), ("stream", "Stream"),
    };

    static (float w, float h) Least(string id) => id switch { "hero" => (3, 3), "stream" => (2, 2.2f), "voice" => (1.6f, 1.6f), "media" => (1.6f, 1.4f), _ => (1.6f, 1.2f) };

    public CockpitPlan(string text, float rows)
    {
        Rows = rows;
        foreach (string part in text.Split('|', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] p = part.Split(' ');
            float N(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
            Cells.Add(new Cell { Id = p[0], X = N(1), Y = N(2), W = N(3), H = N(4) });
        }
    }

    /// <summary>A saved arrangement, or null when it is not a sound one.</summary>
    public static CockpitPlan? Read(string? text, float rows)
    {
        if (string.IsNullOrEmpty(text) || text.Length > 2000) return null;
        try
        {
            var p = new CockpitPlan(text, rows);
            return p.Cells.Count > 0 && p.Sound() ? p : null;
        }
        catch (Exception ex) when (ex is FormatException or IndexOutOfRangeException or OverflowException) { return null; }
    }

    public override string ToString() => string.Join("|", Cells.Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.Id} {c.X:0.##} {c.Y:0.##} {c.W:0.##} {c.H:0.##}")));
    public CockpitPlan Copy() => new(ToString(), Rows);
    public Cell? Find(string id) => Cells.FirstOrDefault(c => c.Id == id);
    public Cell? At(float x, float y) => Cells.FirstOrDefault(c => x >= c.X && x < c.R && y >= c.Y && y < c.B);
    public IEnumerable<string> Hidden => Cards.Select(c => c.Id).Where(id => Find(id) == null);

    /// <summary>Inside the grid, large enough to read, known, once each, and none over another.</summary>
    public bool Sound()
    {
        for (int i = 0; i < Cells.Count; i++)
        {
            var a = Cells[i];
            var (w, h) = Least(a.Id);
            if (float.IsNaN(a.X + a.Y + a.W + a.H) || !Cards.Any(c => c.Id == a.Id) || a.X < -Near || a.Y < -Near || a.R > Columns + Near || a.B > Rows + Near || a.W < w - Near || a.H < h - Near) return false;
            for (int k = 0; k < i; k++)
            {
                var b = Cells[k];
                if (a.Id == b.Id || a.X < b.R - Near && b.X < a.R - Near && a.Y < b.B - Near && b.Y < a.B - Near) return false;
            }
        }
        return true;
    }

    static bool Is(float a, float b) => Math.Abs(a - b) < Near;
    static bool Meet(float a0, float a1, float b0, float b1) => a0 < b1 - Near && b0 < a1 - Near;

    /// <summary>
    /// Moves an edge of a card as near to a place as it can go, with every card that shares the line there.
    /// </summary>
    public bool MoveEdge(string id, Side side, float to)
    {
        if (Find(id) is not { } me) return false;
        bool across = side is Side.Left or Side.Right; // the line stands upright
        float line = side switch { Side.Left => me.X, Side.Right => me.R, Side.Top => me.Y, _ => me.B };
        float end = across ? Columns : Rows;
        if (Is(line, 0) && side is Side.Left or Side.Top && Is(line, 0) || Is(line, end)) return false;
        float From(Cell c) => across ? c.X : c.Y; float To(Cell c) => across ? c.R : c.B;
        float Low(Cell c) => across ? c.Y : c.X; float High(Cell c) => across ? c.B : c.R;

        // From the card along the line, on both sides of it, as far as they hold on to each other.
        var before = new HashSet<Cell>(); var after = new HashSet<Cell>();
        (side is Side.Right or Side.Bottom ? before : after).Add(me);
        for (bool more = true; more;)
        {
            more = false;
            foreach (var c in Cells)
            {
                if (Is(To(c), line) && after.Any(o => Meet(Low(c), High(c), Low(o), High(o))) && before.Add(c)) more = true;
                if (Is(From(c), line) && before.Any(o => Meet(Low(c), High(c), Low(o), High(o))) && after.Add(c)) more = true;
            }
        }
        float Small(Cell c) => across ? Least(c.Id).w : Least(c.Id).h;
        float least = before.Select(c => From(c) + Small(c)).DefaultIfEmpty(0).Max(), most = after.Select(c => To(c) - Small(c)).DefaultIfEmpty(end).Min();
        if (least > most) return false;
        // Other lines nearby attract it, so cards line up.
        foreach (float other in Cells.Where(c => !before.Contains(c) && !after.Contains(c)).SelectMany(c => new[] { From(c), To(c) }))
            if (Math.Abs(other - to) < 0.14f) { to = other; break; }
        to = Math.Clamp(MathF.Round(to * 10) / 10, least, most);
        if (Is(to, line)) return false;

        var was = Cells.Select(c => c.Copy()).ToList();
        foreach (var c in before) if (across) c.W = to - c.X; else c.H = to - c.Y;
        foreach (var c in after) { float far = To(c); if (across) { c.X = to; c.W = far - to; } else { c.Y = to; c.H = far - to; } }
        if (Sound()) return true;
        Restore(was);
        return false;
    }

    void Restore(List<Cell> was) { Cells.Clear(); Cells.AddRange(was); }

    /// <summary>Two cards trade places.</summary>
    public bool Swap(string a, string b)
    {
        if (a == b || Find(a) is not { } x || Find(b) is not { } y) return false;
        (x.Id, y.Id) = (y.Id, x.Id);
        if (Sound()) return true;
        (x.Id, y.Id) = (y.Id, x.Id);
        return false;
    }

    /// <summary>Takes a card away. Neighbours whose sides fill its side together grow into the room.</summary>
    public bool Hide(string id)
    {
        if (Cells.Count <= 1 || Find(id) is not { } gone) return false;
        Cells.Remove(gone);
        var ways = new (List<Cell> cells, Action<Cell> grow, float length)[]
        {
            (Cells.Where(c => Is(c.R, gone.X) && c.Y >= gone.Y - Near && c.B <= gone.B + Near).ToList(), c => c.W = gone.R - c.X, gone.H),
            (Cells.Where(c => Is(c.X, gone.R) && c.Y >= gone.Y - Near && c.B <= gone.B + Near).ToList(), c => { float r = c.R; c.X = gone.X; c.W = r - c.X; }, gone.H),
            (Cells.Where(c => Is(c.B, gone.Y) && c.X >= gone.X - Near && c.R <= gone.R + Near).ToList(), c => c.H = gone.B - c.Y, gone.W),
            (Cells.Where(c => Is(c.Y, gone.B) && c.X >= gone.X - Near && c.R <= gone.R + Near).ToList(), c => { float b = c.B; c.Y = gone.Y; c.H = b - c.Y; }, gone.W),
        };
        float Fills((List<Cell> cells, Action<Cell>, float length) w, int i) => w.cells.Sum(c => i < 2 ? c.H : c.W) / w.length;
        var best = ways.Select((w, i) => (w, share: Fills(w, i))).OrderByDescending(x => x.share).First();
        if (best.share > 0.2f) foreach (var c in best.w.cells) best.w.grow(c);
        return true;
    }

    /// <summary>Puts a card next to another one, in half of its room.</summary>
    public bool Beside(string id, string target, Side side)
    {
        if (Find(id) != null || Find(target) is not { } t) return false;
        var was = Cells.Select(c => c.Copy()).ToList();
        var n = new Cell { Id = id, X = t.X, Y = t.Y, W = t.W, H = t.H };
        bool across = side is Side.Left or Side.Right;
        var (tw, th) = Least(target); var (nw, nh) = Least(id);
        if (across)
        {
            float half = MathF.Round(Math.Clamp(t.W / 2, nw, Math.Max(nw, t.W - tw)) * 10) / 10;
            n.W = half; t.W -= half;
            if (side == Side.Left) t.X += half; else n.X = t.R;
        }
        else
        {
            float half = MathF.Round(Math.Clamp(t.H / 2, nh, Math.Max(nh, t.H - th)) * 10) / 10;
            n.H = half; t.H -= half;
            if (side == Side.Top) t.Y += half; else n.Y = t.B;
        }
        Cells.Add(n);
        if (Sound()) return true;
        Restore(was);
        return false;
    }

    /// <summary>Moves a card next to another one.</summary>
    public bool Move(string id, string target, Side side)
    {
        if (id == target) return false;
        var was = Cells.Select(c => c.Copy()).ToList();
        if (Hide(id) && Beside(id, target, side)) return true;
        Restore(was);
        return false;
    }

    /// <summary>Finds a place by itself: a free spot, else half of the card that can spare it best.</summary>
    public bool Add(string id)
    {
        if (Find(id) != null) return false;
        var (w, h) = Least(id);
        for (float y = 0; y <= Rows - h; y += 0.5f)
            for (float x = 0; x <= Columns - w; x += 0.5f)
            {
                var spot = new Cell { Id = id, X = x, Y = y, W = w, H = h };
                Cells.Add(spot);
                if (!Sound()) { Cells.Remove(spot); continue; }
                for (; ; ) { spot.W += 0.5f; if (!Sound()) { spot.W -= 0.5f; break; } }
                for (; ; ) { spot.H += 0.5f; if (!Sound()) { spot.H -= 0.5f; break; } }
                return true;
            }
        string[] spare = { "recent", "parts", "events", "programs", "insight", "settings", "timeline", "frames", "net", "cpu", "gpu", "mem" };
        foreach (var t in Cells.OrderByDescending(c => c.W * c.H * (Array.IndexOf(spare, c.Id) is >= 0 and var i ? 2 - i * 0.12f : 0.1f)).ToList())
            if (t.H >= t.W * 0.45f ? Beside(id, t.Id, Side.Bottom) || Beside(id, t.Id, Side.Right) : Beside(id, t.Id, Side.Right) || Beside(id, t.Id, Side.Bottom)) return true;
        return false;
    }
}
