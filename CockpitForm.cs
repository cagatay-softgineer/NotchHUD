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
    readonly Pacer _sing;                // the card with the lyrics while they move, and the music around the cards
    Listener? _ear;                      // what the speakers play, while the Cockpit moves with it
    readonly Action<string> _open;
    readonly long _start = Environment.TickCount64;
    CockpitData _data = new();
    string _theme = "";
    bool _all = true, _move, _game, _lively = true, _singing, _beat;
    CockpitEditor? _editor;
    Bitmap? _behind;                 // the Cockpit as it was when arranging began
    string _layoutKey = "", _extra = "";

    /// <summary>The arrangement for a kind of screen, and where a new one goes. Set by the notch.</summary>
    public Func<string, string?>? Own;
    public Action<string, string, bool>? Keep;
    public int SingFps = 60;                    // top frame rate of moving lyrics, from Settings, Performance; at most the screen's
    public string GameName = "";
    public bool Inflate = true;                 // how the word sung now moves
    public float BeatStrength = 1;              // how much the Cockpit moves with the music: 0 not at all, 1 fully
    public Func<(string Name, bool Bluetooth), int>? DelayFor; // how late the effects come for an output device
    /// <summary>The output device the music is heard on, once the Cockpit listens.</summary>
    public (string Name, bool Bluetooth) Output => _ear?.Device ?? ("", false);
    public bool OwnForGame;
    public bool Editing => _editor != null;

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
        _sing = new Pacer(this, Tick);
    }

    public void PlaceOn(Screen screen)
    {
        ScreenName = screen.DeviceName;
        ScreenHz = RefreshOf(screen.DeviceName);
        if (Bounds == screen.Bounds) return;
        Bounds = screen.Bounds;
#if TESTS
        if (TestRunner.Hidden) Location = new Point(screen.Bounds.X - 30000, screen.Bounds.Y - 20000);
#endif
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
    /// <param name="layout">Changes when another arrangement of the cards applies.</param>
    public void Feed(CockpitData d, string theme, bool motion, int fps, bool slow, string layout = "")
    {
        _data = d;
        if (_editor != null) return; // arranging the cards: nothing moves underneath
        string extra = string.Join(" ", d.Extra);
        if (theme != _theme || _view.Size != ClientSize || d.InGame != _game || layout != _layoutKey || extra != _extra)
        {
            (_theme, _game, _layoutKey, _extra) = (theme, d.InGame, layout, extra);
            if (ClientSize.Width < 200 || ClientSize.Height < 200) return;
            _view.Setup(ClientSize, theme, _game, Own, d.Extra);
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
        // Lyrics move smoothly on their own clock, which draws their card alone, in a game too.
        _lively = motion;
        _singing = motion && d.Lyrics != null && d.Track.Playing;
        // The music around the cards, while something plays. It listens to the speakers only then.
        _beat = motion && BeatStrength > 0 && d.Track.Playing;
        if (_beat) { (_ear ??= new Listener()).Wanted = true; _ear.DelayMs = DelayFor?.Invoke(_ear.Device) ?? 0; }
        else if (_ear != null) _ear.Wanted = false;
        // In a game the music moves at most 30 times a second, unless the lyrics want more anyway.
        float rate = _singing ? SingFps : d.InGame ? Math.Min(SingFps, 30) : SingFps;
        if (_singing || _beat) _sing.Start(Math.Clamp(rate, 10, 240), ScreenHz);
        else _sing.Stop();
        Render(slow, motion);
        if (!_beat && _view.MusicShown) Music(); // the music stopped: the room around the cards as it was
    }

    void Tick()
    {
        if (!Visible || _editor != null) return;
        if (_singing) Render(slow: false, only: _view.Sings(_data) ? "hero" : "media");
        if (_beat || _view.MusicShown) Music();
    }

    void Music()
    {
        if (!_view.Ready || !IsHandleCreated || _editor != null) return;
        var bmp = _canvas.Ensure(_view.Size.Width, _view.Size.Height);
        var pulse = _beat && _ear != null ? _ear.Now() : Pulse.None;
        if (!_view.DrawMusic(bmp, pulse, _beat ? BeatStrength : 0) || _view.Air == null) return;
        Invalidate(_view.Air);
        Update();
    }

    void Render(bool slow, bool motion = true, string? only = null)
    {
        if (!_view.Ready || !IsHandleCreated) return;
        (_view.Moment, _view.Lively, _view.Inflate) = (DateTime.Now, _lively, Inflate);
        var bmp = _canvas.Ensure(_view.Size.Width, _view.Size.Height);
        float time = motion && _view.T.Animated ? (Environment.TickCount64 - _start) / 1000f + 1 : 0;
        if (_data.InGame) time = MathF.Floor(time * 4) / 4;
        var dirty = _view.Draw(bmp, _data, _all, slow || _all, time, _all ? null : only);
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

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_editor != null) { _editor.Move(e.Location); Cursor = _editor.Cursor(e.Location); return; }
        Cursor = _view.CloseBox.Contains(e.Location) || _view.EditBox.Contains(e.Location) || _view.SpotAt(e.Location).Length > 0 || Doors.Contains(_view.CardAt(e.Location)) ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) _editor?.Down(e.Location); }
    protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Left) _editor?.Up(); }

    /// <summary>Starts arranging the cards.</summary>
    public void Arrange()
    {
        if (_editor != null || !_view.Ready || _canvas.Bitmap == null) return;
        _motion.Stop();
        _sing.Stop();
        if (_ear != null) _ear.Wanted = false;
        _behind = new Bitmap(_view.Size.Width, _view.Size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(_behind)) g.DrawImageUnscaled(_canvas.Bitmap, 0, 0);
        _editor = new CockpitEditor(_view, _game ? GameName : "", OwnForGame, ShowEditor);
        ShowEditor();
    }

    void ShowEditor()
    {
        if (_editor is not { } ed) return;
        if (ed.Done.Length > 0)
        {
            if (ed.Done != "cancel") Keep?.Invoke(_view.Kind, ed.Done == "reset" ? "" : ed.Plan.ToString(), ed.OneGame);
            _editor = null;
            ed.Dispose();
            _behind?.Dispose();
            _behind = null;
            _theme = ""; // drawn afresh with the next readings
            return;
        }
        var bmp = _canvas.Ensure(_view.Size.Width, _view.Size.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.DrawImageUnscaled(_behind!, 0, 0);
            g.CompositingMode = CompositingMode.SourceOver;
            ed.Draw(g);
        }
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || _editor != null) return;
        if (Rectangle.Inflate(_view.CloseBox, 8, 8).Contains(e.Location)) _open("close");
        else if (Rectangle.Inflate(_view.EditBox, 4, 8).Contains(e.Location)) Arrange();
        else if (_view.SpotAt(e.Location) is { Length: > 0 } spot) _open(spot);
        else if (_view.CardAt(e.Location) is { } id && Doors.Contains(id)) _open(id);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _motion.Dispose(); _sing.Dispose(); _ear?.Dispose(); _editor?.Dispose(); _behind?.Dispose(); _view.Dispose(); _canvas.Dispose(); }
        base.Dispose(disposing);
    }

    /// <summary>The refresh rate of the screen the Cockpit is on, for the lyrics not to draw pictures no one sees.</summary>
    public float ScreenHz { get; private set; } = 60;

    static float RefreshOf(string device)
    {
        var m = new DevMode { Size = (short)Marshal.SizeOf<DevMode>() };
        try { return EnumDisplaySettingsW(device, -1, ref m) && m.Frequency > 20 ? m.Frequency : 60; } catch { return 60; }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields, PositionX, PositionY, Orientation, FixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public short LogPixels;
        public int BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, Frequency;
        public int IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string device, int mode, ref DevMode m);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int op);
    [DllImport("gdi32.dll")] static extern bool GdiFlush();
}
