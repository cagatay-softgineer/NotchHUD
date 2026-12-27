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

class CheckBox : System.Windows.Forms.CheckBox
{
    [AllowNull] public override string Text { get => base.Text; set => base.Text = L.T(value); }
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
