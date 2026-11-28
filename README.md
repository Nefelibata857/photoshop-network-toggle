# Photoshop 联网开关

Windows 10 / 11 小工具，用一个按钮阻止或恢复所选 Photoshop 程序的出站网络连接。

## 使用方法

1. 从 [GitHub Releases](../../releases/latest) 下载 `PhotoshopNetworkToggle.exe` 并双击运行。修改 Windows 防火墙规则需要在 UAC 提示中授予管理员权限。
2. 工具启动时会尝试识别正在运行的 Photoshop，或检查 Adobe 默认安装目录。如果未定位到程序，点击「自动搜索」扫描本机固定磁盘，找到第一个匹配的 `Photoshop.exe` 后会填入路径。搜索可以取消。有多个版本或安装在移动硬盘时，可以点击「手动选择…」指定目标版本。
3. 点击「断开联网」。规则会在关闭工具、重启电脑后继续保留。
4. 重新打开工具并点击「恢复联网」，即可移除工具创建的阻止规则。卸载工具前也可用此方法清除规则。

规则仅适用于所选路径的 `Photoshop.exe` 出站流量。Creative Cloud 和其他 Adobe 程序各自的连接由各自的防火墙规则控制。「恢复联网」移除本工具添加的规则，实际联网状态仍取决于系统的其他规则和网络设置。

## 从源码构建

在 Windows 的 PowerShell 中运行 `./build.ps1`，产物为 `dist/PhotoshopNetworkToggle.exe`。构建使用系统自带的 .NET Framework 4.x C# 编译器。
