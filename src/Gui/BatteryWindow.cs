namespace WujieBattery.Gui;

internal sealed class BatteryWindow : Form
{
    private readonly Controller controller;
    private readonly Label status = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly Label firmware = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly Label limit = new() { AutoSize = true, Dock = DockStyle.Fill, ForeColor = Color.FromArgb(0, 93, 91) };
    private readonly Label note = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly NumericUpDown custom = new() { Minimum = 1, Maximum = 100, Width = 60, TextAlign = HorizontalAlignment.Center, AccessibleName = Language.T("自定义充电上限", "Custom charge limit") };
    private readonly CheckBox trayOption = new() { AutoSize = true, Text = Language.T("关闭窗口后留在系统托盘", "Keep running in the notification area") };
    private readonly CheckBox loginOption = new() { AutoSize = true, Text = Language.T("Windows 登录时自动应用上限", "Apply the limit at Windows sign-in") };
    private readonly NotifyIcon tray;
    private readonly FlowLayoutPanel edit = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly FlowLayoutPanel actions = new() { AutoSize = true, Dock = DockStyle.Fill };
    private readonly Button recovery = new() { Text = Language.T("中断恢复", "Recover interrupted change"), AutoSize = true };
    private readonly Button refresh = new() { Text = Language.T("重新读取", "Refresh"), AutoSize = true };
    private readonly ComboBox language = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, AccessibleName = Language.T("语言", "Language")
    };
    private bool hasEc, busy, closing, updatingPreferences;
    internal bool ReloadLanguage { get; private set; }

    internal BatteryWindow(Controller controller)
    {
        this.controller = controller;
        Text = Language.T("无界 14X 电池充电控制", "Wujie 14X Battery Control");
        Font = new Font("Microsoft YaHei UI", 10);
        BackColor = Color.FromArgb(247, 249, 250);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(650, 380);
        MinimumSize = SizeFromClientSize(new Size(620, 350));
        Icon = SystemIcons.Application;

        var layout = new TableLayoutPanel
        {
            ColumnCount = 1, Dock = DockStyle.Fill, Padding = new Padding(22),
            AutoScroll = true, BackColor = BackColor
        };
        Controls.Add(layout);
        limit.Font = new Font(Font.FontFamily, 18, FontStyle.Bold);
        status.Text = Language.T("正在读取电池状态…", "Reading battery status…");
        limit.Text = Language.T("正在读取充电上限…", "Reading the charge limit…");
        Add(layout, limit, 11);
        Add(layout, status, 6);
        Add(layout, firmware, 15);
        foreach (int percent in new[] { 60, 70, 80, 90, 100 })
            edit.Controls.Add(CreateButton($"{percent}%", () => Change(percent)));
        edit.Controls.Add(custom);
        edit.Controls.Add(CreateButton(Language.T("设置上限", "Set limit"), () => Change((int)custom.Value)));
        Add(layout, edit, 9);
        actions.Controls.Add(CreateButton(Language.T("启用限制", "Enable limit"), () => Change((int)custom.Value == 100 ? controller.PreferredLimit : (int)custom.Value)));
        actions.Controls.Add(CreateButton(Language.T("禁用限制", "Disable limit"), () => Change(100)));
        actions.Controls.Add(CreateButton(Language.T("恢复原厂", "Restore factory settings"), () => Change(100, factory: true)));
        recovery.Click += async (_, _) => await Change(100, recover: true);
        actions.Controls.Add(recovery);
        Add(layout, actions, 13);

        var settings = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        settings.Controls.Add(trayOption);
        settings.Controls.Add(loginOption);
        Add(layout, settings, 12);
        var footer = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        refresh.Click += async (_, _) => await RefreshStatus();
        footer.Controls.Add(refresh);
        footer.Controls.Add(CreateButton(Language.T("打开记录", "Open logs"), () =>
        {
            Directory.CreateDirectory(Controller.DataPath);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Controller.DataPath) { UseShellExecute = true });
            return Task.CompletedTask;
        }));
        var languageLabel = new Label { AutoSize = true, Text = Language.T("语言", "Language"), Margin = new Padding(12, 7, 3, 0) };
        footer.Controls.Add(languageLabel);
        language.Items.AddRange(["English", "简体中文"]);
        language.SelectedIndex = Language.Current == Language.Chinese ? 1 : 0;
        language.SelectedIndexChanged += (_, _) => ChangeLanguage();
        footer.Controls.Add(language);
        Add(layout, footer, 8);
        note.MaximumSize = new Size(540, 0);
        Add(layout, note, 0);

        var menu = new ContextMenuStrip();
        menu.Items.Add(Language.T("打开电池充电控制", "Open Battery Control"), null, async (_, _) => await RestoreWindow());
        menu.Items.Add(Language.T("退出", "Exit"), null, (_, _) =>
        {
            if (busy) return;
            closing = true;
            Close();
        });
        tray = new NotifyIcon { Text = Text, Icon = Icon, ContextMenuStrip = menu };
        tray.DoubleClick += async (_, _) => await RestoreWindow();
        trayOption.CheckedChanged += (_, _) => PreferenceChanged(() => controller.SetTray(trayOption.Checked));
        loginOption.CheckedChanged += (_, _) => PreferenceChanged(() =>
            controller.SetLogin(loginOption.Checked ? Environment.ProcessPath : null));
        custom.Value = controller.PreferredLimit;
        UpdatePreferences();
        SetBusy(true);
        Shown += async (_, _) => await RefreshStatus();
        FormClosing += OnFormClosing;
        FormClosed += (_, _) =>
        {
            tray.Dispose();
            menu.Dispose();
        };
    }

    private static void Add(TableLayoutPanel panel, Control control, int gap)
    {
        control.Margin = new Padding(0, 0, 0, gap);
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(control, 0, row);
    }

    private Button CreateButton(string label, Func<Task> action)
    {
        var button = new Button { AutoSize = true, Text = label };
        button.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { note.Text = ex.Message; }
        };
        return button;
    }

    private async Task RestoreWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
        if (!busy) await RefreshStatus();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason != CloseReason.UserClosing) return;
        if (busy) { e.Cancel = true; return; }
        if (closing || !trayOption.Checked) return;
        e.Cancel = true;
        Hide();
    }

    private void PreferenceChanged(Action action)
    {
        if (updatingPreferences) return;
        try { action(); }
        catch (Exception ex)
        {
            note.Text = ex.Message;
            UpdatePreferences();
        }
        tray.Visible = trayOption.Checked;
    }

    private void UpdatePreferences()
    {
        updatingPreferences = true;
        try
        {
            trayOption.Checked = controller.Tray;
            tray.Visible = trayOption.Checked;
            loginOption.Checked = controller.LoginLimit.HasValue;
        }
        finally { updatingPreferences = false; }
    }

    private void SetBusy(bool value)
    {
        busy = value;
        refresh.Enabled = !busy;
        edit.Enabled = !busy && hasEc && !controller.HasPending;
        actions.Enabled = !busy && hasEc;
        foreach (Control control in actions.Controls)
            control.Enabled = control == recovery ? controller.HasPending : !controller.HasPending;
        trayOption.Enabled = !busy;
        loginOption.Enabled = !busy && (hasEc || loginOption.Checked);
        language.Enabled = !busy;
    }

    private void ChangeLanguage()
    {
        string selection = language.SelectedIndex == 1 ? Language.Chinese : Language.English;
        if (busy || selection == Language.Current) return;
        try { Language.Set(selection); }
        catch (Exception ex)
        {
            language.SelectedIndex = Language.Current == Language.Chinese ? 1 : 0;
            note.Text = ex.Message;
            return;
        }

        ReloadLanguage = true;
        closing = true;
        Close();
    }

    private void ShowReading(Reading reading, string? message = null)
    {
        hasEc = reading.Ec is not null;
        status.Text = reading.Battery.Describe();
        firmware.Text = $"{reading.Firmware.Model}  ·  BIOS {reading.Firmware.Bios}  ·  EC {reading.Firmware.Ec}";
        limit.Text = reading.LimitText;
        note.Text = message ?? reading.Error ?? (controller.HasPending ? Language.T("存在中断记录，请先预览恢复。", "An interrupted operation needs recovery. Review the recovery plan first.") :
            Language.T($"上次读取 {reading.Time:HH:mm:ss}。电量和充电状态以 Windows 遥测为准。", $"Last read at {reading.Time:HH:mm:ss}. Battery status is reported by Windows."));
    }

    private async Task RefreshStatus()
    {
        SetBusy(true);
        try { ShowReading(await Task.Run(controller.Status)); }
        catch (Exception ex) { hasEc = false; note.Text = ex.Message; }
        finally { SetBusy(false); }
    }

    private async Task Change(int percent, bool factory = false, bool recover = false)
    {
        SetBusy(true);
        try
        {
            var plan = await Task.Run(() => controller.Preview(percent, factory, recover));
            if (MessageBox.Show(this, plan.Describe() + Language.T("\n\n确认执行这次操作？", "\n\nApply this operation?"), Language.T("审阅 EC 写入预览", "Review EC write preview"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            {
                note.Text = Language.T("已取消。", "Cancelled.");
                return;
            }
            note.Text = Language.T("正在应用并等待 EC 核对…", "Applying the change and waiting for EC readback…");
            ShowReading(await Task.Run(() => controller.Apply(plan.Id)),
                Language.T("EC 读回已核对。请结合 Windows 充电功率确认实际效果。", "EC readback verified. Check Windows charging power to confirm the effect."));
            UpdatePreferences();
        }
        catch (Exception ex)
        {
            try { ShowReading(await Task.Run(controller.Status), ex.Message); }
            catch { hasEc = false; note.Text = ex.Message; }
        }
        finally { SetBusy(false); }
    }
}
