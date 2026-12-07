namespace Y700FlashTool;

internal static class HelpContent
{
    public static string GetGuideText()
    {
        return "  ※ 极简纯净版说明：首次启动会提示勾选下载运行环境（ADB 为必选，从 Google 官方下载；7zr / NDM / KSU APK / 紫罗兰工具箱按需勾选下载，支持国内镜像加速与官方直链切换）。\r\n\r\n"
            + "【核心 5 步极简流程】\r\n"
            + "  ① 准备系统包：推荐点击一键下载较稳定的 2.0.12.088 官方包（NDM 断点续传）；也支持填写其他系统链接拉起 NDM 下载，或直接导入本地 .7z/.zip 压缩包与已解压系统包目录。\r\n"
            + $"     2.0.12.088 官方包解压密码：{Config.ArchivePassword}（已内置，可按需修改或清空）。\r\n\r\n"
            + "  ② 检查机型：平板开机开 USB 调试并插线，点平板上的【允许】，确认型号为 TB323FU。\r\n\r\n"
            + "  ③ 刷入系统包：保持 USB 调试连接直接点击开始刷入系统包（工具自动发送指令进 9008），或在电脑点击【一键进入 9008】（备用：关机按住音量+插线）→ 耗时约 5-8 分钟。\r\n"
            + "     ※ 刷完开机请跳过 WiFi / 账号 / 密码！推荐 2.0.12.088 稳定版。\r\n\r\n"
            + "  ④ 刷入 Root 与选择 KSU 版本：进系统桌面开启 USB 调试后进入 9008，可选择自定义 KSU 镜像 (.img) 或使用默认内置镜像刷入 init_boot_a + efisp；开机后在本页选择自定义 KSU 管理器 APK 安装到平板（未自定义默认安装 GitHub 最新版，离线兜底 v3.3.1）。\r\n\r\n"
            + "  ⑤ 验证与收尾：开机观察屏幕底部已无黄色小字，开 USB 调试点击验证设备状态，并确认 KSU 管理器已安装（或在此补装）。\r\n\r\n"
            + "【刷机前必须确认】\r\n"
            + "  1. 仅限联想拯救者 Y700 五代（TB323FU），四代/三代等其他机型绝对不可刷！\r\n"
            + "  2. 平板电量 >= 50%；刷 088 会清空全部用户数据，提前备份重要文件。\r\n"
            + "  3. 刷机前在系统里退出联想账号/谷歌账号、取消锁屏密码，防止重置后触发激活锁。\r\n\r\n"
            + "【Root 成功后必须遵守的规矩】\r\n"
            + "  1. 立刻关闭系统自动更新（设置 - 系统更新），OTA 会覆盖 init_boot 导致丢 root！\r\n"
            + "  2. 不要再次刷官方整包，也不要在系统内恢复出厂设置（会清空 /data/adb）。\r\n"
            + "  3. 装 KernelSU 模块前确认支持 Android 16 / arm64。";
    }

    public static string GetRescueText()
    {
        return "【常见故障与一键救砖指引】\r\n\r\n"
            + "1. 刷完 088 首启停在 Recovery 并报错：\r\n"
            + "   Can't load Android system. Your data may be corrupt. Reason: fs_mgr_mount_all\r\n"
            + "   → 原因：userdata 与 metadata 分区加密密钥不匹配，与 root 无关，不需要重刷。\r\n"
            + "   → 处理：在 Recovery 用音量键选择 Factory data reset，按电源键确认格式化一次，重启即可正常进系统。\r\n\r\n"
            + "2. 首启进入普通 Recovery 菜单（无上述报错）\r\n"
            + "   → 用音量键选择 Reboot system now，电源键确认重启即可。\r\n\r\n"
            + "3. 刷完 root 后开不了机 / 反复重启 / 卡开机画面\r\n"
            + "   → 长按电源+音量- 15 秒强制关机，按住【音量+】插线进 9008，回到第 ③ 步重刷 088 官方整包即可完整恢复。\r\n\r\n"
            + "4. 刷完 root 开机底部仍然有黄色小字\r\n"
            + "   → 说明 efisp 未写入成功，再次进入 9008 重跑一次第 ④ 步（刷入 Root）即可。\r\n\r\n"
            + "5. 自动进 9008 失败或电脑不识别 9008（看不到 Qualcomm HS-USB QDLoader 9008）\r\n"
            + "   → 优先在电脑端确认 USB 调试已允许，再次点击【一键进入 9008】按钮重试；\r\n"
            + "   → 点击右上角【环境管理】或下方【打开紫罗兰工具箱】下载并打开工具箱安装高通 9008 驱动，换原装线插平板长边口与电脑后置 USB 口；\r\n"
            + "   → 若平板无法开机或固件拦截软件重启，再采用硬件兜底：关机后按住【音量+】插线进入。\r\n\r\n"
            + "6. 验证提示 su: not found\r\n"
            + "   → 这是 KSU 还未给 Shell 授权，不算失败；装好 KSU管理器 后在「超级用户」中按需授权即可。";
    }

    public static string GetAboutText()
    {
        return $"{Config.AppTitle}  V{Config.Version}\r\n\r\n"
            + $"作者：{Config.Author}\r\n"
            + $"标语：{Config.Slogan}\r\n"
            + $"版权：{Config.Copyright}\r\n"
            + $"GitHub 项目：{Config.GitHubUrl}\r\n\r\n"
            + "适用基线：\r\n"
            + $"  机型 / 型号：联想拯救者 Y700 五代（{Config.ExpectedModel}）\r\n"
            + "  系统版本：无限制\r\n"
            + $"  内核版本：{Config.ExpectedKernel}\r\n"
            + "  方案特性：全程不解锁 Bootloader（flash.locked=1），EDL 刷官方 088 + LKM KernelSU + efisp 开机免小字。\r\n\r\n"
            + "免责声明：\r\n"
            + "  本工具仅供个人学习研究使用，禁止商用、倒卖或去除版权信息。\r\n"
            + "  本程序按\"现状\"提供，不附带任何担保；线刷有风险，因使用本程序造成的数据丢失、设备损坏或其他任何后果，由使用者自行承担。";
    }
}
