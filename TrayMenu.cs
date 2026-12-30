using System.Runtime.InteropServices;

namespace NotchHUD;

/// <summary>
/// The tray menu in the colours of the windows: groups with a name above them, one column for the tick in the accent,
/// shortcuts in one column at the right, round corners where Windows has them.
/// </summary>
sealed class TrayLook : ToolStripProfessionalRenderer
{
    internal static readonly Color Back = Color.FromArgb(26, 26, 31), Border = Color.FromArgb(50, 50, 58), Over = Color.FromArgb(42, 42, 49), Keys = Color.FromArgb(143, 143, 153);

    public TrayLook() : base(new Colours()) { RoundedEdges = false; }

    /// <summary>Puts the look on one menu: the tray menu, and each one that opens at its side.</summary>
    public static void On(ToolStripDropDown menu)
    {
        menu.Renderer = new TrayLook();
        menu.BackColor = Back;
        menu.ForeColor = Dark.Text;
        menu.Font = new Font("Segoe UI", 10f);
        menu.Padding = new Padding(4, 6, 4, 6);
        // One column at the left, for the tick.
        if (menu is ToolStripDropDownMenu m) (m.ShowImageMargin, m.ShowCheckMargin) = (true, false);
        menu.HandleCreated += (_, _) => Round(menu.Handle);
    }

    /// <summary>Windows 11 gives a popup round corners when it is asked; older ones leave it square.</summary>
    static void Round(IntPtr handle)
    {
        int round = 3; // DWMWCP_ROUNDSMALL
        try { DwmSetWindowAttribute(handle, 33, ref round, sizeof(int)); } catch { }
    }

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
    {
        using var b = new SolidBrush(Back);
        e.Graphics.FillRectangle(b, e.AffectedBounds);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        using var p = new Pen(Border);
        e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
    }

    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected || !e.Item.Enabled) return;
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float k = e.Item.Owner?.DeviceDpi / 96f ?? 1;
        using var path = Shapes.Round(new RectangleF(2 * k, 0, e.Item.Width - 4 * k, e.Item.Height), 5 * k);
        using var b = new SolidBrush(Over);
        g.FillPath(b, path);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        // The shortcut is drawn as a second text in the same call; it is quieter.
        bool keys = e.Item is System.Windows.Forms.ToolStripMenuItem m && m.ShortcutKeyDisplayString is { Length: > 0 } s && e.Text == s;
        if (!keys) TextFrom = e.TextRectangle.X;
        e.TextColor = !e.Item.Enabled ? Color.FromArgb(110, 110, 118) : keys ? Keys : Dark.Text;
        if (keys) e.TextFont = new Font("Consolas", 8.5f);
        base.OnRenderItemText(e);
    }

    /// <summary>Where the text of the items begins, for the names of the groups to begin there too.</summary>
    internal static int TextFrom;

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g = e.Graphics;
        var r = e.ImageRectangle;
        float k = e.Item.Owner?.DeviceDpi / 96f ?? 1;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var pen = new Pen(Dark.Accent, 1.8f * k) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round };
        float s = Math.Min(r.Width, r.Height) * .8f, x = r.X + (r.Width - s) / 2, y = r.Y + (r.Height - s) / 2;
        g.DrawLines(pen, new[] { new PointF(x + s * .18f, y + s * .52f), new PointF(x + s * .42f, y + s * .76f), new PointF(x + s * .84f, y + s * .26f) });
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Keys;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var p = new Pen(Dark.Line);
        int y = e.Item.Height / 2;
        e.Graphics.DrawLine(p, 6, y, e.Item.Width - 6, y);
    }

    sealed class Colours : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Back;
        public override Color ImageMarginGradientBegin => Back;
        public override Color ImageMarginGradientMiddle => Back;
        public override Color ImageMarginGradientEnd => Back;
        public override Color MenuBorder => Border;
        public override Color MenuItemBorder => Over;
        public override Color MenuItemSelected => Over;
        public override Color SeparatorDark => Dark.Line;
        public override Color SeparatorLight => Back;
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int what, ref int value, int size);
}

/// <summary>The name of a group in a menu, small and quiet. It cannot be clicked.</summary>
sealed class MenuGroup : ToolStripItem
{
    public MenuGroup(string name) : base(L.T(name).ToUpper(L.Dates), null, (EventHandler?)null) { }

    public override bool CanSelect => false;

    public override Size GetPreferredSize(Size constrainingSize)
    {
        float k = Owner?.DeviceDpi / 96f ?? 1;
        using var f = new Font("Segoe UI Semibold", 7.5f);
        return new Size(TextRenderer.MeasureText(Text, f).Width + (int)(40 * k), (int)(24 * k));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        float k = Owner?.DeviceDpi / 96f ?? 1;
        using var f = new Font("Segoe UI Semibold", 7.5f);
        TextRenderer.DrawText(e.Graphics, Text, f, new Rectangle(TrayLook.TextFrom > 0 ? TrayLook.TextFrom : (int)(33 * k), (int)(6 * k), Width, Height - (int)(6 * k)), Dark.Dim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

/// <summary>The top of the tray menu: the version, and what NotchHUD sees now.</summary>
sealed class MenuHead : ToolStripItem
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Status { get; set; } = "";

    public MenuHead() : base("NotchHUD " + Updater.CurrentText, null, (EventHandler?)null) { }

    public override bool CanSelect => false;

    public override Size GetPreferredSize(Size constrainingSize)
    {
        float k = Owner?.DeviceDpi / 96f ?? 1;
        using var small = new Font("Segoe UI", 8.5f);
        int w = Math.Max(TextRenderer.MeasureText(Text, Font).Width, TextRenderer.MeasureText(Status, small).Width);
        return new Size(w + (int)(64 * k), (int)(50 * k));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float k = Owner?.DeviceDpi / 96f ?? 1;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        float s = 26 * k, y = (Height - s) / 2;
        using (var path = Shapes.Round(new RectangleF(12 * k, y, s, s), 7 * k))
        using (var b = new SolidBrush(Dark.Accent))
            g.FillPath(b, path);
        using var strong = new Font("Segoe UI Semibold", 10f);
        using var small = new Font("Segoe UI", 8.5f);
        int x = (int)(12 * k + s + 10 * k);
        TextRenderer.DrawText(g, Text, strong, new Point(x, (int)(7 * k)), Dark.Text, TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, Status, small, new Rectangle(x, (int)(26 * k), Width - x - 6, (int)(18 * k)), Dark.Dim, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
    }
}
