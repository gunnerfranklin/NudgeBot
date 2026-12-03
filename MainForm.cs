using System.Runtime.InteropServices;

namespace FocusNudge;

public sealed class MainForm : Form
{
    [StructLayout(LayoutKind.Sequential)] private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }

    private readonly AppSettings settings = SettingsStore.Load();
    private readonly NotifyIcon tray = new();
    private readonly System.Windows.Forms.Timer watcher = new() { Interval = 1000 };
    private readonly ListBox taskList = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private readonly TextBox taskInput = new() { PlaceholderText = "Add a task…" };
    private readonly NumericUpDown idleInput = new() { Minimum = 10, Maximum = 3600, Width = 110 };
    private readonly NumericUpDown cooldownInput = new() { Minimum = 1, Maximum = 180, Width = 110 };
    private readonly NumericUpDown maxInput = new() { Minimum = 1, Maximum = 60, Width = 110 };
    private readonly NumericUpDown durationInput = new() { Minimum = 2, Maximum = 60, Width = 110 };
    private readonly NumericUpDown fontInput = new() { Minimum = 11, Maximum = 30, Width = 110 };
    private readonly CheckBox idleCheck = new() { Text = "Remind me after mouse and keyboard inactivity", AutoSize = true };
    private readonly CheckBox fullCheck = new() { Text = "Remind me when a full-screen app opens", AutoSize = true };
    private readonly CheckBox soundCheck = new() { Text = "Play a sound with reminders", AutoSize = true };
    private readonly ComboBox themeBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly ComboBox accentBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly ComboBox styleBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly ComboBox positionBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 180 };
    private readonly Label taskCount = new() { AutoSize = true };
    private readonly Label status = new() { AutoSize = true };
    private readonly Panel content = new() { Dock = DockStyle.Fill, Padding = new Padding(28) };
    private readonly Panel sidebar = new() { Dock = DockStyle.Left, Width = 205, Padding = new Padding(15) };
    private Color baseBack = Color.FromArgb(12, 12, 15);
    private Color panelBack = Color.FromArgb(23, 23, 29);
    private Color textMain = Color.FromArgb(241, 241, 246);
    private Color textMuted = Color.FromArgb(153, 153, 166);
    private Color inputBack = Color.FromArgb(35, 35, 43);
    private Color sidebarBack = Color.FromArgb(17, 17, 22);
    private PictureBox? logoView;
    private Label? brandTitle;
    private Label? runningLabel;
    private Color accent = Color.FromArgb(151, 112, 255);
    private DateTime lastReminder = DateTime.MinValue;
    private readonly Queue<DateTime> recentReminders = new();
    private bool idleEpisodeTriggered, wasFullscreen, showingReminder;

    public MainForm()
    {
        Text = "Nudge Bot";
        MinimumSize = new Size(820, 650);
        Size = new Size(1050, 760);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        BuildShell();
        LoadSettingsIntoUi();
        ApplyTheme();

        tray.Text = "Nudge Bot is running";
        tray.Icon = SystemIcons.Information;
        tray.Visible = true;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Nudge Bot", null, (_, _) => RestoreWindow());
        menu.Items.Add("Exit", null, (_, _) => ExitApp());
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => RestoreWindow();

        watcher.Tick += (_, _) => CheckTriggers();
        watcher.Start();
        FormClosing += (_, e) => { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        ShowDashboard();
    }

    private void BuildShell()
    {
        BackColor = baseBack;
        Controls.Add(content);
        Controls.Add(sidebar);

        var brand = new Panel { Dock = DockStyle.Top, Height = 145, BackColor = sidebarBack };
        var logoPath = Path.Combine(AppContext.BaseDirectory, "logo-white.png");
        if (File.Exists(logoPath))
        {
            logoView = new PictureBox { Image = LoadLogo(logoPath), SizeMode = PictureBoxSizeMode.Zoom, Location = new Point(7, 5), Size = new Size(160, 100), BackColor = Color.Transparent };
            brand.Controls.Add(logoView);
        }
        brandTitle = new Label { Text = "NUDGE BOT", ForeColor = textMain, Font = new Font("Segoe UI Semibold", 13), AutoSize = true, Location = new Point(12, 108) };
        brand.Controls.Add(brandTitle);
        sidebar.Controls.Add(brand);

        var nav = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 190, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = sidebarBack };
        sidebar.Controls.Add(nav);
        AddNav(nav, "Overview", ShowDashboard);
        AddNav(nav, "My tasks", ShowTasks);
        AddNav(nav, "Settings", ShowSettings);

        runningLabel = new Label { Text = "RUNNING IN BACKGROUND", ForeColor = Color.FromArgb(105, 190, 143), Font = new Font("Segoe UI", 8, FontStyle.Bold), Dock = DockStyle.Bottom, Height = 35, TextAlign = ContentAlignment.MiddleLeft };
        sidebar.Controls.Add(runningLabel);
    }

    private void AddNav(FlowLayoutPanel nav, string label, Action action)
    {
        var b = new Button { Text = "   " + label, Width = 172, Height = 43, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, BackColor = Color.Transparent, ForeColor = textMuted, Font = new Font("Segoe UI Semibold", 10), Margin = new Padding(0, 3, 0, 5), Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (_, _) => action();
        nav.Controls.Add(b);
    }

    private Label Heading(string title, string subtitle) => new()
    {
        Text = title + Environment.NewLine + subtitle, AutoSize = true, ForeColor = textMain, BackColor = baseBack,
        Font = new Font("Segoe UI", 20, FontStyle.Bold), Padding = new Padding(0, 0, 0, 22)
    };

    private Panel Card(string title, string description = "")
    {
        var p = new Panel { BackColor = panelBack, Padding = new Padding(20), Margin = new Padding(0, 0, 0, 16), Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Tag = "nudge-card" };
        var label = new Label { Text = title, ForeColor = textMain, BackColor = Color.Transparent, Font = new Font("Segoe UI Semibold", 11), AutoSize = true, Location = new Point(20, 17) };
        p.Controls.Add(label);
        if (!string.IsNullOrWhiteSpace(description))
            p.Controls.Add(new Label { Text = description, ForeColor = textMuted, BackColor = Color.Transparent, Font = new Font("Segoe UI", 9), AutoSize = true, Location = new Point(20, 43) });
        return p;
    }

    private void SetPage(Control page)
    {
        content.BackColor = baseBack;
        page.BackColor = baseBack;
        content.Controls.Clear();
        // Explicitly color the page root: WinForms Panels default to SystemColors.Control,
        // which was creating the mismatched rectangle behind the page heading.
        page.BackColor = baseBack;
        page.Dock = DockStyle.Fill;
        content.Controls.Add(page);
        ApplyControlTheme(page);
    }

    private void ShowDashboard()
    {
        var page = new Panel { AutoScroll = true, BackColor = baseBack };
        page.Controls.Add(Heading("Welcome back.", "A little nudge toward what matters."));
        var cards = new FlowLayoutPanel { Location = new Point(0, 100), Height = 115, Dock = DockStyle.Top, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = baseBack };
        cards.Controls.Add(MetricCard("TASKS IN YOUR LIST", settings.Tasks.Count.ToString()));
        cards.Controls.Add(MetricCard("REMINDER TRIGGERS", ((settings.RemindOnIdle ? 1 : 0) + (settings.RemindOnFullscreen ? 1 : 0)).ToString()));
        cards.Controls.Add(MetricCard("REMINDER LIMIT", settings.MaxPerHour + " / hour"));
        page.Controls.Add(cards);
        var intro = Card("Your focus, your rules", "Nudge Bot quietly watches for the moments you choose.");
        intro.Location = new Point(0, 240); intro.Width = 700; intro.Height = 110;
        var openSettings = ActionButton("Customize settings", (_, _) => ShowSettings());
        openSettings.Location = new Point(20, 68); intro.Controls.Add(openSettings);
        page.Controls.Add(intro);
        var recent = Card("Quick status", settings.Tasks.Count == 0 ? "No tasks yet. Add your first reminder in My tasks." : "You're all set. Your reminders are active in the background.");
        recent.Location = new Point(0, 365); recent.Width = 700; recent.Height = 90;
        page.Controls.Add(recent);
        SetPage(page);
    }

    private Control MetricCard(string caption, string value)
    {
        var p = new Panel { BackColor = panelBack, Size = new Size(205, 95), Margin = new Padding(0, 0, 12, 0) };
        p.Controls.Add(new Label { Text = caption, ForeColor = textMuted, Font = new Font("Segoe UI", 8, FontStyle.Bold), AutoSize = true, Location = new Point(15, 15) });
        p.Controls.Add(new Label { Text = value, ForeColor = accent, Font = new Font("Segoe UI", 22, FontStyle.Bold), AutoSize = true, Location = new Point(15, 38) });
        return p;
    }

    private void ShowTasks()
    {
        var page = new Panel { AutoScroll = true, BackColor = baseBack };
        page.Controls.Add(Heading("My tasks", "Choose what Nudge Bot should keep bringing back to mind."));
        var card = Card("YOUR REMINDER LIST", "Mark a task done from a reminder, or remove it here.");
        card.Location = new Point(0, 100); card.Width = 720; card.Height = 380;
        taskList.Location = new Point(20, 75); taskList.Size = new Size(660, 220);
        taskList.BackColor = Color.FromArgb(17, 17, 22); taskList.ForeColor = textMain; taskList.BorderStyle = BorderStyle.None;
        card.Controls.Add(taskList);
        taskCount.Text = settings.Tasks.Count + " active tasks"; taskCount.ForeColor = textMuted; taskCount.Location = new Point(20, 305);
        card.Controls.Add(taskCount);
        taskInput.Location = new Point(20, 340); taskInput.Size = new Size(500, 36); StyleInput(taskInput);
        card.Controls.Add(taskInput);
        var add = ActionButton("Add task", (_, _) => AddTask()); add.Location = new Point(535, 340); card.Controls.Add(add);
        var remove = GhostButton("Remove selected", (_, _) => { if (taskList.SelectedIndex >= 0) { settings.Tasks.RemoveAt(taskList.SelectedIndex); RefreshTasks(); Save(); ShowTasks(); } });
        remove.Location = new Point(20, 415); card.Controls.Add(remove);
        page.Controls.Add(card);
        SetPage(page);
    }

    private void ShowSettings()
    {
        var page = new Panel { AutoScroll = true, BackColor = baseBack };
        page.Controls.Add(Heading("Settings", "Make Nudge Bot feel and behave exactly how you want."));
        var y = 105;
        var appearance = Card("APPEARANCE", "Personalize the app and the reminder popup.");
        appearance.SetBounds(0, y, 720, 255);
        AddSettingRow(appearance, "App theme", themeBox, new[] { "Midnight", "Stealth", "Light" }, 75);
        AddSettingRow(appearance, "Accent color", accentBox, new[] { "Purple", "Blue", "Green", "Red", "Orange" }, 125);
        AddSettingRow(appearance, "Reminder design", styleBox, new[] { "Modern", "Minimal", "Focus" }, 175);
        AddSettingRow(appearance, "Popup position", positionBox, new[] { "Bottom right", "Bottom left", "Top right", "Top left", "Center" }, 225);
        page.Controls.Add(appearance);

        y += 275;
        var reminder = Card("REMINDER CUSTOMIZATION", "Control how your reminders look and how long they stay visible.");
        reminder.SetBounds(0, y, 720, 210);
        AddNumericRow(reminder, "Visible duration (seconds)", durationInput, 75);
        AddNumericRow(reminder, "Reminder font size", fontInput, 125);
        soundCheck.Location = new Point(20, 180); soundCheck.ForeColor = textMain; reminder.Controls.Add(soundCheck);
        page.Controls.Add(reminder);

        y += 230;
        var triggers = Card("WHEN NUDGE BOT SHOULD INTERRUPT", "Set the moments that trigger a reminder.");
        triggers.SetBounds(0, y, 720, 260);
        idleCheck.Location = new Point(20, 75); idleCheck.ForeColor = textMain; triggers.Controls.Add(idleCheck);
        AddNumericRow(triggers, "Idle threshold (seconds)", idleInput, 115);
        fullCheck.Location = new Point(20, 165); fullCheck.ForeColor = textMain; triggers.Controls.Add(fullCheck);
        AddNumericRow(triggers, "Minimum time between reminders (minutes)", cooldownInput, 205);
        page.Controls.Add(triggers);

        y += 280;
        var limits = Card("REMINDER LIMITS", "Keep notifications helpful instead of overwhelming.");
        limits.SetBounds(0, y, 720, 135);
        AddNumericRow(limits, "Maximum reminders per hour", maxInput, 75);
        page.Controls.Add(limits);

        y += 155;
        var actions = new FlowLayoutPanel { Location = new Point(0, y), Size = new Size(700, 50) };
        actions.Controls.Add(ActionButton("Save settings", (_, _) => { Save(); ApplyTheme(); ShowSettings(); }));
        actions.Controls.Add(GhostButton("Preview reminder", (_, _) => PreviewReminder()));
        page.Controls.Add(actions);
        SetPage(page);

        themeBox.SelectedItem = settings.Theme; accentBox.SelectedItem = settings.Accent;
        styleBox.SelectedItem = settings.ReminderStyle; positionBox.SelectedItem = settings.ReminderPosition;
        durationInput.Value = Math.Clamp(settings.ReminderDuration, 2, 60);
        fontInput.Value = Math.Clamp(settings.ReminderFontSize, 11, 30);
        idleInput.Value = Math.Clamp(settings.IdleSeconds, 10, 3600);
        cooldownInput.Value = Math.Clamp(settings.CooldownMinutes, 1, 180);
        maxInput.Value = Math.Clamp(settings.MaxPerHour, 1, 60);
        idleCheck.Checked = settings.RemindOnIdle; fullCheck.Checked = settings.RemindOnFullscreen; soundCheck.Checked = settings.ReminderSound;

        themeBox.SelectedIndexChanged -= ThemeChanged;
        themeBox.SelectedIndexChanged += ThemeChanged;
        accentBox.SelectedIndexChanged -= AccentChanged;
        accentBox.SelectedIndexChanged += AccentChanged;
    }

    private void AddSettingRow(Control parent, string label, ComboBox box, string[] options, int top)
    {
        box.Items.Clear(); box.Items.AddRange(options); box.SelectedItem = box.Items.Contains(box.Text) ? box.Text : options[0];
        box.Location = new Point(500, top); box.ForeColor = textMain; box.BackColor = inputBack;
        parent.Controls.Add(box);
        parent.Controls.Add(new Label { Text = label, ForeColor = textMain, AutoSize = true, Location = new Point(20, top + 5) });
    }
    private void AddNumericRow(Control parent, string label, NumericUpDown input, int top)
    {
        input.Location = new Point(535, top); input.BackColor = inputBack; input.ForeColor = textMain;
        parent.Controls.Add(input);
        parent.Controls.Add(new Label { Text = label, ForeColor = textMain, AutoSize = true, Location = new Point(20, top + 5) });
    }

    private Button ActionButton(string text, EventHandler click)
    {
        var b = new Button { Text = text, Size = new Size(155, 38), FlatStyle = FlatStyle.Flat, BackColor = accent, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9), Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0; b.Click += click; return b;
    }
    private Button GhostButton(string text, EventHandler click)
    {
        var b = new Button { Text = text, Size = new Size(155, 38), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(39, 39, 47), ForeColor = textMain, Font = new Font("Segoe UI", 9), Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = Color.FromArgb(60, 60, 70); b.Click += click; return b;
    }
    private void StyleInput(TextBox box) { box.BackColor = inputBack; box.ForeColor = textMain; box.BorderStyle = BorderStyle.FixedSingle; box.Font = new Font("Segoe UI", 10); }

    private void LoadSettingsIntoUi()
    {
        RefreshTasks();
        themeBox.SelectedItem = settings.Theme; accentBox.SelectedItem = settings.Accent;
        idleInput.Value = Math.Clamp(settings.IdleSeconds, 10, 3600);
        cooldownInput.Value = Math.Clamp(settings.CooldownMinutes, 1, 180);
        maxInput.Value = Math.Clamp(settings.MaxPerHour, 1, 60);
        durationInput.Value = Math.Clamp(settings.ReminderDuration, 2, 60);
        fontInput.Value = Math.Clamp(settings.ReminderFontSize, 11, 30);
        idleCheck.Checked = settings.RemindOnIdle; fullCheck.Checked = settings.RemindOnFullscreen; soundCheck.Checked = settings.ReminderSound;
    }

    private void ThemeChanged(object? sender, EventArgs e)
    {
        if (themeBox.SelectedItem == null) return;
        settings.Theme = themeBox.Text;
        ApplyTheme();
        SettingsStore.Save(settings);
    }

    private void AccentChanged(object? sender, EventArgs e)
    {
        if (accentBox.SelectedItem == null) return;
        settings.Accent = accentBox.Text;
        ApplyTheme();
        SettingsStore.Save(settings);
    }

    private static Image LoadLogo(string path)
    {
        using var source = Image.FromFile(path);
        return new Bitmap(source);
    }

    private void ApplyTheme()
    {
        accent = settings.Accent switch
        {
            "Blue" => Color.FromArgb(65, 145, 255),
            "Green" => Color.FromArgb(45, 180, 120),
            "Red" => Color.FromArgb(230, 75, 90),
            "Orange" => Color.FromArgb(235, 140, 45),
            _ => Color.FromArgb(151, 112, 255)
        };

        bool light = settings.Theme == "Light";
        bool stealth = settings.Theme == "Stealth";
        baseBack = light ? Color.FromArgb(245, 246, 250) : Color.FromArgb(9, 9, 11);
        panelBack = light ? Color.White : stealth ? Color.FromArgb(19, 20, 23) : Color.FromArgb(23, 23, 29);
        sidebarBack = light ? Color.FromArgb(235, 237, 243) : Color.FromArgb(15, 15, 19);
        inputBack = light ? Color.FromArgb(239, 240, 245) : Color.FromArgb(32, 32, 39);
        textMain = light ? Color.FromArgb(28, 29, 36) : Color.FromArgb(242, 242, 247);
        textMuted = light ? Color.FromArgb(105, 107, 119) : Color.FromArgb(157, 157, 171);

        BackColor = baseBack;
        sidebar.BackColor = sidebarBack;
        content.BackColor = baseBack;
        if (brandTitle != null) brandTitle.ForeColor = textMain;
        if (logoView != null)
        {
            var file = Path.Combine(AppContext.BaseDirectory, light ? "logo-black.png" : "logo-white.png");
            if (File.Exists(file))
            {
                var old = logoView.Image;
                logoView.Image = LoadLogo(file);
                old?.Dispose();
            }
        }
        if (runningLabel != null) runningLabel.ForeColor = light ? Color.FromArgb(35, 135, 90) : Color.FromArgb(105, 190, 143);
        ApplyControlTheme(this);
        SettingsStore.Save(settings);
    }

    private void ApplyControlTheme(Control root)
    {
        bool light = settings.Theme == "Light";
        foreach (Control c in root.Controls)
        {
            // Every non-card container uses the exact page/sidebar surface color.
            // This prevents WinForms default SystemColors.Control gray/white patches.
            if (c is Panel panel)
            {
                if (panel.Tag as string == "nudge-card") panel.BackColor = panelBack;
                else if (panel == sidebar || panel.Parent == sidebar) panel.BackColor = sidebarBack;
                else if (panel == content || panel.Dock == DockStyle.Fill || panel.AutoScroll) panel.BackColor = baseBack;
                else panel.BackColor = panel.Parent?.BackColor ?? baseBack;
            }
            else if (c is FlowLayoutPanel flow)
            {
                flow.BackColor = flow.Parent?.BackColor ?? baseBack;
            }
            else if (c is TableLayoutPanel table)
            {
                table.BackColor = table.Parent?.BackColor ?? baseBack;
            }

            if (c is Label label)
            {
                // Use a solid color matching the immediate parent instead of
                // WinForms transparent-label painting, which can show a stale surface.
                label.BackColor = label.Parent?.BackColor ?? baseBack;
                if (label == runningLabel) { }
                else if (label == brandTitle) label.ForeColor = textMain;
                else if (label.Text.StartsWith("RUNNING IN BACKGROUND")) { }
                else if (label.Text.Contains("TASKS IN YOUR LIST") || label.Text.Contains("REMINDER TRIGGERS") || label.Text.Contains("REMINDER LIMIT")) label.ForeColor = textMuted;
                else if (label.Font.Size >= 20) label.ForeColor = accent;
                else if (label.Font.Size <= 9) label.ForeColor = textMuted;
                else label.ForeColor = textMain;
            }
            else if (c is ListBox list)
            {
                list.BackColor = inputBack; list.ForeColor = textMain;
            }
            else if (c is TextBox text)
            {
                text.BackColor = inputBack; text.ForeColor = textMain;
            }
            else if (c is ComboBox combo)
            {
                combo.BackColor = inputBack; combo.ForeColor = textMain;
            }
            else if (c is NumericUpDown numeric)
            {
                numeric.BackColor = inputBack; numeric.ForeColor = textMain;
            }
            else if (c is CheckBox check)
            {
                check.ForeColor = textMain; check.BackColor = c.Parent?.BackColor ?? baseBack;
            }
            else if (c is Button button)
            {
                if (button.Text == "Add task" || button.Text == "Customize settings" || button.Text == "Save settings")
                {
                    button.BackColor = accent; button.ForeColor = Color.White;
                }
                else
                {
                    button.BackColor = light ? Color.FromArgb(225, 227, 235) : Color.FromArgb(39, 39, 47);
                    button.ForeColor = textMain;
                }
            }
            ApplyControlTheme(c);
        }
    }

    private void PreviewReminder()
    {
        Save();
        using var overlay = new ReminderOverlay(settings.Tasks.FirstOrDefault() ?? "Take a moment to work on your priority.", "THIS IS YOUR REMINDER PREVIEW", settings);
        overlay.ShowDialog(this);
    }

    private void AddTask()
    {
        var value = taskInput.Text.Trim();
        if (value.Length == 0) return;
        if (!settings.Tasks.Contains(value, StringComparer.OrdinalIgnoreCase)) settings.Tasks.Add(value);
        taskInput.Clear(); RefreshTasks(); Save(); ShowTasks();
    }
    private void RefreshTasks()
    {
        taskList.Items.Clear(); foreach (var task in settings.Tasks) taskList.Items.Add(task);
        taskCount.Text = settings.Tasks.Count + " active tasks";
    }
    private void Save()
    {
        settings.IdleSeconds = (int)idleInput.Value; settings.CooldownMinutes = (int)cooldownInput.Value; settings.MaxPerHour = (int)maxInput.Value;
        settings.ReminderDuration = (int)durationInput.Value; settings.ReminderFontSize = (int)fontInput.Value;
        settings.RemindOnIdle = idleCheck.Checked; settings.RemindOnFullscreen = fullCheck.Checked; settings.ReminderSound = soundCheck.Checked;
        if (themeBox.SelectedItem != null) settings.Theme = themeBox.Text;
        if (accentBox.SelectedItem != null) settings.Accent = accentBox.Text;
        if (styleBox.SelectedItem != null) settings.ReminderStyle = styleBox.Text;
        if (positionBox.SelectedItem != null) settings.ReminderPosition = positionBox.Text;
        SettingsStore.Save(settings);
    }

    private void CheckTriggers()
    {
        if (settings.Tasks.Count == 0 || showingReminder) return;
        var idle = GetIdleSeconds() >= settings.IdleSeconds;
        var fullscreen = IsFullscreenAppActive();
        bool triggerIdle = settings.RemindOnIdle && idle && !idleEpisodeTriggered;
        bool triggerFullscreen = settings.RemindOnFullscreen && fullscreen && !wasFullscreen;
        if (!idle) idleEpisodeTriggered = false;
        if (triggerIdle) idleEpisodeTriggered = true;
        wasFullscreen = fullscreen;
        if ((triggerIdle || triggerFullscreen) && CanRemind()) ShowReminder(triggerFullscreen ? "You opened a full-screen app" : "You've been idle for a bit");
    }
    private static double GetIdleSeconds()
    {
        var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        if (!GetLastInputInfo(ref info)) return 0;
        return unchecked((uint)Environment.TickCount - info.dwTime) / 1000.0;
    }
    private static bool IsFullscreenAppActive()
    {
        var handle = GetForegroundWindow();
        if (handle == IntPtr.Zero || !GetWindowRect(handle, out var rect)) return false;
        var screen = Screen.FromHandle(handle).Bounds;
        return rect.Left <= screen.Left + 1 && rect.Top <= screen.Top + 1 && rect.Right >= screen.Right - 1 && rect.Bottom >= screen.Bottom - 1;
    }
    private bool CanRemind()
    {
        var now = DateTime.Now;
        while (recentReminders.Count > 0 && now - recentReminders.Peek() > TimeSpan.FromHours(1)) recentReminders.Dequeue();
        return now - lastReminder >= TimeSpan.FromMinutes(settings.CooldownMinutes) && recentReminders.Count < settings.MaxPerHour;
    }
    private void ShowReminder(string reason)
    {
        if (settings.Tasks.Count == 0) return;
        lastReminder = DateTime.Now; recentReminders.Enqueue(lastReminder); showingReminder = true;
        var task = settings.Tasks[Random.Shared.Next(settings.Tasks.Count)];
        using var overlay = new ReminderOverlay(task, reason, settings);
        var result = overlay.ShowDialog();
        if (result == DialogResult.OK) { settings.Tasks.Remove(task); RefreshTasks(); Save(); }
        showingReminder = false;
    }
    private void RestoreWindow() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    private void ExitApp() { watcher.Stop(); tray.Visible = false; tray.Dispose(); Environment.Exit(0); }
}
