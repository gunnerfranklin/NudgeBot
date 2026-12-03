namespace FocusNudge;

public sealed class ReminderOverlay : Form
{
    private readonly System.Windows.Forms.Timer closeTimer = new();
    public ReminderOverlay(string task, string reason, AppSettings settings)
    {
        Text = "Nudge Bot";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = settings.ReminderPosition switch
        {
            "Top right" => FormStartPosition.Manual,
            "Top left" => FormStartPosition.Manual,
            "Bottom left" => FormStartPosition.Manual,
            "Bottom right" => FormStartPosition.Manual,
            _ => FormStartPosition.CenterScreen
        };
        TopMost = true; ShowInTaskbar = false; MaximizeBox = false; MinimizeBox = false;
        ClientSize = settings.ReminderStyle == "Minimal" ? new Size(370, 150) : settings.ReminderStyle == "Focus" ? new Size(500, 245) : new Size(440, 205);
        bool light = settings.Theme == "Light";
        BackColor = light ? Color.FromArgb(250, 250, 253) : Color.FromArgb(22, 22, 29);
        var fg = light ? Color.FromArgb(25, 25, 32) : Color.White;
        var muted = light ? Color.FromArgb(95, 95, 110) : Color.FromArgb(180, 174, 199);
        var accent = settings.Accent switch { "Blue" => Color.FromArgb(65,145,255), "Green" => Color.FromArgb(65,190,130), "Red" => Color.FromArgb(235,85,95), "Orange" => Color.FromArgb(245,155,65), _ => Color.FromArgb(151,112,255) };
        Controls.Add(new Panel { BackColor = accent, Dock = DockStyle.Left, Width = settings.ReminderStyle == "Minimal" ? 4 : 6 });
        Controls.Add(new Label { Text = reason.ToUpperInvariant(), ForeColor = muted, Font = new Font("Segoe UI", 8, FontStyle.Bold), AutoSize = true, Location = new Point(25, 20) });
        Controls.Add(new Label { Text = task, ForeColor = fg, Font = new Font("Segoe UI Semibold", settings.ReminderFontSize, FontStyle.Bold), AutoSize = false, Size = new Size(ClientSize.Width - 55, 70), Location = new Point(25, 48) });
        int buttonY = ClientSize.Height - 52;
        int doneX = 22, snoozeX = ClientSize.Width / 2 - 60, dismissX = ClientSize.Width - 142;
        var done = MakeButton("Done", doneX, buttonY, accent, Color.White);
        done.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        var snooze = MakeButton("Snooze 10 min", snoozeX, buttonY, light ? Color.FromArgb(230,230,237) : Color.FromArgb(52,52,63), fg);
        snooze.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        var dismiss = MakeButton("Dismiss", dismissX, buttonY, light ? Color.FromArgb(230,230,237) : Color.FromArgb(52,52,63), fg);
        dismiss.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.AddRange(new Control[] { done, snooze, dismiss });
        if (settings.ReminderSound) System.Media.SystemSounds.Asterisk.Play();
        if (settings.ReminderDuration > 0)
        {
            closeTimer.Interval = settings.ReminderDuration * 1000;
            closeTimer.Tick += (_, _) => { closeTimer.Stop(); Close(); };
            Shown += (_, _) => closeTimer.Start();
            FormClosed += (_, _) => closeTimer.Dispose();
        }
        Shown += (_, _) =>
        {
            if (StartPosition == FormStartPosition.Manual)
            {
                var area = Screen.FromPoint(Cursor.Position).WorkingArea;
                int x = settings.ReminderPosition.Contains("left", StringComparison.OrdinalIgnoreCase) ? area.Left + 18 : area.Right - Width - 18;
                int y = settings.ReminderPosition.StartsWith("Top", StringComparison.OrdinalIgnoreCase) ? area.Top + 18 : area.Bottom - Height - 18;
                Location = new Point(x, y);
            }
        };
    }
    private static Button MakeButton(string text, int x, int y, Color back, Color fore) => new()
    {
        Text = text, Location = new Point(x, y), Size = new Size(120, 36), FlatStyle = FlatStyle.Flat,
        BackColor = back, ForeColor = fore, Font = new Font("Segoe UI Semibold", 9)
    };
}
