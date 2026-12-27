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
