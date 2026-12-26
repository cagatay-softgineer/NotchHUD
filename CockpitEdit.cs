using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace NotchHUD;

/// <summary>
/// Arranging the Cockpit's cards with the mouse. Drag a card onto the middle of another one to swap them, or
/// near an edge to put it there; drag an edge to make cards larger or smaller; the cross hides a card.
/// </summary>
sealed class CockpitEditor : IDisposable
{
    readonly CockpitView _view;
    readonly Action _changed;
    readonly List<(RectangleF box, string action)> _spots = new();
    readonly Stack<string> _undo = new();
    CockpitPlan _plan;
    readonly string _start;
    string _drag = "", _target = "", _hover = "";
    Side? _edge, _drop;
    PointF _at, _grip;
    string _before = "";
    readonly Font _font, _small;

    public bool OneGame { get; private set; }
    public string Game { get; }
    public CockpitPlan Plan => _plan;
    /// <summary>"save", "cancel" or "reset" once the player is finished.</summary>
    public string Done { get; private set; } = "";

    public CockpitEditor(CockpitView view, string game, bool oneGame, Action changed)
    {
        (_view, Game, OneGame, _changed) = (view, game, oneGame && game.Length > 0, changed);
        _plan = view.Plan.Copy();
        _start = _plan.ToString();
        float u = Math.Max(0.6f, view.Size.Height / 1440f);
        _font = new Font("Segoe UI Semibold", 19 * u, GraphicsUnit.Pixel);
        _small = new Font("Segoe UI", 16 * u, GraphicsUnit.Pixel);
    }

    PointF Grid(PointF p) => _view.ToGrid(p);

    (string id, Side? edge) Hit(PointF p)
    {
        foreach (var c in _plan.Cells)
        {
            var r = _view.Place(c);
            const float Reach = 12;
            if (!RectangleF.Inflate(r, Reach / 2, Reach / 2).Contains(p)) continue;
            if (Math.Abs(p.X - r.Right) < Reach) return (c.Id, Side.Right);
            if (Math.Abs(p.X - r.Left) < Reach) return (c.Id, Side.Left);
            if (Math.Abs(p.Y - r.Bottom) < Reach) return (c.Id, Side.Bottom);
            if (Math.Abs(p.Y - r.Top) < Reach) return (c.Id, Side.Top);
            return (c.Id, null);
        }
        return ("", null);
    }

    public Cursor Cursor(PointF p) => _spots.Any(s => s.box.Contains(p)) ? Cursors.Hand
        : (_edge ?? Hit(p).edge) switch { Side.Left or Side.Right => Cursors.SizeWE, Side.Top or Side.Bottom => Cursors.SizeNS, _ => _drag.Length > 0 || Hit(p).id.Length > 0 ? Cursors.SizeAll : Cursors.Default };

    public void Down(PointF p)
    {
        if (_spots.LastOrDefault(s => s.box.Contains(p)) is { action: { Length: > 0 } action }) { Act(action); return; }
        (_drag, _edge) = Hit(p);
        _before = _plan.ToString();
        _at = _grip = p;
        _target = "";
        _changed();
    }

    public void Move(PointF p)
    {
        _at = p;
        if (_drag.Length == 0) { string h = Hit(p).id; if (h != _hover) { _hover = h; _changed(); } return; }
        var g = Grid(p);
        if (_edge is { } side) { if (_plan.MoveEdge(_drag, side, side is Side.Left or Side.Right ? g.X : g.Y)) _changed(); return; }
        _target = "";
        _drop = null;
        if (_plan.At(g.X, g.Y) is { } t && t.Id != _drag)
        {
            _target = t.Id;
            float x = (g.X - t.X) / t.W, y = (g.Y - t.Y) / t.H;
            float near = Math.Min(Math.Min(x, 1 - x), Math.Min(y, 1 - y));
            if (near < 0.27f) _drop = near == x ? Side.Left : near == 1 - x ? Side.Right : near == y ? Side.Top : Side.Bottom;
        }
        _changed();
    }

    public void Up()
    {
        if (_drag.Length == 0) return;
        if (_edge == null && _target.Length > 0) { if (_drop is { } side) _plan.Move(_drag, _target, side); else _plan.Swap(_drag, _target); }
        if (_plan.ToString() != _before) _undo.Push(_before);
        (_drag, _target, _edge, _drop) = ("", "", null, null);
        _changed();
    }

    void Act(string action)
    {
        string was = _plan.ToString();
        if (action.StartsWith("hide ")) _plan.Hide(action[5..]);
        else if (action.StartsWith("add ")) _plan.Add(action[4..]);
        else if (action == "undo") { if (_undo.TryPop(out string? last)) _plan = new CockpitPlan(last, _plan.Rows); _changed(); return; }
        else if (action == "who") { OneGame = !OneGame; _changed(); return; }
        else { Done = action; _changed(); return; }
        if (_plan.ToString() != was) _undo.Push(was);
        _changed();
    }

    /// <summary>The cards as boxes with their names, over the darkened Cockpit.</summary>
    public void Draw(Graphics g)
    {
        _spots.Clear();
        var t = _view.T;
        var size = _view.Size;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using (var dim = new SolidBrush(Color.FromArgb(t.Light ? 150 : 170, t.Light ? Color.White : Color.Black))) g.FillRectangle(dim, 0, 0, size.Width, size.Height);
        using var ink = new SolidBrush(t.Ink); using var soft = new SolidBrush(t.Label); using var on = new SolidBrush(t.OnAccent); using var accent = new SolidBrush(t.Accent);
        using var fill = new SolidBrush(Color.FromArgb(t.Light ? 200 : 170, t.BodyTop)); using var line = new Pen(Color.FromArgb(150, t.Label), 1.5f); using var strong = new Pen(t.Accent, 3);
        foreach (var c in _plan.Cells)
        {
            var r = _view.Place(c);
            bool held = c.Id == _drag, hover = c.Id == _hover;
            g.FillRectangle(fill, r);
            g.DrawRectangle(held || hover ? strong : line, r.X, r.Y, r.Width, r.Height);
            string name = L.T(CockpitPlan.Cards.First(x => x.Id == c.Id).Name);
            var box = g.MeasureString(name, _font, (int)Math.Max(40, r.Width - 16));
            g.DrawString(name, _font, ink, new RectangleF(r.X + (r.Width - box.Width) / 2, r.Y + (r.Height - box.Height) / 2, box.Width + 2, box.Height));
            if (_drag.Length > 0 || _plan.Cells.Count < 2) continue;
            float k = _font.Size * 1.5f;
            var x = new RectangleF(r.Right - k - 6, r.Y + 6, k, k);
            _spots.Add((x, "hide " + c.Id));
            using var cross = new Pen(t.Hot, 2.4f);
            g.DrawLine(cross, x.X + k * 0.3f, x.Y + k * 0.3f, x.Right - k * 0.3f, x.Bottom - k * 0.3f);
            g.DrawLine(cross, x.Right - k * 0.3f, x.Y + k * 0.3f, x.X + k * 0.3f, x.Bottom - k * 0.3f);
        }
        if (_drag.Length > 0 && _edge == null)
        {
            if (_target.Length > 0 && _plan.Find(_target) is { } to)
            {
                var r = _view.Place(to);
                if (_drop is { } side)
                    r = side switch { Side.Left => new(r.X, r.Y, r.Width / 2, r.Height), Side.Right => new(r.X + r.Width / 2, r.Y, r.Width / 2, r.Height), Side.Top => new(r.X, r.Y, r.Width, r.Height / 2), _ => new(r.X, r.Y + r.Height / 2, r.Width, r.Height / 2) };
                using var spot = new SolidBrush(Color.FromArgb(110, t.Accent));
                g.FillRectangle(spot, r);
            }
            if (_plan.Find(_drag) is { } mine)
            {
                var r = _view.Place(mine);
                r.Offset(_at.X - _grip.X, _at.Y - _grip.Y);
                g.DrawRectangle(strong, r.X, r.Y, r.Width, r.Height);
            }
        }

        // The bar along the top.
        float h = _font.Size * 2.1f, y = Math.Max(8, (_view.Top - h) / 2), px = 20;
        using (var bar = new SolidBrush(t.BodyTop)) g.FillRectangle(bar, 0, 0, size.Width, _view.Top);
        void Push(string text, string action, bool main = false)
        {
            text = L.T(text);
            float w = g.MeasureString(text, _font).Width + _font.Size * 1.4f;
            if (px + w > size.Width - 10) return;
            var r = new RectangleF(px, y, w, h);
            if (main) g.FillRectangle(accent, r); else g.DrawRectangle(line, r.X, r.Y, r.Width, r.Height);
            g.DrawString(text, _font, main ? on : ink, r.X + _font.Size * 0.7f, r.Y + (h - _font.Height) / 2);
            _spots.Add((r, action));
            px += w + 10;
        }
        Push("Done", "save", true);
        Push("Cancel", "cancel");
        if (_undo.Count > 0) Push("Undo", "undo");
        Push("Reset", "reset");
        if (Game.Length > 0) Push(OneGame ? $"Only for {Game}" : "For everything", "who");
        px += 14;
        foreach (string id in _plan.Hidden) Push("+ " + L.T(CockpitPlan.Cards.First(c => c.Id == id).Name), "add " + id);
        if (px < size.Width * 0.62f)
            g.DrawString(L.T("Drag a card to move it, an edge to resize it"), _small, soft, px + 10, y + (h - _small.Height) / 2);
    }

    public void Dispose() { _font.Dispose(); _small.Dispose(); }
}
