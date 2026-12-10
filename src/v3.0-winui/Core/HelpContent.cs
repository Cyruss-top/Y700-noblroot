namespace Y700FlashTool;

internal static class HelpContent
{
    public static string GetGuideText()
    {
        return "  ※ 多机型自动修补版说明：支持联想拯救者 Y700 五代 (TB323FU) 与 Y700 四代 (TB322FC)。首次启动会提示下载运行环境（ADB 为必选；7zr / NDM / KSU APK / ksud修补引擎 / 紫罗兰工具箱按需下载）。\r\n\r\n"
            + "【核心 5 步极简流程】\r\n"
            + "  ① 准备系统包：\r\n"
            + "     • Y700 五代 (TB323FU)：推荐一键下载较稳定的 2.0.12.088 官方包，或导入任意版本五代官方 9008 线刷包。\r\n"
            + "     • Y700 四代 (TB322FC)：请切换左上角机型为四代，导入对应四代官方 9008 线刷包或压缩包（严禁使用五代 088 包，工具会自动拦截）。\r\n"
            + $"     • 联想官方知识库 *_Tool.7z 通用解压密码：{Config.ArchivePassword}（已内置，可按需修改或清空）。\r\n\r\n"
            + "  ② 检查机型：平板开机开 USB 调试并插线，点平板上的【允许】，工具会自动识别 TB323FU / TB322FC 并校验槽位。\r\n\r\n"
            + "  ③ 刷入系统包：保持 USB 调试连接直接点击开始刷入系统包（或按住音量+插长边口进 9008）。若当前系统正是想 Root 的目标版本，可跳过第 ③ 步直接进入第 ④ 步提取修补当前同版本官包的 init_boot。\r\n"
            + "     ※ 刷完整包开机请跳过 WiFi / 账号 / 密码，防自动 OTA 更新！\r\n\r\n"
            + "  ④ 自动提取修补并刷入 Root：\r\n"
            + "     • 对于五代 088 可直接使用内置镜像，或点击【从当前系统包自动提取并修补 KSU 镜像】。\r\n"
            + "     • 对于四代 (TB322FC) 及任意其他系统版本，必须点击【从当前系统包自动提取并修补 KSU 镜像】：程序会自动识别内核 KMI 版本并调用 ksud.exe 修补官包原厂 init_boot.img，然后通过跨 LUN 动态 XML 安全写入活动槽位 init_boot 与 efisp。\r\n"
            + "     • 刷完开机后在本页下方点击安装 KSU 管理器 APK。\r\n\r\n"
            + "  ⑤ 验证与收尾：开机观察屏幕底部已无黄色小字，开 USB 调试点击验证设备状态，并确认 KSU 管理器显示「工作中 / LKM」。\r\n\r\n"
            + "【刷机前必须确认】\r\n"
            + "  1. 严格区分机型：五代用 TB323FU 固件包，四代用 TB322FC 固件包，禁止混刷！\r\n"
            + "  2. 任意新版本免解验证提示：自动提取修补通用所有版本，但高版本系统能否在免解 BL 下通过 efisp 正常开机取决于官方 ABL 引导是否封堵；若遇到卡开机/重启，进 9008 点第 ④ 步【还原官包原厂 init_boot（救回）】即可无损恢复。\r\n"
            + "  3. 平板电量 >= 50%；刷整包会清空数据，提前在系统内退出联想/谷歌账号并取消锁屏密码。\r\n\r\n"
            + "【Root 成功后必须遵守的规矩】\r\n"
            + "  1. 立刻关闭系统自动更新（设置 - 系统更新），OTA 会覆盖 init_boot 导致丢 root！\r\n"
            + "  2. 不要再次刷官方整包，也不要在系统内恢复出厂设置（会清空 /data/adb）。\r\n"
            + "  3. 装 KernelSU 模块前确认支持对应 Android 版本与 arm64 架构。";
    }

    public static string GetRescueText()
    {
        return "【常见故障与一键救砖指引】\r\n\r\n"
            + "1. 刷完整包首启停在 Recovery 并报错：\r\n"
            + "   Can't load Android system. Your data may be corrupt. Reason: fs_mgr_mount_all\r\n"
            + "   → 原因：userdata 与 metadata 分区加密密钥不匹配，与 root 无关，不需要重刷。\r\n"
            + "   → 处理：在 Recovery 用音量键选择 Factory data reset，按电源键确认格式化一次，重启即可正常进系统。\r\n\r\n"
            + "2. 首启进入普通 Recovery 菜单（无上述报错）\r\n"
            + "   → 用音量键选择 Reboot system now，电源键确认重启即可。\r\n\r\n"
            + "3. 刷完 Root 后开不了机 / 反复重启 / 卡开机画面\r\n"
            + "   → 方案 A（推荐无损快速救回）：长按电源+音量- 15 秒强制关机，按住【音量+】插长边口进 9008，在第 ④ 步点击【还原官包原厂 init_boot（救回）】，仅 10 秒恢复原厂引导。\r\n"
            + "   → 方案 B（完整重刷）：在第 ③ 步重刷对应机型的官方整包（请务必核对四代 TB322FC / 五代 TB323FU 与当前版本，注意防回滚限制）。\r\n\r\n"
            + "4. 刷完 Root 开机底部仍然有黄色小字\r\n"
            + "   → 说明 efisp 未写入成功或该机型/版本需专用 efisp；可重跑第 ④ 步确认日志中 efisp 分区映射写入成功。\r\n\r\n"
            + "5. 自动进 9008 失败或电脑不识别 9008（看不到 Qualcomm HS-USB QDLoader 9008）\r\n"
            + "   → 优先在电脑端确认 USB 调试已允许，再次点击【一键进入 9008】按钮重试；\r\n"
            + "   → 点击右上角【环境管理】或下方【打开紫罗兰工具箱】下载并打开工具箱安装高通 9008 驱动，换原装线插平板长边口与电脑后置 USB 口；\r\n"
            + "   → 若平板无法开机或固件拦截软件重启，再采用硬件兜底：关机后按住【音量+】插长边口进入。\r\n\r\n"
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
            + "适用机型与方案特性：\r\n"
            + "  支持机型：联想拯救者 Y700 五代（TB323FU） / Y700 四代（TB322FC）\r\n"
            + "  系统版本：支持自动解析官包 Sahara 参数、提取原厂 init_boot 并调用 ksud 自动修补 KernelSU LKM\r\n"
            + "  方案特性：全程不解锁 Bootloader（flash.locked=1），跨 LUN 动态 XML 写入活动槽位 init_boot + efisp。\r\n\r\n"
            + "免责声明：\r\n"
            + "  本工具仅供个人学习研究使用，禁止商用、倒卖或去除版权信息。\r\n"
            + "  本程序按\"现状\"提供，不附带任何担保；线刷有风险，因使用本程序造成的数据丢失、设备损坏或其他任何后果，由使用者自行承担。";
    }
}
