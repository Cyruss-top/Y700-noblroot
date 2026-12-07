# 联想拯救者 Y700 五代 (TB323FU) 免解 BL 一键刷机工具

> **作者**：菠萝味的鱼Z  
> **当前版本**：V1.0.2（极简纯净 WinUI 3 版 · 仅保留简体中文）  
> **GitHub 仓库**：[https://github.com/Cyruss-top/Y700-noblroot](https://github.com/Cyruss-top/Y700-noblroot)

一款面向 **联想拯救者 Y700 五代（`TB323FU`）** 的 **免解锁 Bootloader（全程保持 `flash.locked=1`）** 高通 EDL（9008）自动化线刷 + KernelSU Root + 开机免小字工具，采用原生 **WinUI 3 + Windows 11 设置风格** 界面。

---

## 核心特性

- **原生 Win11 Fluent UI**：基于 Windows App SDK (WinUI 3) 与 Mica 材质打造，支持深色 / 浅色一键切换、高 DPI 自适应缩放、底部可折叠实时日志抽屉与安全操作拦截。
- **五步向导式全流程**：
  1. **准备系统包**：推荐一键唤起 NeatDM 断点续传下载较稳定的 `2.0.12.088` 官方包（9.58 GB），支持自定义解压目录并自动填入官方密码 `FC(fv:SknR` 调用 `7zr` 解压校验；同时支持填入其他系统直链拉起 NDM 下载、或导入本地 `.7z` / `.zip` 压缩包与已解压系统包目录。
  2. **检查机型**：通过 ADB 自动读取 `ro.product.model`、系统版本、BL 状态与活动槽位（`_a` / `_b`），拦截非 `TB323FU` 机型防止刷砖。
  3. **刷入系统包**：支持推荐 `2.0.12.088` 或自定义系统包；支持 ADB 自动重启进入 9008 或电脑端【一键进入 9008】按钮手动触发，自动扫描 Qualcomm HS-USB QDLoader 9008 端口并流式调用 `QSaharaServer` + `fh_loader` 刷入全部分区并切回 `_a` 槽。
  4. **刷入 Root + 自定义 KSU 版本与管理器安装**：同样支持电脑端自动 / 一键进入 9008，支持选择自定义 KSU Root 镜像（`.img`，<= 8 MB）或使用默认内置镜像写入 `init_boot_a` 与 `efisp`；支持在第 4 步直接选择自定义 KSU 管理器 APK 安装到平板（未自定义时默认自动获取 GitHub 官方最新版 `tiann/KernelSU`，离线兜底 `v3.3.1`）。
  5. **验证与收尾**：一键校验系统版本、内核、`/proc/modules` 中 `kernelsu` 加载状态及 `su` 权限，并支持补装 KSU 管理器 APK。
- **自动检查更新与强制更新**：启动时自动检测 GitHub Releases 最新版本（亦可在「关于工具」中手动检查），支持 `[强制更新]` / `[FORCE_UPDATE]` 或 `min_version: X.Y.Z` 强制升级提示与一键下载安装。
- **单安装包分发（极简纯净瘦身版）**：移除全部闭源/大体积第三方外置工具并仅保留简体中文界面，通过 Inno Setup 6 打包为轻量化 Windows 安装程序（`Y700五代免解BL刷机工具_V1.0.2_Setup.exe`）；首次启动弹窗按需从官方源 / GitHub（支持国内镜像加速切换）下载 ADB（必选）、7zr、NDM、KernelSU APK 与紫罗兰工具箱。

---

## 适用范围与注意事项

- **适用机型**：仅限联想拯救者 Y700 五代（`TB323FU`），**禁止用于四代 / 三代或其他机型**。
- **适用系统版本**：无限制（刷机包自带并写入 `ZUXOS_2.0.12.088_260610_PRC` 官方基线）。
- **其他 Root 方案说明**：本方案原理为「`efisp` 开机免小字 + EDL 写 `init_boot_a`」，工具内置已验证稳定的 KernelSU (LKM)；原理上基于官方 `init_boot` 修补且兼容 Android 16 / 6.12 内核的 Magisk / KernelSU 衍生版镜像（<= 8 MB）同样可通过替换镜像刷入。
- **刷前必看**：
  - 刷 088 整包会清空设备全部数据，请提前备份。
  - 刷机前请在平板内退出联想账号 / 谷歌账号并关闭锁屏密码。
  - 若首启停在 Recovery 并报错 `Reason: fs_mgr_mount_all`，在 Recovery 选择 `Factory data reset` 格式化一次即可正常开机。
  - Root 完成后请立即关闭系统自动更新（OTA 会覆盖 `init_boot` 导致 Root 失效）。

---

## 仓库目录说明

```text
├── src/
│   ├── v3.0-winui/            # V1.0.2 原生 WinUI 3 (.NET 8, 极简纯净仅简体中文) 源码
│   └── v2.0/                  # v2.0 WinForms 历史源码归档
├── installer/
│   ├── Y700FlashTool.iss      # Inno Setup 6 中文安装脚本
│   ├── ChineseSimplified.isl  # 简体中文语言包
│   └── build-installer.ps1    # 一键发布与打包脚本
├── 02_root_files/
│   └── rawprogram4.xml        # 仅写入 init_boot_a + efisp 的最小分区描述
├── 03_088_official/           # 官方 088 线刷包下载指引与校验说明
├── 01_Y700五代免解BL刷机工具_v1.2.bat  # 控制台命令行备用脚本
├── 00_先看这里_使用说明.txt   # 用户操作说明书
└── 开发文档_v1.2.md           # 技术原理与分区校验说明
```

> 注：仓库源码不包含大体积第三方二进制工具（`04_tools/`）与镜像文件（`*.img` / `*.efi`）。普通用户请直接前往 GitHub **Releases** 下载打包好的 `Setup.exe` 安装包。

---

## 从源码构建与打包

### 环境要求
- Windows 10 1809+ / Windows 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（8.0.4xx）
- [Inno Setup 6](https://jrsoftware.org/isinfo.php)（仅生成安装包时需要）

### 编译发布 WinUI 3 主程序
```powershell
dotnet publish src\v3.0-winui\Y700FlashTool.WinUI.csproj -c Release -r win-x64 -p:Platform=x64 --self-contained true -o build\stage\app
```

### 一键打包安装程序
在工作区已备齐 `02_root_files/` 核心载荷后执行：
```powershell
pwsh -NoProfile -ExecutionPolicy Bypass -File installer\build-installer.ps1
```
产物输出至：`dist\Y700五代免解BL刷机工具_V1.0.2_Setup.exe`。

---

## 用到的开源项目与第三方工具

本项目开发与运行过程中使用或集成了以下开源项目及第三方工具，特此标注与致谢：

| 项目 / 工具 | 用途 | 开源协议 / 性质 | 项目地址 |
| :--- | :--- | :--- | :--- |
| **Windows App SDK (WinUI 3)** | Windows 11 原生 Fluent UI 与 Mica 材质框架 | MIT License | [microsoft/WindowsAppSDK](https://github.com/microsoft/WindowsAppSDK) |
| **.NET 8 Runtime & SDK** | 应用程序运行时与编译工具链 | MIT License | [dotnet/runtime](https://github.com/dotnet/runtime) |
| **KernelSU** | LKM 内核级 Root 方案与管理器 APK | GPL-3.0 License | [tiann/KernelSU](https://github.com/tiann/KernelSU) |
| **Android SDK Platform-Tools (ADB)** | 设备连接检测、属性读取、Root 状态验证与 APK 安装 | Apache-2.0 License | [Android Platform-Tools](https://developer.android.com/tools/releases/platform-tools) |
| **7-Zip (`7zr`)** | 官方 `.7z` 线刷包后台自动免密解压 | LGPL-2.1 License | [7-zip.org](https://www.7-zip.org/) |
| **Inno Setup** | 打包生成单文件 Windows 安装向导与卸载程序 | Inno Setup License | [jrsoftware.org](https://jrsoftware.org/isinfo.php) |
| **Neat Download Manager (NDM)** | 可选的大体积固件包多线程断点续传下载器 | 免费软件（Freeware） | [neatdownloadmanager.com](https://www.neatdownloadmanager.com/) |

---

## 免责声明

`Copyright (C) 2026 菠萝味的鱼Z  All Rights Reserved.`

本工具仅供个人学习与技术研究使用，禁止商业倒卖或去除版权信息。本程序按“现状”提供，不附带任何明示或暗示担保；线刷与 Root 存在一定风险，使用前请务必确认机型并备份重要数据，因使用本工具造成的任何数据丢失或设备异常由使用者自行承担。
