using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        using (var mutex = new System.Threading.Mutex(false, @"Global\PhotoshopNetworkToggle-8D5CF1B2"))
        {
            try
            {
                if (!mutex.WaitOne(0))
                {
                    MessageBox.Show("工具已在运行。", "Photoshop 联网开关");
                    return;
                }
            }
            catch (System.Threading.AbandonedMutexException)
            {
                // An earlier instance exited without releasing the mutex.
            }

            try
            {
                Application.Run(new NetworkForm());
            }
            finally
            {
                mutex.ReleaseMutex();
            }
        }
    }
}

internal sealed class NetworkForm : Form
{
    private const string RuleName = "Photoshop Network Toggle [8D5CF1B2-1F0C-4D71-AFD0-37498E045A0E]";
    private const int AllProfiles = 0x7fffffff;
    private readonly Label status = new Label();
    private readonly TextBox path = new TextBox();
    private readonly Button browse = new Button();
    private readonly Button toggle = new Button();
    private string selectedPath;

    internal NetworkForm()
    {
        Text = "Photoshop 联网开关";
        StartPosition = FormStartPosition.CenterScreen;
        Font = SystemFonts.MessageBoxFont;
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(548, 174);
        MinimumSize = new Size(470, 220);
        MaximizeBox = false;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 2,
            RowCount = 3
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.AccessibleName = "防火墙规则状态";
        path.Dock = DockStyle.Fill;
        path.ReadOnly = true;
        path.AccessibleName = "Photoshop 程序路径";
        browse.Text = "选择程序…";
        browse.AutoSize = true;
        browse.Click += Browse;
        toggle.AutoSize = true;
        toggle.Dock = DockStyle.Fill;
        toggle.Margin = new Padding(3, 12, 3, 3);
        toggle.Click += Toggle;
        layout.Controls.Add(status, 0, 0);
        layout.SetColumnSpan(status, 2);
        layout.Controls.Add(path, 0, 1);
        layout.Controls.Add(browse, 1, 1);
        layout.Controls.Add(toggle, 0, 2);
        layout.SetColumnSpan(toggle, 2);
        Controls.Add(layout);

        selectedPath = DetectPhotoshop();
        RefreshStatus();
        Activated += delegate { RefreshStatus(); };
    }

    private static string DetectPhotoshop()
    {
        var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var process in Process.GetProcessesByName("Photoshop"))
        {
            using (process)
            {
                try
                {
                    var executable = process.MainModule.FileName;
                    if (IsPhotoshop(executable))
                        candidates.Add(executable);
                }
                catch (System.ComponentModel.Win32Exception) { }
                catch (InvalidOperationException) { }
            }
        }
        if (candidates.Count == 0)
        {
            foreach (var folder in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                                           Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            {
                var adobe = Path.Combine(folder, "Adobe");
                if (!Directory.Exists(adobe))
                    continue;
                foreach (var directory in Directory.GetDirectories(adobe, "*Photoshop*"))
                {
                    var executable = Path.Combine(directory, "Photoshop.exe");
                    if (IsPhotoshop(executable))
                        candidates.Add(executable);
                }
            }
        }
        if (candidates.Count == 1)
        {
            foreach (var candidate in candidates)
                return candidate;
        }
        return null;
    }

    private static bool IsPhotoshop(string executable)
    {
        return File.Exists(executable) && string.Equals(Path.GetFileName(executable), "Photoshop.exe",
            StringComparison.OrdinalIgnoreCase);
    }

    private static dynamic Firewall()
    {
        return Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", true));
    }

    private static dynamic FindRule(dynamic rules)
    {
        foreach (dynamic rule in rules)
        {
            if (string.Equals((string)rule.Name, RuleName, StringComparison.Ordinal))
                return rule;
        }
        return null;
    }

    private static dynamic CreateBlockRule(string executable)
    {
        dynamic rule = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule", true));
        rule.Name = RuleName;
        rule.Description = "Blocks outbound connections for the selected Photoshop executable.";
        rule.ApplicationName = executable;
        rule.Profiles = AllProfiles;
        rule.Direction = 2; // NET_FW_RULE_DIR_OUT
        rule.Action = 0; // NET_FW_ACTION_BLOCK
        rule.Enabled = true;
        return rule;
    }

    private void RefreshStatus()
    {
        try
        {
            dynamic firewall = Firewall();
            dynamic rule = FindRule(firewall.Rules);
            bool hasRule = rule != null;
            path.Text = hasRule ? (string)rule.ApplicationName : selectedPath ?? "";
            browse.Enabled = !hasRule;
            toggle.Enabled = hasRule || IsPhotoshop(selectedPath);
            toggle.Text = hasRule ? "恢复联网" : "断开联网";
            status.Text = hasRule
                ? ((bool)rule.Enabled ? "已添加出站阻止规则。" : "出站阻止规则已被禁用。")
                : (toggle.Enabled ? "工具未封锁 Photoshop 的出站连接。" : "请选择要控制的 Photoshop.exe。");

            if (hasRule && (bool)rule.Enabled)
            {
                int activeProfiles = firewall.CurrentProfileTypes;
                foreach (int profile in new[] { 1, 2, 4 })
                {
                    if ((activeProfiles & profile) != 0 && !(bool)firewall.FirewallEnabled[profile])
                    {
                        status.Text += "\r\n当前有活动的防火墙配置文件处于关闭状态，规则可能未生效。";
                        break;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            status.Text = "无法读取 Windows 防火墙状态。\r\n" + ex.Message;
            toggle.Text = "断开联网";
            toggle.Enabled = false;
        }
    }

    private void Browse(object sender, EventArgs e)
    {
        using (var dialog = new OpenFileDialog
        {
            Title = "选择 Photoshop.exe",
            Filter = "Photoshop (Photoshop.exe)|Photoshop.exe",
            CheckFileExists = true
        })
        {
            if (dialog.ShowDialog(this) == DialogResult.OK && IsPhotoshop(dialog.FileName))
                selectedPath = dialog.FileName;
        }
        RefreshStatus();
    }

    private void Toggle(object sender, EventArgs e)
    {
        try
        {
            dynamic firewall = Firewall();
            dynamic rules = firewall.Rules;
            dynamic existing = FindRule(rules);
            if (existing != null)
            {
                selectedPath = (string)existing.ApplicationName;
                rules.Remove(RuleName);
            }
            else
            {
                if (!IsPhotoshop(selectedPath))
                    throw new InvalidOperationException("找不到 Photoshop.exe，请重新选择。");

                dynamic rule = CreateBlockRule(selectedPath);
                rules.Add(rule);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "无法更新防火墙规则", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        RefreshStatus();
    }
}
