namespace NotchHUD;

/// <summary>
/// Everything the learner worked out from earlier sessions, with what each point
/// is based on, so a muted alert or a normal range is never a mystery.
/// </summary>
sealed class LearnedForm : Form
{
    readonly Label _summary;
    readonly ListView _list;

    /// <param name="sample">Sample sessions for a preview; null studies the real history.</param>
    public LearnedForm(bool enabled, List<SessionRecord>? sample = null)
    {
        Dark.Apply(this, "What NotchHUD has learned", new Size(1240, 640));
        MinimumSize = new Size(760, 360);

        _summary = new Label { Dock = DockStyle.Top, Height = 54, Padding = new Padding(14, 12, 0, 0), Font = new Font("Segoe UI Semibold", 11f), Text = "Going through your sessions…", ForeColor = Dark.Dim };
        var foot = new Label
        {
            Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(14, 8, 0, 0), ForeColor = Dark.Dim,
            Text = enabled
                ? "Worked out on this PC from your history, and again after every session. Delete a session in History and what it taught goes too."
                : "Learning is off in Settings → Alerts, so none of this is used at the moment.",
        };
        _list = new ListView
        {
            OwnWidths = true,
            Dock = DockStyle.Fill, View = System.Windows.Forms.View.Details, FullRowSelect = true, ShowItemToolTips = true,
            BackColor = Dark.Back, ForeColor = Dark.Text, BorderStyle = BorderStyle.None, HeaderStyle = ColumnHeaderStyle.Nonclickable,
        };
        _list.Columns.Add("About", 230);
        _list.Columns.Add("What it learned", 500);
        _list.Columns.Add("Based on", 430);
        Controls.Add(_list);
        Controls.Add(foot);
        Controls.Add(_summary);
        _list.BringToFront();
        _list.Resize += (_, _) => Fit();

        if (sample != null) { Show(Learner.Lessons(sample), sample.Count); return; }
        var all = History.Snapshot();
        Load += async (_, _) =>
        {
            try
            {
                var lessons = await Task.Run(() => Learner.StudyNow(all));
                if (!IsDisposed) Show(lessons, all.Count);
            }
            catch (Exception ex)
            {
                Log.Write("Learning failed: " + ex);
                if (!IsDisposed) _summary.Text = "Could not go through the history. Close and open this window to try again; log.txt has the details.";
            }
        };
    }

    void Fit()
    {
        _list.Columns[0].Width = LogicalToDeviceUnits(230);
        int rest = _list.ClientSize.Width - _list.Columns[0].Width;
        _list.Columns[1].Width = rest * 57 / 100;
        _list.Columns[2].Width = rest - _list.Columns[1].Width;
    }

    void Show(List<Lesson> lessons, int sessions)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        string last = "\n";
        foreach (var l in lessons)
        {
            string about = l.Game.Length == 0 ? "This PC" : l.Game;
            _list.Items.Add(new ListViewItem(new[] { about == last ? "" : about, l.Text, l.Basis })
                { ForeColor = l.Level > 0 ? Theme.Warn : Dark.Text, ToolTipText = $"{l.Text}\n{l.Basis}" });
            last = about;
        }
        _list.EndUpdate();
        Fit();
        int cost = lessons.Count(l => l.Level > 0);
        _summary.ForeColor = cost > 0 ? Theme.Warn : Dark.Text;
        _summary.Text = lessons.Count == 0
            ? "Nothing yet. It needs a game played three times, two minutes or longer."
            : $"{lessons.Count} things learned from {sessions} sessions" + (cost > 0 ? $", {cost} worth a look" : "");
    }
}
