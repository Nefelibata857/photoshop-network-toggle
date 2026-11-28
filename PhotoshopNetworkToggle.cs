using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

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
    private readonly Button search = new Button();
    private readonly Button browse = new Button();
    private readonly Button toggle = new Button();
    private string selectedPath;
    private CancellationTokenSource searchCancellation;
    private string searchNotice;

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
            ColumnCount = 3,
            RowCount = 3
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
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
        search.Text = "自动搜索";
        search.AutoSize = true;
        search.Click += Search;
        browse.Text = "手动选择…";
        browse.AutoSize = true;
        browse.Click += Browse;
        toggle.AutoSize = true;
        toggle.Dock = DockStyle.Fill;
        toggle.Margin = new Padding(3, 12, 3, 3);
        toggle.Click += Toggle;
        layout.Controls.Add(status, 0, 0);
        layout.SetColumnSpan(status, 3);
        layout.Controls.Add(path, 0, 1);
        layout.Controls.Add(search, 1, 1);
        layout.Controls.Add(browse, 2, 1);
        layout.Controls.Add(toggle, 0, 2);
        layout.SetColumnSpan(toggle, 3);
        Controls.Add(layout);

        selectedPath = DetectPhotoshop(false);
        RefreshStatus();
        Activated += delegate { RefreshStatus(); };
        FormClosed += delegate
        {
            if (searchCancellation != null)
                searchCancellation.Cancel();
        };
    }

    private static string DetectPhotoshop(bool selectFirst)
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
            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                var programFiles = Environment.GetFolderPath(folder);
                if (programFiles.Length > 0)
                    FindInInstallFolder(Path.Combine(programFiles, "Adobe"), candidates);
            }
        }
        if (candidates.Count == 0)
        {
            const string appPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\Photoshop.exe";
            foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                try
                {
                    using (var key = hive.OpenSubKey(appPath))
                    {
                        var executable = key == null ? null : key.GetValue(null) as string;
                        executable = executable == null ? null : executable.Trim('"');
                        if (IsPhotoshop(executable))
                            candidates.Add(executable);
                    }
                }
                catch (UnauthorizedAccessException) { }
                catch (System.Security.SecurityException) { }
            }
        }
        if (candidates.Count == 0)
        {
            foreach (var root in FixedDriveRoots())
            {
                foreach (var subfolder in new[] { "", "PS", "Adobe", "Photoshop", @"Program Files\Adobe", @"Program Files (x86)\Adobe" })
                    FindInInstallFolder(Path.Combine(root, subfolder), candidates);
            }
        }
        if (candidates.Count == 1 || selectFirst)
        {
            foreach (var candidate in candidates)
                return candidate;
        }
        return null;
    }

    private static IEnumerable<string> FixedDriveRoots()
    {
        foreach (var drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                yield return drive.RootDirectory.FullName;
        }
    }

    private static void FindInInstallFolder(string folder, HashSet<string> candidates)
    {
        var executable = Path.Combine(folder, "Photoshop.exe");
        if (IsPhotoshop(executable))
            candidates.Add(executable);

        try
        {
            foreach (var directory in Directory.EnumerateDirectories(folder, "*Photoshop*"))
            {
                executable = Path.Combine(directory, "Photoshop.exe");
                if (IsPhotoshop(executable))
                    candidates.Add(executable);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static bool IsPhotoshop(string executable)
    {
        return File.Exists(executable) && string.Equals(Path.GetFileName(executable), "Photoshop.exe",
            StringComparison.OrdinalIgnoreCase);
    }

    private static string SearchFixedDrives(CancellationToken cancellation, IProgress<string> progress)
    {
        var detected = DetectPhotoshop(true);
        if (detected != null)
            return detected;

        foreach (var root in FixedDriveRoots())
        {
            cancellation.ThrowIfCancellationRequested();
            progress.Report(root);
            var executable = SearchDirectory(root, cancellation);
            if (executable != null)
                return executable;
        }
        return null;
    }

    private static string SearchDirectory(string root, CancellationToken cancellation)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            cancellation.ThrowIfCancellationRequested();
            var directory = pending.Pop();
            try
            {
                var executable = Path.Combine(directory, "Photoshop.exe");
                if (IsPhotoshop(executable))
                    return executable;

                foreach (var child in Directory.EnumerateDirectories(directory))
                {
                    cancellation.ThrowIfCancellationRequested();
                    try
                    {
                        if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
                            pending.Push(child);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return null;
    }

    private async void Search(object sender, EventArgs e)
    {
        if (searchCancellation != null)
        {
            searchCancellation.Cancel();
            search.Enabled = false;
            return;
        }

        using (var cancellation = new CancellationTokenSource())
        {
            searchCancellation = cancellation;
            search.Text = "取消搜索";
            toggle.Enabled = false;
            status.Text = "正在检查常见安装位置…";
            var progress = new Progress<string>(root =>
            {
                if (searchCancellation == cancellation && !cancellation.IsCancellationRequested)
                    status.Text = "正在扫描 " + root + "，也可以手动选择 Photoshop.exe。";
            });
            try
            {
                var found = await Task.Run(() => SearchFixedDrives(cancellation.Token, progress), cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                if (found != null)
                {
                    selectedPath = found;
                    searchNotice = "已找到 Photoshop，确认路径后即可断开联网。";
                }
                else
                {
                    searchNotice = "未找到 Photoshop.exe，可以手动选择安装位置。";
                }
            }
            catch (OperationCanceledException)
            {
                searchNotice = IsPhotoshop(selectedPath) ? null : "搜索已取消。";
            }
            catch (Exception ex)
            {
                searchNotice = "自动搜索失败。可以手动选择 Photoshop.exe。\r\n" + ex.Message;
            }
            finally
            {
                searchCancellation = null;
                if (!IsDisposed)
                {
                    search.Text = "自动搜索";
                    RefreshStatus();
                }
            }
        }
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
        if (searchCancellation != null)
            return;

        try
        {
            dynamic firewall = Firewall();
            dynamic rule = FindRule(firewall.Rules);
            bool hasRule = rule != null;
            path.Text = hasRule ? (string)rule.ApplicationName : selectedPath ?? "";
            search.Enabled = !hasRule;
            browse.Enabled = !hasRule;
            toggle.Enabled = hasRule || IsPhotoshop(selectedPath);
            toggle.Text = hasRule ? "恢复联网" : "断开联网";
            status.Text = hasRule
                ? ((bool)rule.Enabled ? "已添加出站阻止规则。" : "出站阻止规则已被禁用。")
                : searchNotice ?? (toggle.Enabled ? "工具未封锁 Photoshop 的出站连接。" : "请自动搜索或手动选择 Photoshop.exe。");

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
            search.Enabled = true;
            browse.Enabled = true;
            toggle.Text = "断开联网";
            toggle.Enabled = false;
        }
    }

    private void Browse(object sender, EventArgs e)
    {
        if (searchCancellation != null)
            searchCancellation.Cancel();

        using (var dialog = new OpenFileDialog
        {
            Title = "选择 Photoshop.exe",
            InitialDirectory = IsPhotoshop(selectedPath) ? Path.GetDirectoryName(selectedPath) : "",
            Filter = "Photoshop (Photoshop.exe)|Photoshop.exe",
            CheckFileExists = true
        })
        {
            if (dialog.ShowDialog(this) == DialogResult.OK && IsPhotoshop(dialog.FileName))
            {
                selectedPath = dialog.FileName;
                searchNotice = null;
            }
        }
        RefreshStatus();
    }

    private void Toggle(object sender, EventArgs e)
    {
        searchNotice = null;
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
