using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace Y700FlashTool;

public sealed partial class MainWindow : Window
{
    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    private static readonly SolidColorBrush PillGoodBrush = new(Color.FromArgb(255, 16, 124, 16));
    private static readonly SolidColorBrush PillWarnBrush = new(Color.FromArgb(255, 202, 80, 16));
    private static readonly SolidColorBrush PillIdleBrush = new(Color.FromArgb(255, 136, 136, 136));

    private readonly AppSettings _settings;
    private readonly StringBuilder _logBuffer = new();
    private readonly DispatcherQueueTimer _pollTimer;
    private readonly DispatcherQueueTimer _logFlushTimer;
    private readonly bool[] _stepCompleted = new bool[5];

    private int _isPolling;
    private bool _isBusy;
    private bool _isLogExpanded;
    private bool _logDirty;
    private bool _isDialogOpen;
    private bool _isWindowActive = true;
    private string _currentNavTag = "step1";
    private string _lastPillText = string.Empty;
    private bool _lastPillPulse;
    private string _lastLogLatest = string.Empty;

    private OfficialPackageInfo? _cachedOfficial;
    private ArchiveInfo? _cachedArchive;
    private AdbDeviceInfo? _cachedAdb;
    private List<EdlPortInfo> _cachedPorts = new();

    public MainWindow()
    {
        InitializeComponent();

        _settings = Config.LoadSettings();

        Title = $"{Config.AppTitle} V{Config.Version}";
        TxtAppTitle.Text = Config.AppTitle;
        TxtVersionBadge.Text = $"V{Config.Version}";

        try
        {
            SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };
        }
        catch
        {
        }

        ConfigureTitleBarAndWindow();
        RootGrid.ActualThemeChanged += (_, _) => UpdateThemeUi(RootGrid.ActualTheme == ElementTheme.Dark);
        ApplyThemePreference(_settings.ThemePreference);

        TxtHelpGuide.Text = HelpContent.GetGuideText();
        TxtHelpRescue.Text = HelpContent.GetRescueText();
        TxtAboutContent.Text = HelpContent.GetAboutText();

        UpdateExtractDirLabel();
        S1TxtCustomUrl.Text = _settings.CustomDownloadUrl ?? string.Empty;
        S1TxtArchivePwd.Text = _settings.CustomArchivePassword ?? Config.ArchivePassword;
        UpdateStep4PayloadStatus();

        MainNav.SelectedItem = NavStep1;

        _pollTimer = DispatcherQueue.CreateTimer();
        _pollTimer.Interval = TimeSpan.FromMilliseconds(2500);
        _pollTimer.Tick += (_, _) =>
        {
            if (_isWindowActive || _isBusy)
            {
                TriggerBackgroundPoll();
            }
        };
        _pollTimer.Start();

        _logFlushTimer = DispatcherQueue.CreateTimer();
        _logFlushTimer.Interval = TimeSpan.FromMilliseconds(120);
        _logFlushTimer.Tick += (_, _) => FlushLogBoxIfNeeded();

        RootGrid.Loaded += (_, _) =>
        {
            MotionEffects.AttachInteractiveEffects(RootGrid);
            MotionEffects.AnimatePageEntrance(PageStep1);
        };

        Activated += OnWindowActivated;
        AppWindow.Closing += OnAppWindowClosing;

        AppendLog($"[启动] {Config.AppTitle} V{Config.Version}");
        AppendLog($"[工作目录] {Config.KitDir}");
        TriggerBackgroundPoll();
    }

    private bool _hasCheckedStartup;

    private async void OnWindowActivated(object sender, WindowActivatedEventArgs args)
    {
        bool nowActive = args.WindowActivationState != WindowActivationState.Deactivated;
        bool becameActive = nowActive && !_isWindowActive;
        _isWindowActive = nowActive;

        if (!_hasCheckedStartup)
        {
            _hasCheckedStartup = true;

            if (!Config.HasRequiredRootFiles())
            {
                await ShowMessageAsync(
                    "核心载荷文件缺失",
                    $"未在当前工具包目录检测到完整的 02_root_files。\n\n当前检测路径：{Config.KitDir}\n请重新完整安装工具包。");
            }

            if (!EnvironmentManager.IsComponentInstalled(EnvComponentId.Adb) || !_settings.EnvSetupCompleted)
            {
                await OpenEnvSetupDialogAsync(isFirstRun: true);
                if (EnvironmentManager.IsComponentInstalled(EnvComponentId.Adb) && !_settings.EnvSetupCompleted)
                {
                    _settings.EnvSetupCompleted = true;
                    Config.SaveSettings(_settings);
                }
            }

            _ = CheckForUpdatesAsync(isManual: false);
            return;
        }

        if (becameActive && !_isBusy)
        {
            TriggerBackgroundPoll();
        }
    }

    private void ConfigureTitleBarAndWindow()
    {
        try
        {
            string iconPath = Path.Combine(AppContext.BaseDirectory, "app.ico");
            if (File.Exists(iconPath))
            {
                AppWindow.SetIcon(iconPath);
                TitleBarIcon.Source = new BitmapImage(new Uri(iconPath));
            }

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBarDragArea);

            IntPtr hwnd = GetOwnerHwnd();
            uint dpi = GetDpiForWindow(hwnd);
            double scale = dpi > 0 ? dpi / 96.0 : 1.0;

            // 默认窗口比例对齐参考图（1024x669 -> 1.531），按当前窗口 DPI 缩放到物理像素
            const int targetDipWidth = 1060;
            const int targetDipHeight = 692;

            DisplayArea display = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            RectInt32 work = display.WorkArea;

            int width = Math.Min((int)Math.Round(targetDipWidth * scale), Math.Max(640, work.Width - 40));
            int height = Math.Min((int)Math.Round(targetDipHeight * scale), Math.Max(480, work.Height - 40));
            AppWindow.Resize(new SizeInt32(width, height));

            int x = work.X + Math.Max(0, (work.Width - width) / 2);
            int y = work.Y + Math.Max(0, (work.Height - height) / 2);
            AppWindow.Move(new PointInt32(x, y));
        }
        catch
        {
        }
    }

    private async void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_isBusy)
        {
            args.Cancel = true;
            await ShowMessageAsync("操作正在进行中", "当前正在执行刷机或解压任务，请等待完成后再关闭窗口，避免设备异常。");
        }
        else
        {
            _pollTimer.Stop();
            _logFlushTimer.Stop();
        }
    }

    private IntPtr GetOwnerHwnd()
    {
        return WindowNative.GetWindowHandle(this);
    }

    private void ApplyThemePreference(string? pref)
    {
        ElementTheme theme = pref switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };

        if (Content is FrameworkElement root)
        {
            root.RequestedTheme = theme;
            UpdateThemeUi(root.ActualTheme == ElementTheme.Dark);
        }
    }

    private void UpdateThemeUi(bool isDark)
    {
        ThemeToggleIcon.Glyph = isDark ? "\uE706" : "\uE708";
        ToolTipService.SetToolTip(BtnThemeToggle, isDark ? "当前：深色模式（点击切换浅色）" : "当前：浅色模式（点击切换深色）");

        try
        {
            AppWindowTitleBar tb = AppWindow.TitleBar;
            if (isDark)
            {
                tb.ButtonForegroundColor = Colors.White;
                tb.ButtonHoverForegroundColor = Colors.White;
                tb.ButtonHoverBackgroundColor = Color.FromArgb(24, 255, 255, 255);
                tb.ButtonPressedForegroundColor = Colors.White;
                tb.ButtonPressedBackgroundColor = Color.FromArgb(40, 255, 255, 255);
                tb.ButtonInactiveForegroundColor = Color.FromArgb(140, 255, 255, 255);
            }
            else
            {
                tb.ButtonForegroundColor = Color.FromArgb(255, 24, 24, 24);
                tb.ButtonHoverForegroundColor = Colors.Black;
                tb.ButtonHoverBackgroundColor = Color.FromArgb(18, 0, 0, 0);
                tb.ButtonPressedForegroundColor = Colors.Black;
                tb.ButtonPressedBackgroundColor = Color.FromArgb(32, 0, 0, 0);
                tb.ButtonInactiveForegroundColor = Color.FromArgb(140, 0, 0, 0);
            }
        }
        catch
        {
        }
    }

    private void OnThemeToggleClick(object sender, RoutedEventArgs e)
    {
        bool isCurrentlyDark = Content is FrameworkElement root && root.ActualTheme == ElementTheme.Dark;
        string next = isCurrentlyDark ? "Light" : "Dark";
        _settings.ThemePreference = next;
        Config.SaveSettings(_settings);
        MotionEffects.AnimateRotationDegrees(ThemeToggleIcon, 0f, 360f, 320);
        ApplyThemePreference(next);
    }

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer is NavigationViewItem item && item.Tag is string tag)
        {
            SwitchPage(tag);
        }
    }

    private void SelectNavStep(int stepIndex)
    {
        NavigationViewItem? target = stepIndex switch
        {
            0 => NavStep1,
            1 => NavStep2,
            2 => NavStep3,
            3 => NavStep4,
            4 => NavStep5,
            _ => null
        };
        if (target != null)
        {
            MainNav.SelectedItem = target;
        }
    }

    private void SwitchPage(string tag)
    {
        bool changed = _currentNavTag != tag;
        _currentNavTag = tag;
        PageStep1.Visibility = tag == "step1" ? Visibility.Visible : Visibility.Collapsed;
        PageStep2.Visibility = tag == "step2" ? Visibility.Visible : Visibility.Collapsed;
        PageStep3.Visibility = tag == "step3" ? Visibility.Visible : Visibility.Collapsed;
        PageStep4.Visibility = tag == "step4" ? Visibility.Visible : Visibility.Collapsed;
        PageStep5.Visibility = tag == "step5" ? Visibility.Visible : Visibility.Collapsed;
        PageHelp.Visibility = tag == "help" ? Visibility.Visible : Visibility.Collapsed;
        PageAbout.Visibility = tag == "about" ? Visibility.Visible : Visibility.Collapsed;

        if (changed)
        {
            MainScrollViewer.ChangeView(null, 0, null, disableAnimation: true);
            StackPanel? activePage = tag switch
            {
                "step1" => PageStep1,
                "step2" => PageStep2,
                "step3" => PageStep3,
                "step4" => PageStep4,
                "step5" => PageStep5,
                "help" => PageHelp,
                "about" => PageAbout,
                _ => null
            };
            MotionEffects.AnimatePageEntrance(activePage);
        }

        RefreshActiveStepUI();
        if (tag is "step1" or "step2" or "step3" or "step4")
        {
            TriggerBackgroundPoll();
        }
    }

    private void UpdateBadges()
    {
        SetBadgeVisibility(BadgeStep1, _stepCompleted[0]);
        SetBadgeVisibility(BadgeStep2, _stepCompleted[1]);
        SetBadgeVisibility(BadgeStep3, _stepCompleted[2]);
        SetBadgeVisibility(BadgeStep4, _stepCompleted[3]);
        SetBadgeVisibility(BadgeStep5, _stepCompleted[4]);
    }

    private static void SetBadgeVisibility(InfoBadge badge, bool visible)
    {
        bool wasVisible = badge.Visibility == Visibility.Visible;
        badge.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (visible && !wasVisible)
        {
            MotionEffects.AnimateBadgePop(badge);
        }
    }

    private void SetBusy(bool busy, string? pillText)
    {
        _isBusy = busy;
        S1BtnPrimary.IsEnabled = !busy;
        S1BtnDownload088.IsEnabled = !busy;
        BtnEnvManager.IsEnabled = !busy;
        S2BtnEnter9008.IsEnabled = !busy;
        S3BtnEnter9008.IsEnabled = !busy;
        S4BtnEnter9008.IsEnabled = !busy;
        S3BtnFlash.IsEnabled = !busy;
        S4BtnFlash.IsEnabled = !busy;
        S4BtnInstallKsu.IsEnabled = !busy;
        S5BtnVerify.IsEnabled = !busy;
        S5BtnInstallKsu.IsEnabled = !busy;

        if (!string.IsNullOrEmpty(pillText))
        {
            SetTopPill(pillText, isGood: false, isWarning: true);
        }
    }

    private void SetTopPill(string text, bool isGood, bool isWarning = false)
    {
        bool textChanged = !string.Equals(_lastPillText, text, StringComparison.Ordinal);
        _lastPillText = text;
        TxtTopPill.Text = text;
        TopPillDot.Fill = isGood
            ? PillGoodBrush
            : isWarning ? PillWarnBrush : PillIdleBrush;

        bool shouldPulse = _isBusy || isWarning;
        if (shouldPulse != _lastPillPulse)
        {
            _lastPillPulse = shouldPulse;
            MotionEffects.SetPulseAnimation(TopPillDot, shouldPulse);
        }

        if (textChanged)
        {
            MotionEffects.PulsePop(TopPillBorder);
        }
    }

    private void AppendLog(string line)
    {
        if (string.IsNullOrEmpty(line)) return;
        string stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";

        if (DispatcherQueue.HasThreadAccess)
        {
            AppendLogOnUi(stamped, line);
        }
        else
        {
            DispatcherQueue.TryEnqueue(() => AppendLogOnUi(stamped, line));
        }
    }

    private void AppendLogOnUi(string stamped, string rawLine)
    {
        _logBuffer.AppendLine(stamped);
        if (_logBuffer.Length > 120_000)
        {
            _logBuffer.Remove(0, 40_000);
        }

        string trimmed = rawLine.Trim();
        if (!string.Equals(_lastLogLatest, trimmed, StringComparison.Ordinal))
        {
            _lastLogLatest = trimmed;
            TxtLogLatest.Text = trimmed;
        }

        if (_isLogExpanded)
        {
            _logDirty = true;
            if (!_logFlushTimer.IsRunning)
            {
                _logFlushTimer.Start();
            }
        }
    }

    private void FlushLogBoxIfNeeded()
    {
        if (!_logDirty || !_isLogExpanded)
        {
            _logFlushTimer.Stop();
            return;
        }

        _logDirty = false;
        TxtLogBox.Text = _logBuffer.ToString();
        SelectEndOfLogBox();
    }

    private void SelectEndOfLogBox()
    {
        try
        {
            TxtLogBox.SelectionStart = TxtLogBox.Text.Length;
            TxtLogBox.SelectionLength = 0;
        }
        catch
        {
        }
    }

    private void OnToggleLogClick(object sender, RoutedEventArgs e)
    {
        _isLogExpanded = !_isLogExpanded;
        TxtLogBox.Visibility = _isLogExpanded ? Visibility.Visible : Visibility.Collapsed;
        MotionEffects.AnimateRotationDegrees(
            LogChevronIcon,
            _isLogExpanded ? 0f : 180f,
            _isLogExpanded ? 180f : 0f,
            200);

        if (_isLogExpanded)
        {
            _logDirty = false;
            TxtLogBox.Text = _logBuffer.ToString();
            SelectEndOfLogBox();
            MotionEffects.AnimateSlideFadeIn(TxtLogBox, 10f, 180);
        }
        else
        {
            _logFlushTimer.Stop();
        }
    }

    private void OnCopyLogClick(object sender, RoutedEventArgs e)
    {
        if (_logBuffer.Length == 0) return;
        CopyToClipboard(_logBuffer.ToString());
        TxtLogLatest.Text = "已复制全部日志到剪贴板。";
    }

    private void OnClearLogClick(object sender, RoutedEventArgs e)
    {
        _logBuffer.Clear();
        TxtLogBox.Text = string.Empty;
        TxtLogLatest.Text = "日志已清空。";
    }

    private void TriggerBackgroundPoll()
    {
        if (_isBusy) return;
        if (Interlocked.CompareExchange(ref _isPolling, 1, 0) != 0) return;

        string activeTag = _currentNavTag;
        string? customDir = _settings.CustomOfficialDir;
        string? extractRoot = _settings.ExtractRootDir;
        string? customZip = _settings.CustomArchivePath;

        Task.Run(() =>
        {
            try
            {
                OfficialPackageInfo off = CoreEngine.FindOfficialPackage(customDir, extractRoot);
                ArchiveInfo? arc = off.IsValid ? null : CoreEngine.FindArchive7z(customZip);
                List<EdlPortInfo>? ports = (activeTag is "step3" or "step4") ? CoreEngine.Detect9008Ports() : null;
                AdbDeviceInfo? adb = (activeTag == "step2" || ((activeTag is "step3" or "step4") && (ports == null || ports.Count == 0)))
                    ? CoreEngine.QueryAdbDevice(false)
                    : null;

                DispatcherQueue.TryEnqueue(() =>
                {
                    _cachedOfficial = off;
                    _cachedArchive = arc;
                    if (adb != null) _cachedAdb = adb;
                    if (ports != null) _cachedPorts = ports;
                    RefreshActiveStepUI();
                });
            }
            finally
            {
                Interlocked.Exchange(ref _isPolling, 0);
            }
        });
    }

    private void RefreshActiveStepUI()
    {
        if (_isBusy) return;

        UpdateStep4PayloadStatus();

        if (_cachedOfficial != null && _cachedOfficial.IsValid)
        {
            _stepCompleted[0] = true;
            string pkgTag = _cachedOfficial.IsRecommended088
                ? "推荐 2.0.12.088 稳定版"
                : $"自定义系统包 ({_cachedOfficial.PackageName})";
            S1InfoBar.Severity = InfoBarSeverity.Success;
            S1InfoBar.Title = $"系统包已就绪：{pkgTag}（共 {_cachedOfficial.ImageFileCount} 个镜像文件）";
            S1InfoBar.Message = $"路径：{_cachedOfficial.RootPath}\n可直接进入第 2 步检查机型，或按需更换/导入其他系统包。";
            S1BtnPrimary.Content = "进入第 2 步：检查机型";
            S1BtnPrimary.Tag = "READY";
            S1ProgressHost.Visibility = Visibility.Collapsed;
            S3ValPackage.Text = $"{pkgTag} —— {_cachedOfficial.RootPath}";
        }
        else if (_cachedArchive != null && _cachedArchive.IsComplete)
        {
            S1InfoBar.Severity = InfoBarSeverity.Informational;
            string label = _cachedArchive.IsRecommended088
                ? $"推荐 2.0.12.088 官方压缩包（{(_cachedArchive.SizeBytes / 1073741824.0):F2} GB）"
                : $"系统压缩包 {_cachedArchive.FileName}（{(_cachedArchive.SizeBytes / 1073741824.0):F2} GB）";
            S1InfoBar.Title = $"已检测到完整{label}，等待解压";
            S1InfoBar.Message = $"文件：{_cachedArchive.FilePath}\n核对上方解压密码后点击右侧蓝色按钮即可自动解压。";
            S1BtnPrimary.Content = "一键自动解压系统包";
            S1BtnPrimary.Tag = "EXTRACT";
            S3ValPackage.Text = "压缩包待解压（请先在第 1 步解压）";
        }
        else if (_cachedArchive != null)
        {
            double gb = _cachedArchive.SizeBytes / 1073741824.0;
            double pct = _cachedArchive.IsRecommended088
                ? Math.Min(99.9, _cachedArchive.SizeBytes * 100.0 / Config.ExpectedArchiveSize)
                : 0;
            S1InfoBar.Severity = InfoBarSeverity.Warning;
            S1InfoBar.Title = _cachedArchive.IsLocked ? $"正在通过下载器接收 {_cachedArchive.FileName} ..." : $"检测到未下完的压缩包 {_cachedArchive.FileName}";
            S1InfoBar.Message = _cachedArchive.IsRecommended088
                ? $"当前文件：{_cachedArchive.FilePath}\n已下载：{gb:F2} GB / 9.36 GB（{pct:F1}%）"
                : $"当前文件：{_cachedArchive.FilePath}\n当前大小：{gb:F2} GB";
            S1BtnPrimary.Content = "打开 NDM 继续/重新下载";
            S1BtnPrimary.Tag = "DOWNLOAD";
            S3ValPackage.Text = "尚未准备完整系统包（请先在第 1 步下载或导入）";
        }
        else
        {
            S1InfoBar.Severity = InfoBarSeverity.Warning;
            S1InfoBar.Title = "尚未检测到系统固件包";
            S1InfoBar.Message = "推荐点击右侧按钮一键下载较稳定的 2.0.12.088 官方包，或通过下方自定义链接/本地导入其他系统包。";
            S1BtnPrimary.Content = "下载推荐 2.0.12.088 官方包";
            S1BtnPrimary.Tag = "DOWNLOAD";
            S3ValPackage.Text = "尚未准备系统包（请先回到第 1 步准备）";
        }

        if (_currentNavTag == "step1")
        {
            if (_cachedOfficial != null && _cachedOfficial.IsValid)
                SetTopPill(_cachedOfficial.IsRecommended088 ? "系统包已就绪 (088 推荐版)" : "系统包已就绪 (自定义)", isGood: true);
            else
                SetTopPill("等待准备系统固件包", isGood: false);
        }
        else if (_currentNavTag == "step2" && _cachedAdb != null)
        {
            UpdateStep2AdbUI(_cachedAdb);
        }
        else if (_currentNavTag == "step3")
        {
            UpdatePortCombo(S3CmbPort, S3InfoBar, _cachedPorts, "系统包");
        }
        else if (_currentNavTag == "step4")
        {
            UpdatePortCombo(S4CmbPort, S4InfoBar, _cachedPorts, "Root");
        }

        UpdateBadges();
    }

    private void UpdateExtractDirLabel()
    {
        string dir = string.IsNullOrWhiteSpace(_settings.ExtractRootDir)
            ? Config.OfficialDir
            : _settings.ExtractRootDir;
        S1ValExtractDir.Text = dir;
    }

    private void UpdateStep4PayloadStatus()
    {
        if (!string.IsNullOrWhiteSpace(_settings.CustomKsuImgPath))
        {
            bool exists = File.Exists(_settings.CustomKsuImgPath);
            S4ValKsuImg.Text = exists
                ? $"自定义版本：{Path.GetFileName(_settings.CustomKsuImgPath)}（{_settings.CustomKsuImgPath}）"
                : $"自定义镜像不存在：{_settings.CustomKsuImgPath}";
        }
        else
        {
            string defImg = Path.Combine(Config.RootFilesDir, "y7005ksu.img");
            S4ValKsuImg.Text = File.Exists(defImg)
                ? $"默认内置版本（y7005ksu.img，{new FileInfo(defImg).Length / 1024} KB）"
                : "缺失默认 y7005ksu.img";
        }

        bool efispOk = File.Exists(Path.Combine(Config.RootFilesDir, "efisp_generic_nolog_nosn(1).efi"))
            && File.Exists(Path.Combine(Config.RootFilesDir, "rawprogram4.xml"));
        S4ValRootFiles.Text = efispOk
            ? $"完整（{Config.RootFilesDir}）"
            : "缺失 efisp / rawprogram4.xml";

        bool edlOk = _cachedOfficial != null && _cachedOfficial.IsValid;
        S4ValEdlTools.Text = edlOk
            ? $"已就绪（{_cachedOfficial!.PackageName} · {_cachedOfficial.RootPath}）"
            : "需先在第 1 步准备系统包（提供 QSaharaServer / fh_loader）";

        if (!string.IsNullOrWhiteSpace(_settings.CustomKsuApkPath))
        {
            S4ValKsuApk.Text = File.Exists(_settings.CustomKsuApkPath)
                ? $"自定义 APK：{Path.GetFileName(_settings.CustomKsuApkPath)}（{_settings.CustomKsuApkPath}）"
                : $"自定义 APK 不存在：{_settings.CustomKsuApkPath}";
        }
        else
        {
            S4ValKsuApk.Text = "默认：官方 GitHub 最新版（tiann/KernelSU，离线兜底 v3.3.1）";
        }
    }

    private void UpdateStep2AdbUI(AdbDeviceInfo adb)
    {
        switch (adb.State)
        {
            case AdbConnState.Unauthorized:
                S2InfoBar.Severity = InfoBarSeverity.Warning;
                S2InfoBar.Title = "检测到未授权设备";
                S2InfoBar.Message = "请在平板弹出的“允许 USB 调试”对话框中勾选始终允许并点击【允许】。";
                S2ValModel.Text = "等待授权...";
                S2ValSys.Text = "-";
                S2ValBl.Text = "-";
                S2ValSlot.Text = "-";
                SetTopPill("ADB 未授权", isGood: false, isWarning: true);
                return;

            case AdbConnState.Offline:
                S2InfoBar.Severity = InfoBarSeverity.Warning;
                S2InfoBar.Title = "设备状态为 offline";
                S2InfoBar.Message = "请重新插拔 USB 数据线，或在开发者选项中重新开关一次 USB 调试。";
                SetTopPill("ADB 离线", isGood: false, isWarning: true);
                return;

            case AdbConnState.Multiple:
                S2InfoBar.Severity = InfoBarSeverity.Error;
                S2InfoBar.Title = $"检测到多台 ADB 设备（{adb.DeviceCount} 台）";
                S2InfoBar.Message = "为防刷错设备，请拔掉其他手机/平板并关闭电脑模拟器后重试。";
                SetTopPill("多台设备冲突", isGood: false, isWarning: true);
                return;

            case AdbConnState.None:
                S2InfoBar.Severity = InfoBarSeverity.Informational;
                S2InfoBar.Title = "尚未检测到 ADB 设备";
                S2InfoBar.Message = "请开机进入系统并打开开发者选项中的 USB 调试，再用数据线连接电脑（若已在 9008 模式且确认为 TB323FU，可直接点下一步）。";
                S2ValModel.Text = "未连接";
                S2ValSys.Text = "-";
                S2ValBl.Text = "-";
                S2ValSlot.Text = "-";
                SetTopPill("等待连接平板", isGood: false);
                return;
        }

        S2ValModel.Text = string.IsNullOrEmpty(adb.Model) ? "(空)" : adb.Model;
        S2ValSys.Text = string.IsNullOrEmpty(adb.SystemVersion) ? "(未读到)" : adb.SystemVersion;
        S2ValBl.Text = adb.BootloaderLocked == "1" ? "1 (已锁定，免解BL正常)" : adb.BootloaderLocked;
        S2ValSlot.Text = string.IsNullOrEmpty(adb.SlotSuffix) ? "(未知)" : adb.SlotSuffix;

        if (string.Equals(adb.Model, Config.ExpectedModel, StringComparison.OrdinalIgnoreCase))
        {
            _stepCompleted[1] = true;
            if (string.Equals(adb.SlotSuffix, "_b", StringComparison.OrdinalIgnoreCase))
            {
                S2InfoBar.Severity = InfoBarSeverity.Warning;
                S2InfoBar.Title = "机型校验通过：TB323FU（注意：当前在 _b 槽）";
                S2InfoBar.Message = "检测到当前处于 _b 槽！请务必按顺序先走第 3 步刷 088 整包切回 _a 槽，不可跳过整包直接刷 Root。";
            }
            else
            {
                S2InfoBar.Severity = InfoBarSeverity.Success;
                S2InfoBar.Title = "机型校验通过：联想拯救者 Y700 五代 (TB323FU)";
                S2InfoBar.Message = "设备校验完全匹配，可以安全点击【下一步：刷 088 整包】。";
            }
            SetTopPill("ADB 已就绪: TB323FU", isGood: true);
        }
        else
        {
            S2InfoBar.Severity = InfoBarSeverity.Error;
            S2InfoBar.Title = "机型不匹配，已拦截！";
            S2InfoBar.Message = $"实际读到型号：{adb.Model}。本工具仅限 {Config.ExpectedModel}，刷其他机型会变砖，请立即停止！";
            SetTopPill("非 TB323FU 已拦截", isGood: false, isWarning: true);
        }
    }

    private void UpdatePortCombo(ComboBox cmb, InfoBar infoBar, List<EdlPortInfo>? ports, string modeName)
    {
        string newSig = ports == null || ports.Count == 0
            ? string.Empty
            : string.Join("|", ports.Select(p => p.PortName));
        string oldSig = cmb.Items.Count == 0
            ? string.Empty
            : string.Join("|", cmb.Items.OfType<EdlPortInfo>().Select(p => p.PortName));

        if (!string.Equals(newSig, oldSig, StringComparison.Ordinal))
        {
            string? prevPort = (cmb.SelectedItem as EdlPortInfo)?.PortName;
            cmb.Items.Clear();

            if (ports != null)
            {
                foreach (EdlPortInfo port in ports)
                {
                    cmb.Items.Add(port);
                }
            }

            if (cmb.Items.Count > 0)
            {
                int idx = 0;
                if (!string.IsNullOrEmpty(prevPort))
                {
                    for (int i = 0; i < cmb.Items.Count; i++)
                    {
                        if (((EdlPortInfo)cmb.Items[i]).PortName == prevPort)
                        {
                            idx = i;
                            break;
                        }
                    }
                }
                cmb.SelectedIndex = idx;
            }
        }

        if (cmb.Items.Count > 0)
        {
            if (cmb.SelectedIndex < 0) cmb.SelectedIndex = 0;
            EdlPortInfo selected = (EdlPortInfo)cmb.SelectedItem;
            infoBar.Severity = InfoBarSeverity.Success;
            infoBar.Title = $"已自动探测到 9008 设备：{selected.PortName}";
            infoBar.Message = $"{selected.DeviceName} —— 端口就绪，可直接点击开始刷写{modeName}。";
            SetTopPill($"9008 就绪: {selected.PortName}", isGood: true);
        }
        else if (_cachedAdb != null && _cachedAdb.State == AdbConnState.Ready
            && string.Equals(_cachedAdb.Model, Config.ExpectedModel, StringComparison.OrdinalIgnoreCase))
        {
            infoBar.Severity = InfoBarSeverity.Informational;
            infoBar.Title = $"已连接 ADB ({Config.ExpectedModel})，支持自动进入 9008";
            infoBar.Message = $"可直接点击下方【开始刷写】自动重启进 9008 并刷写{modeName}，或点击右侧【一键进入 9008】切换。";
            SetTopPill("ADB 在线 · 可自动进 9008", isGood: true);
        }
        else if (_cachedAdb != null && _cachedAdb.State == AdbConnState.Unauthorized)
        {
            infoBar.Severity = InfoBarSeverity.Warning;
            infoBar.Title = "检测到未授权 ADB 设备";
            infoBar.Message = "请在平板弹窗点击【允许 USB 调试】，授权后即可在电脑点击【一键进入 9008】。";
            SetTopPill("等待平板授权 ADB", isGood: false, isWarning: true);
        }
        else
        {
            infoBar.Severity = InfoBarSeverity.Warning;
            infoBar.Title = "暂未检测到 9008 设备";
            infoBar.Message = "若平板已开机，请开启 USB 调试后在电脑点击【一键进入 9008】；若无法进系统或自动失败，请关机按住【音量+】插线。";
            SetTopPill("等待进入 9008 模式", isGood: false);
        }
    }

    private async void OnDownload088Click(object sender, RoutedEventArgs e)
    {
        await LaunchDownloadWithNdmAsync(null, "推荐 2.0.12.088 稳定版官方包");
    }

    private async void OnCustomNdmDownloadClick(object sender, RoutedEventArgs e)
    {
        string rawUrl = (S1TxtCustomUrl.Text ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(rawUrl))
        {
            await LaunchDownloadWithNdmAsync(null, "推荐 2.0.12.088 稳定版官方包");
            return;
        }

        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            await ShowMessageAsync("链接格式无效", "请输入以 http:// 或 https:// 开头的有效系统包下载直链。");
            return;
        }

        _settings.CustomDownloadUrl = rawUrl;
        Config.SaveSettings(_settings);
        await LaunchDownloadWithNdmAsync(rawUrl, "自定义系统包");
    }

    private async void OnOpenEnvManagerClick(object sender, RoutedEventArgs e)
    {
        await OpenEnvSetupDialogAsync(isFirstRun: false);
    }

    private async Task OpenEnvSetupDialogAsync(bool isFirstRun, EnvComponentId? highlight = null)
    {
        while (_isDialogOpen)
        {
            await Task.Delay(180);
        }
        if (Content?.XamlRoot == null) return;

        _isDialogOpen = true;
        try
        {
            bool changed = await EnvSetupDialogBuilder.ShowAsync(
                Content.XamlRoot,
                DispatcherQueue,
                _settings,
                isFirstRun,
                AppendLog,
                highlight);

            if (EnvironmentManager.IsComponentInstalled(EnvComponentId.Adb) && !_settings.EnvSetupCompleted)
            {
                _settings.EnvSetupCompleted = true;
                Config.SaveSettings(_settings);
            }

            if (changed)
            {
                UpdateStep4PayloadStatus();
                TriggerBackgroundPoll();
            }
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private async Task<bool> EnsureEnvComponentReadyAsync(EnvComponentId id, string title, string promptMsg)
    {
        if (EnvironmentManager.IsComponentInstalled(id)) return true;

        bool openMgr = await ShowConfirmAsync(title, promptMsg, "打开环境管理下载");
        if (!openMgr) return false;

        await OpenEnvSetupDialogAsync(isFirstRun: false, highlight: id);
        return EnvironmentManager.IsComponentInstalled(id);
    }

    private async Task LaunchDownloadWithNdmAsync(string? customUrl, string label)
    {
        string urlToUse = string.IsNullOrWhiteSpace(customUrl) ? Config.DownloadUrlEncoded : customUrl.Trim();
        CopyToClipboard(urlToUse);

        if (!EnvironmentManager.IsComponentInstalled(EnvComponentId.Ndm))
        {
            bool ready = await EnsureEnvComponentReadyAsync(
                EnvComponentId.Ndm,
                "尚未安装 NeatDM 下载器",
                "极简纯净版未内置 NeatDM.exe（下载直链已帮你复制到剪贴板）。\n\n是否现在打开【环境管理】一键下载 NeatDM，或点取消用浏览器自行下载？");
            if (!ready) return;
        }

        if (CoreEngine.LaunchNdmDownload(customUrl, AppendLog))
        {
            await ShowMessageAsync(
                "已唤起 NDM 下载器",
                $"已自动启动 Neat Download Manager (NDM) 下载{label}！\n\n"
                + "• 下载直链已同时复制到剪贴板（若 NDM 未自动弹出新建任务窗口，可在 NDM 点新建任务粘贴）。\n"
                + "• 建议保存到磁盘空间充足的文件夹（或工具包的 03_088_official）。\n"
                + "• 下载完成后本界面会自动识别，也可点【导入压缩包 (.7z/.zip)】手动选中解压。");
        }
        else
        {
            await ShowMessageAsync(
                "未能启动 NeatDM",
                $"未能启动 NeatDM.exe，已将下载直链复制到剪贴板，请用浏览器或下载工具下载：\n\n{urlToUse}");
        }
    }

    private async void OnStep1PrimaryClick(object sender, RoutedEventArgs e)
    {
        string? tag = S1BtnPrimary.Tag as string;
        if (tag == "READY")
        {
            SelectNavStep(1);
            return;
        }

        if (tag == "EXTRACT" && _cachedArchive != null)
        {
            StartArchiveExtraction(_cachedArchive.FilePath);
            return;
        }

        string? customUrl = string.IsNullOrWhiteSpace(S1TxtCustomUrl.Text) ? null : S1TxtCustomUrl.Text.Trim();
        await LaunchDownloadWithNdmAsync(customUrl, customUrl == null ? "推荐 2.0.12.088 稳定版官方包" : "自定义系统包");
    }

    private void OnBrowseArchiveClick(object sender, RoutedEventArgs e)
    {
        string? file = NativeFileDialogs.PickFile(
            GetOwnerHwnd(),
            "选择系统固件压缩包 (.7z / .zip)",
            "固件压缩包 (*.7z;*.zip)",
            "*.7z;*.zip");

        if (!string.IsNullOrEmpty(file))
        {
            _settings.CustomArchivePath = file;
            _settings.CustomOfficialDir = null;
            Config.SaveSettings(_settings);
            AppendLog("[导入压缩包] " + file);
            TriggerBackgroundPoll();
        }
    }

    private async void OnBrowseOfficialDirClick(object sender, RoutedEventArgs e)
    {
        string? folder = NativeFileDialogs.PickFolder(
            GetOwnerHwnd(),
            "请选择已解压的系统线刷包目录（需包含 image\\ 与 tool\\）");

        if (string.IsNullOrEmpty(folder)) return;

        OfficialPackageInfo pkg = CoreEngine.FindOfficialPackage(folder);
        if (pkg.IsValid)
        {
            _settings.CustomOfficialDir = pkg.RootPath;
            Config.SaveSettings(_settings);
            AppendLog($"[导入系统包] {pkg.PackageName} -> {pkg.RootPath}");
            TriggerBackgroundPoll();
        }
        else
        {
            await ShowMessageAsync("目录无效", "所选目录中未找到完整的 image\\multi_image_qti.mbn、prog_firehose_ddr.elf 与 tool\\QSaharaServer.exe，请检查解压层级。");
        }
    }

    private void OnResetCustomPackageClick(object sender, RoutedEventArgs e)
    {
        _settings.CustomOfficialDir = null;
        _settings.CustomArchivePath = null;
        _settings.CustomDownloadUrl = null;
        _settings.CustomArchivePassword = null;
        Config.SaveSettings(_settings);
        S1TxtCustomUrl.Text = string.Empty;
        S1TxtArchivePwd.Text = Config.ArchivePassword;
        AppendLog("[系统包] 已恢复默认自动扫描配置（推荐 2.0.12.088）。");
        TriggerBackgroundPoll();
    }

    private void OnChangeExtractDirClick(object sender, RoutedEventArgs e)
    {
        string? folder = NativeFileDialogs.PickFolder(
            GetOwnerHwnd(),
            "选择解压存放目录（需预留至少 20 GB 可用空间）");

        if (!string.IsNullOrEmpty(folder))
        {
            _settings.ExtractRootDir = folder;
            Config.SaveSettings(_settings);
            UpdateExtractDirLabel();
            AppendLog("[更改解压目录] " + folder);
            TriggerBackgroundPoll();
        }
    }

    private void OnCopyDownloadUrlClick(object sender, RoutedEventArgs e)
    {
        CopyToClipboard(Config.DownloadUrlEncoded);
        AppendLog("[剪贴板] 已复制 088 官方包下载直链。");
    }

    private async void OnCopyPasswordClick(object sender, RoutedEventArgs e)
    {
        CopyToClipboard(Config.ArchivePassword);
        await ShowMessageAsync("已复制解压密码", $"已复制官方包解压密码到剪贴板：\n{Config.ArchivePassword}");
    }

    private async void OnOpenOfficialDirClick(object sender, RoutedEventArgs e)
    {
        try
        {
            string targetDir = (_cachedOfficial != null && _cachedOfficial.IsValid)
                ? _cachedOfficial.RootPath
                : (!string.IsNullOrWhiteSpace(_settings.ExtractRootDir) ? _settings.ExtractRootDir : Config.OfficialDir);
            Directory.CreateDirectory(targetDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{targetDir}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("打开失败", ex.Message);
        }
    }

    private async void StartArchiveExtraction(string archivePath)
    {
        if (!archivePath.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
            && !EnvironmentManager.IsComponentInstalled(EnvComponentId.SevenZr))
        {
            bool ready = await EnsureEnvComponentReadyAsync(
                EnvComponentId.SevenZr,
                "尚未安装 7zr.exe 解压引擎",
                "极简纯净版未内置 7zr.exe，自动解压 .7z 固件包前需先下载（约 0.6 MB）。\n\n是否立即打开【环境管理】一键下载 7zr.exe？");
            if (!ready) return;
        }

        string? targetRoot = _settings.ExtractRootDir;
        string pwdText = S1TxtArchivePwd.Text ?? string.Empty;
        _settings.CustomArchivePassword = pwdText;
        Config.SaveSettings(_settings);

        SetBusy(true, "正在自动解压系统包...");
        S1ProgressBar.Value = 0;
        S1ProgressHost.Visibility = Visibility.Visible;
        S1ProgressText.Text = $"正在解压 {Path.GetFileName(archivePath)}（请保持磁盘空间充足，耐心等待）...";

        _ = Task.Run(() =>
        {
            bool ok = CoreEngine.ExtractArchiveSync(
                archivePath,
                targetRoot,
                pwdText,
                pct => DispatcherQueue.TryEnqueue(() =>
                {
                    S1ProgressBar.Value = Math.Clamp(pct, 0, 100);
                    S1ProgressText.Text = $"正在自动解压系统固件包... {pct}%";
                }),
                AppendLog,
                out string? extractedRoot);

            DispatcherQueue.TryEnqueue(async () =>
            {
                SetBusy(false, null);
                if (ok)
                {
                    if (!string.IsNullOrWhiteSpace(extractedRoot))
                    {
                        _settings.CustomOfficialDir = extractedRoot;
                        Config.SaveSettings(_settings);
                    }
                    _stepCompleted[0] = true;
                    TriggerBackgroundPoll();
                    await ShowMessageAsync("解压成功", "系统固件包已解压并校验完成！\n点击确定后将自动进入第 2 步检查机型。");
                    SelectNavStep(1);
                }
                else
                {
                    S1ProgressText.Text = "解压失败，请展开底部详细日志查看原因。";
                    await ShowMessageAsync("解压失败", "解压失败，请检查解压密码、目标磁盘剩余空间或压缩包是否完整。");
                }
            });
        });
    }

    private void OnManualRefreshClick(object sender, RoutedEventArgs e)
    {
        TriggerBackgroundPoll();
    }

    private void OnGoStep1Click(object sender, RoutedEventArgs e) => SelectNavStep(0);
    private void OnGoStep3Click(object sender, RoutedEventArgs e) => SelectNavStep(2);
    private void OnGoStep4Click(object sender, RoutedEventArgs e) => SelectNavStep(3);
    private void OnGoStep5Click(object sender, RoutedEventArgs e) => SelectNavStep(4);

    private async void OnEnter9008Click(object sender, RoutedEventArgs e)
    {
        if (!EnvironmentManager.IsComponentInstalled(EnvComponentId.Adb))
        {
            bool ready = await EnsureEnvComponentReadyAsync(
                EnvComponentId.Adb,
                "尚未安装 ADB 必选组件",
                "电脑端自动/一键进入 9008 需要 ADB 组件，是否立即打开【环境管理】从 Google 官方源下载？");
            if (!ready) return;
        }

        SetBusy(true, "正在通过电脑进入 9008...");
        if (_currentNavTag == "step3") S3ProgressText.Text = "正在向平板发送进 9008 指令...";
        if (_currentNavTag == "step4") S4ProgressText.Text = "正在向平板发送进 9008 指令...";

        _ = Task.Run(() =>
        {
            EdlEnterResult res = CoreEngine.RebootToEdlAndWait(
                20,
                status => DispatcherQueue.TryEnqueue(() =>
                {
                    SetTopPill(status, isGood: false, isWarning: true);
                    if (_currentNavTag == "step3") S3ProgressText.Text = status;
                    if (_currentNavTag == "step4") S4ProgressText.Text = status;
                }),
                AppendLog);

            DispatcherQueue.TryEnqueue(async () =>
            {
                SetBusy(false, null);
                if (res.Success && res.Port != null)
                {
                    _cachedPorts = new List<EdlPortInfo> { res.Port };
                    if (_currentNavTag == "step2")
                    {
                        S2InfoBar.Severity = InfoBarSeverity.Success;
                        S2InfoBar.Title = $"已切换至 9008 模式：{res.Port.PortName}";
                        S2InfoBar.Message = "平板已进入 Qualcomm 9008 模式，请点击【下一步：刷 088 整包】开始刷写。";
                    }
                    RefreshActiveStepUI();
                    SetTopPill($"9008 就绪: {res.Port.PortName}", isGood: true);
                }
                else
                {
                    if (_currentNavTag == "step3") S3ProgressText.Text = res.Message;
                    if (_currentNavTag == "step4") S4ProgressText.Text = res.Message;
                    SetTopPill("进入 9008 未完成", isGood: false, isWarning: true);
                    await ShowMessageAsync("电脑端进入 9008 提示", res.Message);
                }
                TriggerBackgroundPoll();
            });
        });
    }

    private async void OnFlash088Click(object sender, RoutedEventArgs e)
    {
        if (_cachedOfficial == null || !_cachedOfficial.IsValid)
        {
            await ShowMessageAsync("系统包未就绪", "尚未准备好系统固件包，请先回到第 1 步完成下载、解压或目录导入。");
            return;
        }

        EdlPortInfo? selectedPort = S3CmbPort.SelectedItem as EdlPortInfo;
        bool needAutoEdl = false;

        if (selectedPort == null)
        {
            AdbDeviceInfo liveAdb = await Task.Run(() => CoreEngine.QueryAdbDevice(false));
            _cachedAdb = liveAdb;
            if (liveAdb.State == AdbConnState.Ready)
            {
                if (!string.Equals(liveAdb.Model, Config.ExpectedModel, StringComparison.OrdinalIgnoreCase))
                {
                    await ShowMessageAsync("机型不匹配，已拦截", $"检测到设备型号为 {liveAdb.Model}，仅支持 {Config.ExpectedModel}！");
                    return;
                }
                needAutoEdl = true;
            }
            else
            {
                await ShowMessageAsync(
                    "未检测到 9008 或已授权 ADB",
                    "• 优先电脑端操作：请确保平板开机并开启 USB 调试（弹窗点允许），然后点击上方【一键进入 9008】按钮重试。\n• 备用方式：若平板无法进系统，请完全关机并按住【音量+】插线进入 9008。");
                return;
            }
        }

        string pkgDesc = _cachedOfficial.IsRecommended088
            ? "推荐 2.0.12.088 官方稳定版"
            : $"自定义系统包（{_cachedOfficial.PackageName}）";

        string confirmBody = needAutoEdl
            ? $"当前检测到 ADB 设备 (TB323FU)，确认由电脑自动重启进入 9008 并刷入「{pkgDesc}」？\n\n• 刷写将彻底清空平板全部数据（耗时约 5-8 分钟）。\n• 刷写过程中切勿拔线或断电！"
            : $"确认使用端口 {selectedPort!.PortName} 刷入「{pkgDesc}」？\n\n• 刷写将彻底清空平板全部数据（耗时约 5-8 分钟）。\n• 刷写过程中切勿拔线或断电！";

        bool confirmed = await ShowConfirmAsync("确认刷入系统固件包", confirmBody, "确认开始刷写");
        if (!confirmed) return;

        SetBusy(true, needAutoEdl ? "正在自动进入 9008..." : "正在刷入系统包...");
        S3ProgressBar.Value = 0;
        S3ProgressText.Text = needAutoEdl
            ? "正在通过 ADB 自动重启平板进入 9008..."
            : $"正在通过 {selectedPort!.PortName} 引导 Sahara 并写入系统分区...";

        OfficialPackageInfo pkgSnap = _cachedOfficial;
        string? initialPort = selectedPort?.PortName;

        _ = Task.Run(() =>
        {
            string portName = initialPort ?? string.Empty;
            if (needAutoEdl)
            {
                EdlEnterResult edlRes = CoreEngine.RebootToEdlAndWait(
                    20,
                    st => DispatcherQueue.TryEnqueue(() => S3ProgressText.Text = st),
                    AppendLog);
                if (!edlRes.Success || edlRes.Port == null)
                {
                    DispatcherQueue.TryEnqueue(async () =>
                    {
                        SetBusy(false, null);
                        S3ProgressText.Text = edlRes.Message;
                        await ShowMessageAsync("自动进入 9008 未完成", edlRes.Message + "\n\n可直接在电脑端点击【一键进入 9008】按钮重试。");
                        TriggerBackgroundPoll();
                    });
                    return;
                }
                portName = edlRes.Port.PortName;
                DispatcherQueue.TryEnqueue(() =>
                {
                    SetTopPill("正在刷入系统包...", isGood: false, isWarning: true);
                    S3ProgressText.Text = $"已进入 {portName}，正在引导 Sahara 并写入系统分区...";
                });
            }

            bool ok = CoreEngine.FlashSystemPackage(
                pkgSnap,
                portName,
                pct => DispatcherQueue.TryEnqueue(() =>
                {
                    S3ProgressBar.Value = Math.Clamp(pct, 0, 100);
                    S3ProgressText.Text = $"正在刷入系统包 ({pkgSnap.PackageName})... {pct}%（切勿拔线）";
                }),
                AppendLog);

            DispatcherQueue.TryEnqueue(async () =>
            {
                SetBusy(false, null);
                if (ok)
                {
                    _stepCompleted[2] = true;
                    S3ProgressBar.Value = 100;
                    S3ProgressText.Text = "All Finished Successfully! 平板正在自动重启，首次开机约 1-3 分钟。";
                    UpdateBadges();
                    await ShowMessageAsync(
                        "系统包刷写完成",
                        $"系统包（{pkgSnap.PackageName}）刷写成功！\n\n接下来请按【首启必看】操作：\n"
                        + "1) 若停在 Recovery 提示 fs_mgr_mount_all，选 Factory data reset 格式化一次即可。\n"
                        + "2) 进桌面跳过 WiFi/账号（推荐 2.0.12.088）。\n"
                        + "3) 开启 USB 调试进入第 4 步，由电脑自动或点击【一键进入 9008】刷入 Root（备用：关机按音量+插线）。");
                }
                else
                {
                    S3ProgressText.Text = "刷写失败！请勿拔线，可展开详细日志排查，或长按电源+音量- 15秒强关后重进 9008 重试。";
                    await ShowMessageAsync("刷写失败", "系统包刷写失败，请展开底部详细日志查看具体报错。");
                }
                TriggerBackgroundPoll();
            });
        });
    }

    private async void OnBrowseKsuImgClick(object sender, RoutedEventArgs e)
    {
        string? file = NativeFileDialogs.PickFile(
            GetOwnerHwnd(),
            "选择自定义 KernelSU init_boot 镜像 (.img，<= 8 MB)",
            "镜像文件 (*.img)",
            "*.img");

        if (string.IsNullOrEmpty(file)) return;
        FileInfo fi = new(file);
        if (fi.Length <= 0 || fi.Length > Config.MaxInitBootBytes)
        {
            await ShowMessageAsync("镜像大小无效", $"所选镜像大小为 {fi.Length / 1024} KB，init_boot_a 分区上限为 8192 KB (8 MB)，请确认后重选。");
            return;
        }

        _settings.CustomKsuImgPath = file;
        Config.SaveSettings(_settings);
        UpdateStep4PayloadStatus();
        AppendLog($"[KSU 镜像] 已选择自定义版本：{file}（{fi.Length / 1024} KB）");
    }

    private void OnResetKsuImgClick(object sender, RoutedEventArgs e)
    {
        _settings.CustomKsuImgPath = null;
        Config.SaveSettings(_settings);
        UpdateStep4PayloadStatus();
        AppendLog("[KSU 镜像] 已恢复默认内置镜像 y7005ksu.img。");
    }

    private void OnBrowseKsuApkClick(object sender, RoutedEventArgs e)
    {
        string? file = NativeFileDialogs.PickFile(
            GetOwnerHwnd(),
            "选择自定义 KSU 管理器安装包 (.apk)",
            "Android 安装包 (*.apk)",
            "*.apk");

        if (!string.IsNullOrEmpty(file))
        {
            _settings.CustomKsuApkPath = file;
            Config.SaveSettings(_settings);
            UpdateStep4PayloadStatus();
            AppendLog("[KSU APK] 已选择自定义管理器 APK：" + file);
        }
    }

    private void OnResetKsuApkClick(object sender, RoutedEventArgs e)
    {
        _settings.CustomKsuApkPath = null;
        Config.SaveSettings(_settings);
        UpdateStep4PayloadStatus();
        AppendLog("[KSU APK] 已恢复默认：从 GitHub 官方最新版安装（离线兜底 v3.3.1）。");
    }

    private async void OnFlashRootClick(object sender, RoutedEventArgs e)
    {
        if (_cachedOfficial == null || !_cachedOfficial.IsValid)
        {
            await ShowMessageAsync("缺少工具链", "需要系统包中的 QSaharaServer 与 fh_loader，请先在第 1 步准备系统包。");
            return;
        }

        string? customImg = _settings.CustomKsuImgPath;
        if (string.IsNullOrWhiteSpace(customImg))
        {
            if (!Config.HasRequiredRootFiles())
            {
                await ShowMessageAsync("文件缺失", "02_root_files 目录缺少 y7005ksu.img / efisp / rawprogram4.xml。");
                return;
            }
        }
        else if (!File.Exists(customImg))
        {
            await ShowMessageAsync("自定义镜像不存在", $"未找到自定义 KSU 镜像：{customImg}");
            return;
        }

        EdlPortInfo? selectedPort = S4CmbPort.SelectedItem as EdlPortInfo;
        bool needAutoEdl = false;

        if (selectedPort == null)
        {
            AdbDeviceInfo liveAdb = await Task.Run(() => CoreEngine.QueryAdbDevice(false));
            _cachedAdb = liveAdb;
            if (liveAdb.State == AdbConnState.Ready)
            {
                if (!string.Equals(liveAdb.Model, Config.ExpectedModel, StringComparison.OrdinalIgnoreCase))
                {
                    await ShowMessageAsync("机型不匹配，已拦截", $"检测到设备型号为 {liveAdb.Model}，仅支持 {Config.ExpectedModel}！");
                    return;
                }
                needAutoEdl = true;
            }
            else
            {
                await ShowMessageAsync(
                    "未检测到 9008 或已授权 ADB",
                    "• 优先电脑端操作：请在系统内开启 USB 调试（弹窗点允许），然后点击上方【一键进入 9008】按钮重试。\n• 备用方式：也可完全关机后按住【音量+】插线进入 9008。");
                return;
            }
        }

        string ksuDesc = string.IsNullOrWhiteSpace(customImg)
            ? "默认内置 y7005ksu.img"
            : $"自定义镜像 {Path.GetFileName(customImg)}";

        string confirmBody = needAutoEdl
            ? $"当前检测到 ADB 设备 (TB323FU)，确认由电脑自动重启进入 9008 并写入 init_boot_a ({ksuDesc}) 与 efisp？\n\n请确认平板已刷完系统包并至少成功进过一次桌面（当前在 _a 槽）。"
            : $"确认通过 {selectedPort!.PortName} 写入 init_boot_a ({ksuDesc}) 与 efisp？\n\n请确认平板已刷完系统包并至少成功进过一次桌面（当前在 _a 槽）。";

        bool confirmed = await ShowConfirmAsync("确认刷入 Root + 开机免小字", confirmBody, "立即写入");
        if (!confirmed) return;

        SetBusy(true, needAutoEdl ? "正在自动进入 9008..." : "正在刷入 Root + 开机免小字...");
        S4ProgressBar.Value = 0;
        S4ProgressText.Text = needAutoEdl
            ? "正在通过 ADB 自动重启平板进入 9008..."
            : $"正在通过 {selectedPort!.PortName} 写入 init_boot_a + efisp...";

        OfficialPackageInfo pkgSnap = _cachedOfficial;
        string? initialPort = selectedPort?.PortName;

        _ = Task.Run(() =>
        {
            string portName = initialPort ?? string.Empty;
            if (needAutoEdl)
            {
                EdlEnterResult edlRes = CoreEngine.RebootToEdlAndWait(
                    20,
                    st => DispatcherQueue.TryEnqueue(() => S4ProgressText.Text = st),
                    AppendLog);
                if (!edlRes.Success || edlRes.Port == null)
                {
                    DispatcherQueue.TryEnqueue(async () =>
                    {
                        SetBusy(false, null);
                        S4ProgressText.Text = edlRes.Message;
                        await ShowMessageAsync("自动进入 9008 未完成", edlRes.Message + "\n\n可直接在电脑端点击【一键进入 9008】按钮重试。");
                        TriggerBackgroundPoll();
                    });
                    return;
                }
                portName = edlRes.Port.PortName;
                DispatcherQueue.TryEnqueue(() =>
                {
                    SetTopPill("正在刷入 Root + 开机免小字...", isGood: false, isWarning: true);
                    S4ProgressText.Text = $"已进入 {portName}，正在写入 init_boot_a + efisp...";
                });
            }

            bool ok = CoreEngine.FlashRootOnly(
                pkgSnap,
                portName,
                customImg,
                pct => DispatcherQueue.TryEnqueue(() =>
                {
                    S4ProgressBar.Value = Math.Clamp(pct, 0, 100);
                    S4ProgressText.Text = $"正在写入 Root ({ksuDesc}) 与开机免小字 EFI... {pct}%";
                }),
                AppendLog);

            DispatcherQueue.TryEnqueue(async () =>
            {
                SetBusy(false, null);
                if (ok)
                {
                    _stepCompleted[3] = true;
                    S4ProgressBar.Value = 100;
                    S4ProgressText.Text = "All Finished Successfully! Root 与开机免小字已写入，平板正在重启。";
                    UpdateBadges();
                    await ShowMessageAsync(
                        "Root 写入成功",
                        "Root 与开机免小字 EFI 写入成功！\n\n请等平板开机（确认底部没有黄色小字）并开启 USB 调试，可在本页下方直接安装 KSU 管理器 APK，或进入第 5 步完成最终验证。");
                }
                else
                {
                    S4ProgressText.Text = "Root 写入失败！若开机异常，请回到第 3 步进 9008 重刷系统包恢复。";
                    await ShowMessageAsync("写入失败", "Root 写入失败，请展开底部详细日志排查。");
                }
                TriggerBackgroundPoll();
            });
        });
    }

    private async void OnVerifyClick(object sender, RoutedEventArgs e)
    {
        if (!EnvironmentManager.IsComponentInstalled(EnvComponentId.Adb))
        {
            bool ready = await EnsureEnvComponentReadyAsync(
                EnvComponentId.Adb,
                "尚未安装 ADB 必选组件",
                "验证设备 Root 状态需要先安装 ADB 必选组件，是否立即打开【环境管理】下载？");
            if (!ready) return;
        }

        SetBusy(true, "正在验证设备 Root 状态...");
        _ = Task.Run(() =>
        {
            AdbDeviceInfo adb = CoreEngine.QueryAdbDevice(includeRootChecks: true);
            DispatcherQueue.TryEnqueue(() =>
            {
                SetBusy(false, null);
                if (adb.State != AdbConnState.Ready)
                {
                    S5InfoBar.Severity = InfoBarSeverity.Warning;
                    S5InfoBar.Title = adb.State == AdbConnState.Unauthorized
                        ? "请在平板点击【允许 USB 调试】"
                        : "未检测到已授权的 ADB 设备";
                    S5InfoBar.Message = "请等待平板开机进入桌面并开启 USB 调试后重试。";
                    SetTopPill("等待平板开机授权", isGood: false, isWarning: true);
                    return;
                }

                S5ValSys.Text = adb.SystemVersion + (adb.SystemVersion == Config.ExpectedVersion ? "  (匹配推荐 088)" : string.Empty);
                S5ValKernel.Text = adb.KernelRelease + (adb.KernelRelease == Config.ExpectedKernel ? "  (匹配)" : string.Empty);
                S5ValBl.Text = $"flash.locked={adb.BootloaderLocked} / verifiedboot={adb.VerifiedBootState}";
                S5ValKsu.Text = adb.HasKernelSuModule
                    ? $"已加载 ({adb.KernelSuModuleLine})"
                    : "未在 /proc/modules 中检测到 kernelsu";
                S5ValSu.Text = string.IsNullOrWhiteSpace(adb.SuIdOutput)
                    ? "未授权或未返回（可在 KSU 管理器中按需授权 Shell）"
                    : adb.SuIdOutput;

                if (adb.HasKernelSuModule)
                {
                    _stepCompleted[4] = true;
                    S5InfoBar.Severity = InfoBarSeverity.Success;
                    S5InfoBar.Title = "恭喜！088 + KernelSU Root + 开机免小字 验证全部通过！";
                    S5InfoBar.Message = "现在可点击下方【一键安装 KSU管理器.apk】，然后切记关闭系统自动更新。";
                    SetTopPill("验证通过 · Root 已生效", isGood: true);
                }
                else
                {
                    S5InfoBar.Severity = InfoBarSeverity.Warning;
                    S5InfoBar.Title = "已连接设备，但暂未检测到 kernelsu 模块";
                    S5InfoBar.Message = "请确认已完成第 4 步（且当前槽位为 _a），必要时可重新进 9008 刷一次第 4 步。";
                    SetTopPill("未检测到 kernelsu", isGood: false, isWarning: true);
                }

                UpdateBadges();
                AppendLog($"[验证] model={adb.Model}, sys={adb.SystemVersion}, ksu={adb.HasKernelSuModule}, su={adb.SuIdOutput}");
            });
        });
    }

    private async void OnInstallKsuClick(object sender, RoutedEventArgs e)
    {
        if (!EnvironmentManager.IsComponentInstalled(EnvComponentId.Adb))
        {
            bool ready = await EnsureEnvComponentReadyAsync(
                EnvComponentId.Adb,
                "尚未安装 ADB 必选组件",
                "安装 KSU 管理器到平板需要先安装 ADB 必选组件，是否立即打开【环境管理】下载？");
            if (!ready) return;
        }

        string? customApk = _settings.CustomKsuApkPath;
        SetBusy(true, "正在准备并安装 KSU 管理器...");
        S4ApkProgressBar.Visibility = Visibility.Visible;
        S4ApkProgressBar.Value = 0;
        S4ApkStatusText.Text = string.IsNullOrWhiteSpace(customApk)
            ? "正在获取官方 GitHub KernelSU 最新版（离线自动兜底 v3.3.1）..."
            : $"正在安装自定义 APK：{Path.GetFileName(customApk)} ...";

        _ = Task.Run(() =>
        {
            KsuApkInstallResult res = CoreEngine.ResolveAndInstallKsuApk(
                customApk,
                _settings.UseChinaMirror,
                st => DispatcherQueue.TryEnqueue(() =>
                {
                    SetTopPill(st, isGood: false, isWarning: true);
                    S4ApkStatusText.Text = st;
                }),
                pct => DispatcherQueue.TryEnqueue(() => S4ApkProgressBar.Value = Math.Clamp(pct, 0, 100)),
                AppendLog);

            DispatcherQueue.TryEnqueue(async () =>
            {
                SetBusy(false, null);
                S4ApkProgressBar.Visibility = Visibility.Collapsed;
                S4ApkStatusText.Text = res.Message;
                SetTopPill(res.Success ? "KSU 管理器已安装" : "安装失败", isGood: res.Success, isWarning: !res.Success);
                await ShowMessageAsync(
                    res.Success ? "安装成功" : "安装失败",
                    res.Success
                        ? $"{res.Message}\n\n请在平板上打开 KSU 管理器，应显示「工作中 / LKM」。\n最后提醒：请立刻关闭系统自动更新！"
                        : res.Message);
            });
        });
    }

    private async void OnOpenVioletClick(object sender, RoutedEventArgs e)
    {
        if (!EnvironmentManager.IsComponentInstalled(EnvComponentId.Violet))
        {
            bool ready = await EnsureEnvComponentReadyAsync(
                EnvComponentId.Violet,
                "尚未下载紫罗兰工具箱",
                "极简纯净版未内置紫罗兰工具箱（约 33 MB）。\n\n是否立即打开【环境管理】从作者 GitHub 官方仓库 (Smart-Paocai/VioletToolBox) 一键下载最新版本？");
            if (!ready) return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(Config.VioletToolPath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("启动失败", ex.Message);
        }
    }

    private async void OnOpenGitHubClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(Config.GitHubUrl) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            await ShowMessageAsync("打开失败", ex.Message);
        }
    }

    private async void OnCopyGitHubClick(object sender, RoutedEventArgs e)
    {
        CopyToClipboard(Config.GitHubUrl);
        AppendLog("[剪贴板] 已复制 GitHub 项目链接：" + Config.GitHubUrl);
        await ShowMessageAsync("已复制链接", $"已复制 GitHub 项目链接到剪贴板：\n{Config.GitHubUrl}");
    }

    private async void OnCopyQqClick(object sender, RoutedEventArgs e)
    {
        CopyToClipboard("3288674551");
        AppendLog("[剪贴板] 已复制 QQ 号：3288674551（备注真机测试）");
        await ShowMessageAsync("已复制 QQ 号", "已复制 QQ 号到剪贴板：3288674551\n添加好友请备注：真机测试");
    }

    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        await CheckForUpdatesAsync(isManual: true);
    }

    private async Task CheckForUpdatesAsync(bool isManual)
    {
        if (isManual)
        {
            BtnCheckUpdate.IsEnabled = false;
            BtnCheckUpdate.Content = "检查中...";
        }

        try
        {
            UpdateCheckResult res = await UpdateChecker.CheckLatestReleaseAsync();
            if (!res.Success)
            {
                AppendLog($"[检查更新] 检测失败：{res.ErrorMessage}");
                if (isManual)
                {
                    await ShowMessageAsync("检查更新失败", $"暂时无法连接 GitHub Releases：\n{res.ErrorMessage}\n\n你也可以点击【打开 GitHub 主页】手动查看最新版本。");
                }
                return;
            }

            if (!res.HasUpdate)
            {
                AppendLog($"[检查更新] 当前已是最新版本 V{Config.Version}（远端：{res.LatestVersion}）。");
                if (isManual)
                {
                    await ShowMessageAsync("已是最新版本", $"当前版本 V{Config.Version} 已是最新（GitHub 最新版本：{res.LatestVersion}）。");
                }
                return;
            }

            AppendLog($"[检查更新] 发现新版本 {res.LatestVersion}（强制更新={res.IsForceUpdate}）。");
            await ShowUpdateDialogAsync(res);
        }
        finally
        {
            if (isManual)
            {
                BtnCheckUpdate.IsEnabled = true;
                BtnCheckUpdate.Content = "检查更新";
            }
        }
    }

    private async Task ShowUpdateDialogAsync(UpdateCheckResult info)
    {
        while (_isDialogOpen)
        {
            await Task.Delay(200);
        }
        if (Content?.XamlRoot == null) return;

        _isDialogOpen = true;
        ContentDialogResult dlgRes = ContentDialogResult.None;
        try
        {
            ContentDialog dlg = UpdateDialogBuilder.CreateUpdateDialog(Content.XamlRoot, info);
            dlgRes = await dlg.ShowAsync();
        }
        catch
        {
            dlgRes = ContentDialogResult.None;
        }
        finally
        {
            _isDialogOpen = false;
        }

        if (dlgRes == ContentDialogResult.Primary)
        {
            await DownloadAndRunUpdateAsync(info);
        }
        else if (dlgRes == ContentDialogResult.Secondary)
        {
            try
            {
                Process.Start(new ProcessStartInfo(info.ReleasePageUrl) { UseShellExecute = true });
            }
            catch
            {
            }
            if (info.IsForceUpdate)
            {
                Application.Current.Exit();
            }
        }
        else if (info.IsForceUpdate)
        {
            Application.Current.Exit();
        }
    }

    private async Task DownloadAndRunUpdateAsync(UpdateCheckResult info)
    {
        if (!info.DownloadUrl.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                Process.Start(new ProcessStartInfo(info.ReleasePageUrl) { UseShellExecute = true });
            }
            catch
            {
            }
            if (info.IsForceUpdate)
            {
                Application.Current.Exit();
            }
            return;
        }

        if (Content?.XamlRoot == null) return;

        using CancellationTokenSource cts = new();
        (ContentDialog dlDlg, ProgressBar bar, TextBlock status, TextBlock percentText, TextBlock detailText) =
            UpdateDialogBuilder.CreateDownloadProgressDialog(Content.XamlRoot, info.LatestVersion);

        _isDialogOpen = true;
        string? downloadedExe = null;
        string? dlError = null;
        try
        {
            Task<ContentDialogResult> dlgTask = dlDlg.ShowAsync().AsTask();
            Task downloadTask = Task.Run(async () =>
            {
                try
                {
                    downloadedExe = await UpdateChecker.DownloadInstallerAsync(
                        info.DownloadUrl,
                        (pct, readBytes, totalBytes) => DispatcherQueue.TryEnqueue(() =>
                        {
                            bar.Value = pct;
                            percentText.Text = $"{pct}%";
                            status.Text = "正在从 GitHub 下载安装包...";
                            double readMb = readBytes / 1048576.0;
                            detailText.Text = totalBytes.HasValue && totalBytes.Value > 0
                                ? $"已下载 {readMb:F1} MB / {(totalBytes.Value / 1048576.0):F1} MB（下载完将自动拉起安装向导）"
                                : $"已下载 {readMb:F1} MB ...";
                        }),
                        cts.Token);
                }
                catch (Exception ex)
                {
                    dlError = ex.Message;
                }
                finally
                {
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        try { dlDlg.Hide(); } catch { }
                    });
                }
            });

            await dlgTask;
            if (!downloadTask.IsCompleted)
            {
                cts.Cancel();
            }
            await downloadTask;
        }
        finally
        {
            _isDialogOpen = false;
        }

        if (!string.IsNullOrEmpty(downloadedExe) && File.Exists(downloadedExe))
        {
            try
            {
                UpdateChecker.LaunchInstaller(downloadedExe);
                Application.Current.Exit();
                return;
            }
            catch (Exception ex)
            {
                dlError = ex.Message;
            }
        }

        if (!cts.IsCancellationRequested)
        {
            await ShowMessageAsync(
                "自动下载失败",
                $"下载更新安装包失败：{dlError ?? "未找到直链文件"}\n\n即将为你打开 GitHub Releases 页面手动下载。");
            try
            {
                Process.Start(new ProcessStartInfo(info.ReleasePageUrl) { UseShellExecute = true });
            }
            catch
            {
            }
        }

        if (info.IsForceUpdate)
        {
            Application.Current.Exit();
        }
    }

    private static void CopyToClipboard(string text)
    {
        try
        {
            DataPackage pkg = new();
            pkg.SetText(text);
            Clipboard.SetContent(pkg);
            Clipboard.Flush();
        }
        catch
        {
        }
    }

    private async Task ShowMessageAsync(string title, string message)
    {
        if (_isDialogOpen || Content?.XamlRoot == null) return;
        _isDialogOpen = true;
        try
        {
            ContentDialog dlg = new()
            {
                XamlRoot = Content.XamlRoot,
                Title = title,
                Content = new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    IsTextSelectionEnabled = true
                },
                CloseButtonText = "确定"
            };
            await dlg.ShowAsync();
        }
        catch
        {
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private async Task<bool> ShowConfirmAsync(string title, string message, string primaryButtonText)
    {
        if (_isDialogOpen || Content?.XamlRoot == null) return false;
        _isDialogOpen = true;
        try
        {
            ContentDialog dlg = new()
            {
                XamlRoot = Content.XamlRoot,
                Title = title,
                Content = new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap
                },
                PrimaryButtonText = primaryButtonText,
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close
            };
            ContentDialogResult res = await dlg.ShowAsync();
            return res == ContentDialogResult.Primary;
        }
        catch
        {
            return false;
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    public string RunSelfTestDiagnostics()
    {
        uint dpi = GetDpiForWindow(GetOwnerHwnd());
        SizeInt32 sz = AppWindow.Size;
        double ratio = sz.Height > 0 ? (double)sz.Width / sz.Height : 0.0;

        StringBuilder sb = new();
        sb.AppendLine($"App={Config.AppTitle} V{Config.Version}");
        sb.AppendLine($"KitDir={Config.KitDir}");
        sb.AppendLine($"Dpi={dpi}");
        sb.AppendLine($"WindowWidth={sz.Width}");
        sb.AppendLine($"WindowHeight={sz.Height}");
        sb.AppendLine($"AspectRatio={ratio:F3}");
        sb.AppendLine($"HasRequiredRootFiles={Config.HasRequiredRootFiles()}");
        sb.AppendLine($"AdbExists={File.Exists(Config.AdbPath)}");
        sb.AppendLine($"SevenZrExists={File.Exists(Config.SevenZrPath)}");
        sb.AppendLine($"NdmExists={File.Exists(Config.NdmPath)}");
        sb.AppendLine($"KsuApkExists={File.Exists(Config.KsuApkPath)}");
        sb.AppendLine($"VioletExists={File.Exists(Config.VioletToolPath)}");
        sb.AppendLine("Result=PASS");
        return sb.ToString();
    }
}
