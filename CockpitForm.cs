using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>
/// The Cockpit: a second monitor full of details. An ordinary window that fills one screen and never
/// takes the keyboard away from the game, not even when it is clicked.
/// </summary>
sealed class CockpitForm : Form
{
    readonly CockpitView _view = new();
    readonly Canvas _canvas = new();
    readonly System.Windows.Forms.Timer _motion = new() { Interval = 100 };
    readonly Action<string> _open;
    readonly long _start = Environment.TickCount64;
    CockpitData _data = new();
    string _theme = "";
    bool _all = true, _move, _game;

    public string ScreenName { get; private set; } = "";

    /// <param name="open">Called with the card that was clicked, or "close".</param>
    public CockpitForm(Screen screen, Action<string> open)
    {
        _open = open;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Text = "NotchHUD Cockpit";
        BackColor = Color.Black;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
        PlaceOn(screen);
        _motion.Tick += (_, _) => { if (_move && Visible) Render(slow: false); };
    }

    public void PlaceOn(Screen screen)
    {
        ScreenName = screen.DeviceName;
        if (Bounds == screen.Bounds) return;
        Bounds = screen.Bounds;
        _theme = ""; // laid out again for the new size
    }

    /// <summary>Whether the top of the Cockpit, where the notch would sit, can be seen: nothing else lies over it.</summary>
    public bool InView => Visible && WindowFromPoint(new Point(Left + Width / 2, Top + 6)) == Handle;

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            const int WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_MOUSEACTIVATE = 0x21, WM_DPICHANGED = 0x2E0, MA_NOACTIVATE = 3;
        if (m.Msg == WM_MOUSEACTIVATE) { m.Result = MA_NOACTIVATE; return; }
        if (m.Msg == WM_DPICHANGED) return; // it fills the screen whatever the scaling is
        base.WndProc(ref m);
    }

    /// <summary>New readings. Called four times a second; <paramref name="slow"/> once a second.</summary>
    public void Feed(CockpitData d, string theme, bool motion, int fps, bool slow)
    {
        _data = d;
        if (theme != _theme || _view.Size != ClientSize || d.InGame != _game)
        {
            (_theme, _game) = (theme, d.InGame);
            if (ClientSize.Width < 200 || ClientSize.Height < 200) return;
            _view.Setup(ClientSize, theme, _game);
            _all = true;
        }
        // While a game runs the display moves with its numbers only, four times a second.
        _move = motion && _view.T.Animated && !d.InGame;
        if (_move)
        {
            _motion.Interval = 1000 / Math.Clamp(fps / 2, 4, 12);
            if (!_motion.Enabled) _motion.Start();
        }
        else _motion.Stop();
        Render(slow, motion);
    }

    void Render(bool slow, bool motion = true)
    {
        if (!_view.Ready || !IsHandleCreated) return;
        var bmp = _canvas.Ensure(_view.Size.Width, _view.Size.Height);
        float time = motion && _view.T.Animated ? (Environment.TickCount64 - _start) / 1000f + 1 : 0;
        if (_data.InGame) time = MathF.Floor(time * 4) / 4;
        var dirty = _view.Draw(bmp, _data, _all, slow || _all, time);
        _all = false;
        foreach (var r in dirty) Invalidate(r);
        if (dirty.Count > 0) Update();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (_canvas.Bitmap == null || !_view.Ready) { e.Graphics.Clear(Color.Black); return; }
        IntPtr dc = e.Graphics.GetHdc();
        try
        {
            GdiFlush();
            BitBlt(dc, e.ClipRectangle.X, e.ClipRectangle.Y, e.ClipRectangle.Width, e.ClipRectangle.Height, _canvas.Dc, e.ClipRectangle.X, e.ClipRectangle.Y, 0x00CC0020);
        }
        finally { e.Graphics.ReleaseHdc(dc); }
    }

    static readonly HashSet<string> Doors = new() { "settings", "insight", "recent", "timeline", "cpu", "gpu", "parts", "programs", "net" };

    protected override void OnMouseMove(MouseEventArgs e) =>
        Cursor = _view.CloseBox.Contains(e.Location) || Doors.Contains(_view.CardAt(e.Location)) ? Cursors.Hand : Cursors.Default;

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (Rectangle.Inflate(_view.CloseBox, 8, 8).Contains(e.Location)) _open("close");
        else if (_view.CardAt(e.Location) is { } id && Doors.Contains(id)) _open(id);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _motion.Dispose(); _view.Dispose(); _canvas.Dispose(); }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int op);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
}
