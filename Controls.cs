using System.Diagnostics.CodeAnalysis;

namespace NotchHUD;

// The windows' controls, under their usual names, showing their text in the language of the app. Code inside
// this namespace finds these before the ones of Windows Forms, so no window has to think about it. Lists and
// drop-downs keep the English text as their value and only show it translated.

class Label : System.Windows.Forms.Label
{
    [AllowNull] public override string Text { get => base.Text; set => base.Text = L.T(value); }
}

class Button : System.Windows.Forms.Button
{
    [AllowNull] public override string Text { get => base.Text; set => base.Text = L.T(value); }
}

/// <summary>
/// A box to tick in the accent of the theme, where Windows has its blue one and in the same place. With
/// <see cref="Switch"/> it is a switch at the right end instead, with its text on the left: a setting that is on or off.
/// </summary>
class CheckBox : System.Windows.Forms.CheckBox
{
    [AllowNull] public override string Text { get => base.Text; set => base.Text = L.T(value); }

    bool _switch, _over;

    /// <summary>A switch at the right edge, the text left of it.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Switch { get => _switch; set { _switch = value; Invalidate(); } }

    public CheckBox() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

    float K => DeviceDpi / 96f;

    /// <summary>Room the switch takes at the right, with the gap before it.</summary>
    internal const int SwitchRoom = 56;

    /// <summary>How wide the text may be.</summary>
    public int TextWidth => Math.Max(1, Width - (int)Math.Round((_switch ? SwitchRoom : 19) * K));

    public override Size GetPreferredSize(Size proposed)
    {
        var text = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPrefix);
        return new Size(text.Width + (int)Math.Round((_switch ? SwitchRoom : 21) * K), Math.Max(text.Height + 4, (int)(_switch ? 24 * K : 17 * K)));
    }

    protected override void OnMouseEnter(EventArgs e) { _over = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _over = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var back = BackColor.A == 255 ? BackColor : Parent?.BackColor ?? Dark.Back;
        g.Clear(back);
        float k = K;
        var accent = Dark.Accent;
        bool on = CheckState != CheckState.Unchecked, focus = Focused && ShowFocusCues;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        Rectangle text;
        if (_switch)
        {
            float w = 38 * k, h = 22 * k, x = Width - w - 1, y = (Height - h) / 2;
            var track = new RectangleF(x, y, w, h);
            using (var path = Shapes.Round(track, h / 2))
            using (var fill = new SolidBrush(!Enabled ? Dark.Field : on ? accent : _over ? Color.FromArgb(60, 60, 68) : Color.FromArgb(52, 52, 60)))
                g.FillPath(fill, path);
            float d = h - 6 * k;
            using (var knob = new SolidBrush(!Enabled ? Dark.Edge : on ? Dark.OnAccent : Dark.Dim))
                g.FillEllipse(knob, on ? x + w - d - 3 * k : x + 3 * k, y + 3 * k, d, d);
            if (focus)
                using (var path = Shapes.Round(RectangleF.Inflate(track, 2 * k, 2 * k), h / 2 + 2 * k))
                using (var pen = new Pen(accent, 1.2f * k))
                    g.DrawPath(pen, path);
            text = new Rectangle(0, 0, TextWidth, Height);
        }
        else
        {
            float s = 14 * k, x = 1 * k, y = CheckAlign is ContentAlignment.TopLeft ? 2 * k : (Height - s) / 2;
            var box = new RectangleF(x, y, s, s);
            using (var path = Shapes.Round(box, 3.5f * k))
            {
                using (var fill = new SolidBrush(on && Enabled ? accent : Dark.Field)) g.FillPath(fill, path);
                using var edge = new Pen(focus ? accent : on && Enabled ? accent : _over ? Dark.Dim : Color.FromArgb(110, 110, 120), focus ? 1.6f * k : 1f * k);
                g.DrawPath(edge, path);
            }
            if (CheckState == CheckState.Checked)
            {
                using var pen = new Pen(Enabled ? Dark.OnAccent : Dark.Dim, 1.8f * k) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
                g.DrawLines(pen, new[] { new PointF(x + s * .24f, y + s * .52f), new PointF(x + s * .43f, y + s * .71f), new PointF(x + s * .77f, y + s * .3f) });
            }
            else if (CheckState == CheckState.Indeterminate)
                using (var pen = new Pen(Dark.OnAccent, 1.8f * k)) g.DrawLine(pen, x + s * .26f, y + s / 2, x + s * .74f, y + s / 2);
            int from = (int)Math.Round(19 * k);
            text = new Rectangle(from, 0, Math.Max(1, Width - from), Height);
        }
        // Windows centres only single lines; a text of two is centred here.
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        int high = TextRenderer.MeasureText(g, Text, Font, new Size(text.Width, 9999), flags).Height;
        if (!(CheckAlign is ContentAlignment.TopLeft && !_switch) && high < text.Height) text = new Rectangle(text.X, (text.Height - high) / 2, text.Width, high);
        TextRenderer.DrawText(g, Text, Font, text, Enabled ? ForeColor : Dark.Dim, flags);
    }
}

/// <summary>A slider in the accent of the theme: Windows finds the thumb and moves it, this one only draws.</summary>
class TrackBar : System.Windows.Forms.TrackBar
{
    public TrackBar() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] struct Box { public int L, T, R, B; }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern nint SendMessageW(IntPtr h, int m, nint a, ref Box b);

    protected override void OnValueChanged(EventArgs e) { base.OnValueChanged(e); Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (e.Button != MouseButtons.None) Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor.A == 255 ? BackColor : Parent?.BackColor ?? Dark.Back);
        float k = DeviceDpi / 96f;
        // Where Windows has its channel and thumb, so that a click goes where it is seen.
        var channel = new Box(); var thumb = new Box();
        if (IsHandleCreated) { SendMessageW(Handle, 0x400 + 26, 0, ref channel); SendMessageW(Handle, 0x400 + 25, 0, ref thumb); }
        float left = channel.R > channel.L ? channel.L + (thumb.R - thumb.L) / 2f : 8 * k, right = channel.R > channel.L ? channel.R - (thumb.R - thumb.L) / 2f : Width - 8 * k;
        float share = Maximum > Minimum ? (Value - Minimum) / (float)(Maximum - Minimum) : 0;
        float x = thumb.R > thumb.L ? (thumb.L + thumb.R) / 2f : left + (right - left) * share, mid = Height / 2f;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float t = 4 * k;
        using (var path = Shapes.Round(new RectangleF(left, mid - t / 2, right - left, t), t / 2))
        using (var rest = new SolidBrush(Color.FromArgb(52, 52, 60))) g.FillPath(rest, path);
        if (x > left)
            using (var path = Shapes.Round(new RectangleF(left, mid - t / 2, x - left, t), t / 2))
            using (var done = new SolidBrush(Enabled ? Dark.Accent : Dark.Edge)) g.FillPath(done, path);
        float d = 16 * k;
        using (var knob = new SolidBrush(Enabled ? Dark.Text : Dark.Dim)) g.FillEllipse(knob, x - d / 2, mid - d / 2, d, d);
        if (Focused && ShowFocusCues)
            using (var pen = new Pen(Dark.Accent, 1.5f * k)) g.DrawEllipse(pen, x - d / 2 - 2 * k, mid - d / 2 - 2 * k, d + 4 * k, d + 4 * k);
    }
}

/// <summary>Shapes the windows draw with.</summary>
static class Shapes
{
    public static System.Drawing.Drawing2D.GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new System.Drawing.Drawing2D.GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

class ToolStripMenuItem : System.Windows.Forms.ToolStripMenuItem
{
    public ToolStripMenuItem(string text) : base(L.T(text)) { }
    [AllowNull] public override string Text { get => base.Text ?? ""; set => base.Text = L.T(value); }
}

class TextBox : System.Windows.Forms.TextBox
{
    [AllowNull] public override string PlaceholderText { get => base.PlaceholderText; set => base.PlaceholderText = L.T(value); }
}

class ComboBox : System.Windows.Forms.ComboBox
{
    protected override void OnFormat(ListControlConvertEventArgs e) { base.OnFormat(e); e.Value = L.T(e.Value?.ToString()); }
    public ComboBox() => FormattingEnabled = true;
}

class ListBox : System.Windows.Forms.ListBox
{
    protected override void OnFormat(ListControlConvertEventArgs e) { base.OnFormat(e); e.Value = L.T(e.Value?.ToString()); }
    public ListBox() => FormattingEnabled = true;
}

class CheckedListBox : System.Windows.Forms.CheckedListBox
{
    protected override void OnFormat(ListControlConvertEventArgs e) { base.OnFormat(e); e.Value = L.T(e.Value?.ToString()); }
    public CheckedListBox() => FormattingEnabled = true;

    /// <summary>Windows would write black on blue on the chosen line; this one is as in the other lists.</summary>
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        bool chosen = (e.State & DrawItemState.Selected) != 0;
        base.OnDrawItem(new DrawItemEventArgs(e.Graphics, e.Font, e.Bounds, e.Index, e.State & ~DrawItemState.Selected, Enabled ? ForeColor : Dark.Dim, chosen ? Dress.Chosen : BackColor));
    }
}

[Serializable]
class ListViewItem : System.Windows.Forms.ListViewItem
{
    public ListViewItem(string[] cells) : base(cells.Select(L.T).ToArray()) { }
    public ListViewItem(string text) : base(L.T(text)) { }
    public new string ToolTipText { get => base.ToolTipText; set => base.ToolTipText = L.T(value); }
}

class ListView : System.Windows.Forms.ListView
{
    /// <summary>The window sets the widths of the columns by itself; <see cref="Dress"/> leaves them alone. Two that set them would answer each other for ever.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool OwnWidths { get; init; }

    /// <summary>Column titles are set in many ways; all of them are there once the window is.</summary>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        foreach (ColumnHeader c in Columns) c.Text = L.T(c.Text);
    }
}

class Form : System.Windows.Forms.Form
{
    [AllowNull] public override string Text { get => base.Text; set => base.Text = L.T(value); }
}

static class MessageBox
{
    public static DialogResult Show(IWin32Window owner, string text, string title, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None, MessageBoxDefaultButton first = MessageBoxDefaultButton.Button1) =>
        System.Windows.Forms.MessageBox.Show(owner, L.T(text), L.T(title), buttons, icon, first);
    public static DialogResult Show(string text, string title, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.None) =>
        System.Windows.Forms.MessageBox.Show(L.T(text), L.T(title), buttons, icon);
}

/// <summary>
/// Windows has no dark date field. This one lets Windows draw as always, with the marked part and the button, and turns
/// light into dark on the way to the screen. Colours keep their hue, so what is marked stays blue.
/// </summary>
class DatePicker : System.Windows.Forms.DateTimePicker
{
    static readonly System.Drawing.Imaging.ImageAttributes Darker = Make();

    static System.Drawing.Imaging.ImageAttributes Make()
    {
        float low = Dark.Field.R / 255f, high = Dark.Text.R / 255f, s = high - low, own = s / 3, other = -2 * s / 3;
        var a = new System.Drawing.Imaging.ImageAttributes();
        a.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(new[]
        {
            new[] { own, other, other, 0, 0 }, new[] { other, own, other, 0, 0 }, new[] { other, other, own, 0, 0 }, new[] { 0f, 0, 0, 1, 0 }, new[] { s + low, s + low, s + low, 0, 1 },
        }));
        return a;
    }

    protected override void WndProc(ref Message m)
    {
        const int Paint = 0x000F, PrintClient = 0x0318;
        if (m.Msg is not (Paint or PrintClient) || Width < 1 || Height < 1) { base.WndProc(ref m); return; }
        bool own = m.Msg == Paint && m.WParam == 0;
        var ps = new byte[72]; // PAINTSTRUCT
        IntPtr dc = own ? BeginPaint(Handle, ps) : m.WParam;
        try
        {
            using var light = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(light))
            {
                g.Clear(Color.White);
                IntPtr to = g.GetHdc();
                var inner = Message.Create(Handle, Paint, to, 0);
                DefWndProc(ref inner);
                g.ReleaseHdc(to);
            }
            using var screen = Graphics.FromHdc(dc);
            screen.DrawImage(light, new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel, Darker);
            using var edge = new Pen(Focused ? Color.FromArgb(76, 160, 255) : Color.FromArgb(100, 100, 108));
            screen.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
        }
        finally { if (own) EndPaint(Handle, ps); }
        m.Result = 0;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr window, [System.Runtime.InteropServices.Out] byte[] ps);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EndPaint(IntPtr window, [System.Runtime.InteropServices.In] byte[] ps);
}
