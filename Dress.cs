using System.Reflection;
using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>
/// One look for lists and buttons in every window. Windows draws them for light windows: glaring headers, black text
/// on disabled buttons, a selection that can hardly be seen. <see cref="Dark.Apply"/> calls this before the window
/// has any controls, so whatever is added later is dressed as well.
/// </summary>
static class Dress
{
    static readonly Color Header = Color.FromArgb(32, 32, 36), Line = Color.FromArgb(58, 58, 65), Edge = Color.FromArgb(70, 70, 78);
    internal static readonly Color Chosen = Color.FromArgb(52, 62, 80);
    static readonly Color ChosenQuiet = Color.FromArgb(44, 48, 57), Off = Color.FromArgb(118, 120, 128), Tick = Color.FromArgb(76, 160, 255);

    public static void Watch(Control root)
    {
        root.ControlAdded += (_, e) => { if (e.Control is { } c) One(c); };
        foreach (Control c in root.Controls) One(c);
    }

    static void One(Control c)
    {
        if (c is ListView l) { List(l); return; }
        if (c is Button { FlatStyle: FlatStyle.Flat } b) { Button(b); return; }
        if (c is ListBox p) { Plain(p); return; }
        if (c is ComboBox or TextBoxBase or UpDownBase) return;
        Watch(c);
    }

    // ------------------------------------------------------------ buttons

    /// <summary>.NET's dark renderer puts a light frame around every flat button, also around those that want none.</summary>
    static void Button(Button b)
    {
        bool over = false, down = false;
        b.MouseEnter += (_, _) => { over = true; b.Invalidate(); };
        b.MouseLeave += (_, _) => { over = down = false; b.Invalidate(); };
        b.MouseDown += (_, _) => { down = true; b.Invalidate(); };
        b.MouseUp += (_, _) => { down = false; b.Invalidate(); };
        b.EnabledChanged += (_, _) => over = down = false;
        b.Paint += (_, e) =>
        {
            var g = e.Graphics;
            var r = b.ClientRectangle;
            var look = b.FlatAppearance;
            var fill = !b.Enabled ? b.BackColor
                : down ? look.MouseDownBackColor.IsEmpty ? ControlPaint.Light(b.BackColor, .15f) : look.MouseDownBackColor
                : over ? look.MouseOverBackColor.IsEmpty ? ControlPaint.Light(b.BackColor, .08f) : look.MouseOverBackColor : b.BackColor;
            using (var back = new SolidBrush(fill)) g.FillRectangle(back, r);
            bool focus = b.Focused && b.Enabled && Keys();
            if (look.BorderSize > 0 || focus)
            {
                using var pen = new Pen(focus ? Tick : look.BorderColor.IsEmpty ? Edge : look.BorderColor);
                g.DrawRectangle(pen, 0, 0, r.Width - 1, r.Height - 1);
            }
            // The chosen page of a menu has a bar at its left edge.
            if (!look.CheckedBackColor.IsEmpty)
                using (var bar = new SolidBrush(look.CheckedBackColor)) g.FillRectangle(bar, 0, 8, 3, r.Height - 16);
            var side = b.TextAlign is ContentAlignment.MiddleLeft or ContentAlignment.TopLeft or ContentAlignment.BottomLeft ? TextFormatFlags.Left
                : b.TextAlign is ContentAlignment.MiddleRight or ContentAlignment.TopRight or ContentAlignment.BottomRight ? TextFormatFlags.Right : TextFormatFlags.HorizontalCenter;
            var text = Rectangle.FromLTRB(r.Left + b.Padding.Left + 3, r.Top + b.Padding.Top, r.Right - b.Padding.Right - 3, r.Bottom - b.Padding.Bottom);
            TextRenderer.DrawText(g, b.Text, b.Font, text, b.Enabled ? b.ForeColor : Off, side | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | (b.UseMnemonic ? 0 : TextFormatFlags.NoPrefix) | TextFormatFlags.HidePrefix);
        };
        // The frame around the chosen button is for people who use the keyboard; Windows says who does.
        bool Keys() => (SendMessageW(b.Handle, 0x129 /* WM_QUERYUISTATE */, 0, 0) & 1) == 0;
    }

    // ------------------------------------------------------------ plain lists

    static void Plain(ListBox l)
    {
        if (l.DrawMode != DrawMode.Normal) return;
        l.DrawMode = DrawMode.OwnerDrawFixed;
        l.ItemHeight = Math.Max(l.ItemHeight, l.Font.Height + 6);
        l.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= l.Items.Count) return;
            bool chosen = (e.State & DrawItemState.Selected) != 0;
            using (var back = new SolidBrush(chosen ? Chosen : l.BackColor)) e.Graphics.FillRectangle(back, e.Bounds);
            TextRenderer.DrawText(e.Graphics, l.GetItemText(l.Items[e.Index]), l.Font, Rectangle.Inflate(e.Bounds, -6, 0), l.ForeColor, Flat);
        };
    }

    // ------------------------------------------------------------ lists

    /// <summary>What a column needs to show its head.</summary>
    internal static int HeadWidth(ListView l, ColumnHeader c) => c.Text.Length == 0 ? 0 : TextRenderer.MeasureText(L.T(c.Text), l.Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 14;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ListView, Action> Fits = new();

    /// <summary>After a list was filled or emptied: it may need a scroll bar now, or none any more.</summary>
    public static void Refit(ListView l) { if (Fits.TryGetValue(l, out var fit)) fit(); }

    static void List(ListView l)
    {
        typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(l, true);
        l.OwnerDraw = true;
        l.DrawColumnHeader += (_, e) => Head(l, e);
        l.DrawItem += (_, e) => e.DrawDefault = l.View != View.Details;
        l.DrawSubItem += (_, e) => Cell(l, e);
        string theme = "";
        bool busy = false, grown = false;
        void Fit()
        {
            // Every change of a width or of the theme can bring or take a scroll bar, which calls this again.
            if (busy || !l.IsHandleCreated) return;
            busy = true;
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    int width = l.ClientSize.Width;
                    if (!l.OwnWidths) Stretch(l);
                    // The theme with dark scroll bars also draws a line down every column to the end of the list, which looks
                    // odd below a few rows. Without scroll bars another one does.
                    const int Bars = 0x300000; // WS_HSCROLL and WS_VSCROLL
                    string want = (GetWindowLongW(l.Handle, -16) & Bars) != 0 ? "DarkMode_Explorer" : "DarkMode_CFD";
                    if (want != theme && Application.IsDarkModeEnabled) SetWindowTheme(l.Handle, theme = want, null);
                    if (l.ClientSize.Width == width) break;
                }
            }
            finally { busy = false; }
        }
        Fits.AddOrUpdate(l, Fit);
        // Twice, for .NET sets its own theme the same way. The window of a list added to an open one is there already.
        void Later() => l.BeginInvoke(() => l.BeginInvoke(() => { theme = ""; Grow(); Heads(); Fit(); }));
        // Windows Forms makes a list larger on a scaled screen, but not its columns.
        void Grow()
        {
            float k = Dark.Grown(l);
            if (grown || l.OwnWidths || k == 1) return;
            grown = true;
            foreach (ColumnHeader c in l.Columns)
            {
                int meant = c.Tag is int own ? own : c.Width; // the last one may have been stretched by now
                c.Tag = null;
                c.Width = (int)(meant * k);
            }
        }
        // The widths are meant for English. Where a head is longer, the column gets the room it needs; the last one is stretched anyway.
        void Heads()
        {
            if (l.OwnWidths) return;
            for (int i = 0; i < l.Columns.Count - 1; i++)
            {
                int need = HeadWidth(l, l.Columns[i]);
                if (l.Columns[i].Width < need) l.Columns[i].Width = need;
            }
        }
        // To a screen with another scaling the window goes along, and again without the columns.
        System.Windows.Forms.Form? home = null;
        void Moved(object? sender, DpiChangedEventArgs e)
        {
            if (l.OwnWidths || e.DeviceDpiOld <= 0 || e.DeviceDpiOld == e.DeviceDpiNew) return;
            // Once the window has its new size.
            l.BeginInvoke(() =>
            {
                foreach (ColumnHeader c in l.Columns)
                {
                    int meant = c.Tag is int own ? own : c.Width;
                    c.Tag = null;
                    c.Width = (int)Math.Round(meant * (e.DeviceDpiNew / (double)e.DeviceDpiOld));
                }
                Fit();
            });
        }
        void Settle() { if (home != null || l.FindForm() is not { } f) return; home = f; f.DpiChanged += Moved; }
        l.Disposed += (_, _) => { if (home != null) home.DpiChanged -= Moved; };
        l.HandleCreated += (_, _) => { Settle(); Later(); };
        Settle();
        if (l.IsHandleCreated) Later();
        l.ClientSizeChanged += (_, _) => Fit(); // a scroll bar that comes or goes changes it too
        l.GotFocus += (_, _) => Repaint(l);
        l.LostFocus += (_, _) => Repaint(l);
    }

    static void Repaint(ListView l) { foreach (int i in l.SelectedIndices) l.RedrawItems(i, i, true); }

    /// <summary>The last column takes the room that is left, so that long texts are not cut off beside an empty strip.</summary>
    static void Stretch(ListView l)
    {
        if (l.View != View.Details || l.Columns.Count == 0 || !l.IsHandleCreated || l.ClientSize.Width < 50) return;
        var last = l.Columns[^1];
        last.Tag ??= last.Width; // no narrower than it was meant to be
        int left = l.ClientSize.Width - l.Columns.Cast<ColumnHeader>().Take(l.Columns.Count - 1).Sum(c => c.Width);
        int least = last.Tag is int meant ? meant : 0;
        // Somewhat narrower is better than a second scroll bar.
        int want = left >= least * 6 / 10 || l.Items.Count == 0 && left > 40 ? left : least; // an empty list needs no scroll bar
        if (last.Width != want) last.Width = want;
    }

    static TextFormatFlags Side(HorizontalAlignment a) => a switch { HorizontalAlignment.Right => TextFormatFlags.Right, HorizontalAlignment.Center => TextFormatFlags.HorizontalCenter, _ => TextFormatFlags.Left };
    const TextFormatFlags Flat = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

    static void Head(ListView l, DrawListViewColumnHeaderEventArgs e)
    {
        using (var back = new SolidBrush(Header)) e.Graphics.FillRectangle(back, e.Bounds);
        using (var line = new Pen(Line))
        {
            e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            if (e.ColumnIndex < l.Columns.Count - 1) e.Graphics.DrawLine(line, e.Bounds.Right - 1, e.Bounds.Top + 5, e.Bounds.Right - 1, e.Bounds.Bottom - 6);
        }
        TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? "", l.Font, Rectangle.Inflate(e.Bounds, -6, 0), Dark.Dim, Flat | Side(e.Header?.TextAlign ?? HorizontalAlignment.Left));
    }

    static void Cell(ListView l, DrawListViewSubItemEventArgs e)
    {
        if (e.Item is not { } item || e.SubItem is not { } sub || e.Header is not { } head) return;
        // The first cell is said to be as wide as the row.
        var r = e.ColumnIndex == 0 ? new Rectangle(e.Bounds.X, e.Bounds.Y, head.Width, e.Bounds.Height) : e.Bounds;
        bool last = e.ColumnIndex == l.Columns.Count - 1;
        bool chosen = item.Selected && (l.Focused || !l.HideSelection);
        using (var back = new SolidBrush(chosen ? l.Focused ? Chosen : ChosenQuiet : l.BackColor)) e.Graphics.FillRectangle(back, r);
        int from = r.X + 6;
        if (e.ColumnIndex == 0 && l.CheckBoxes) from = Box(l, e.Graphics, r, item.Checked);
        var text = Rectangle.FromLTRB(from, r.Top, Math.Max(from, r.Right - (last ? 2 : 6)), r.Bottom);
        TextRenderer.DrawText(e.Graphics, sub.Text, item.UseItemStyleForSubItems ? item.Font : sub.Font, text, item.UseItemStyleForSubItems ? item.ForeColor : sub.ForeColor, Flat | Side(head.TextAlign));
    }

    /// <summary>A box to tick, where Windows expects the click. Returns where the text begins.</summary>
    static int Box(ListView l, Graphics g, Rectangle row, bool on)
    {
        int s = Math.Min(row.Height - 6, l.LogicalToDeviceUnits(13)), x = row.X + 4, y = row.Y + (row.Height - s) / 2;
        var was = g.SmoothingMode;
        using (var fill = new SolidBrush(on ? Tick : Dark.Field)) g.FillRectangle(fill, x, y, s, s);
        using (var edge = new Pen(on ? Tick : Off)) g.DrawRectangle(edge, x, y, s - 1, s - 1);
        if (on)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var pen = new Pen(Dark.Back, s / 7f);
            g.DrawLines(pen, new[] { new PointF(x + s * .22f, y + s * .5f), new PointF(x + s * .42f, y + s * .7f), new PointF(x + s * .78f, y + s * .28f) });
            g.SmoothingMode = was;
        }
        return x + s + 5;
    }

    [DllImport("user32.dll")] static extern nint SendMessageW(IntPtr window, int message, nint a, nint b);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int index);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string? app, string? ids);
}
