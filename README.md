# Photoshop 联网开关

Windows 10 / 11 小工具，用一个按钮阻止或恢复所选 Photoshop 程序的出站网络连接。

## 使用方法

1. 前往 [Windows 下载页](https://photoshop-network-toggle-download.vercel.app/)，登录 GitHub 并完成 Star 校验后下载 `PhotoshopNetworkToggle.exe`。下载链接在当前浏览器内有效两分钟。修改 Windows 防火墙规则需要在 UAC 提示中授予管理员权限。
2. 工具启动时会检查正在运行的 Photoshop、Windows 注册的程序路径，以及各固定磁盘的常见安装目录（包括 `PS` 和 `Adobe`）。点击「自动搜索」会优先使用这些位置中的匹配项，找不到时再逐个扫描固定磁盘。搜索时会显示正在扫描的磁盘，可以取消或点击「手动选择…」指定目标版本。
3. 点击「断开联网」。规则会在关闭工具、重启电脑后继续保留。
4. 重新打开工具并点击「恢复联网」，即可移除工具创建的阻止规则。卸载工具前也可用此方法清除规则。

规则仅适用于所选路径的 `Photoshop.exe` 出站流量。Creative Cloud 和其他 Adobe 程序各自的连接由各自的防火墙规则控制。「恢复联网」移除本工具添加的规则，实际联网状态仍取决于系统的其他规则和网络设置。

## 从源码构建

在 Windows 的 PowerShell 中运行 `./build.ps1`，产物为 `dist/PhotoshopNetworkToggle.exe`。构建使用系统自带的 .NET Framework 4.x C# 编译器。
