using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Y700FlashTool;

internal static class EnvSetupDialogBuilder
{
    private static Brush? TryGetThemeBrush(string key)
    {
        if (Application.Current?.Resources != null && Application.Current.Resources.TryGetValue(key, out object val) && val is Brush b)
        {
            return b;
        }
        return null;
    }

    public static async Task<bool> ShowAsync(
        XamlRoot xamlRoot,
        DispatcherQueue dispatcherQueue,
        AppSettings settings,
        bool isFirstRun,
        Action<string>? log,
        EnvComponentId? highlightComponent = null)
    {
        bool isDark = Application.Current?.RequestedTheme == ApplicationTheme.Dark;
        if (xamlRoot.Content is FrameworkElement fe)
        {
            isDark = fe.ActualTheme == ElementTheme.Dark;
        }

        Color accentSolid = isDark ? Color.FromArgb(255, 96, 205, 255) : Color.FromArgb(255, 0, 103, 192);
        Color heroTint = isDark ? Color.FromArgb(40, 0, 120, 212) : Color.FromArgb(20, 0, 120, 212);
        Color heroBorder = isDark ? Color.FromArgb(96, 96, 205, 255) : Color.FromArgb(72, 0, 103, 192);
        Color greenColor = isDark ? Color.FromArgb(255, 108, 203, 95) : Color.FromArgb(255, 16, 124, 16);
        Color warnColor = isDark ? Color.FromArgb(255, 255, 160, 80) : Color.FromArgb(255, 196, 62, 0);

        double availableHeight = xamlRoot.Size.Height > 0
            ? Math.Clamp(xamlRoot.Size.Height - 230, 300, 500)
            : 430;

        Grid root = new()
        {
            RowSpacing = 10,
            MinWidth = 490,
            MaxHeight = availableHeight
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 1. 顶部 Hero 说明卡片
        Grid heroGrid = new() { ColumnSpacing = 14 };
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Border iconBadge = new()
        {
            Width = 42,
            Height = 42,
            CornerRadius = new CornerRadius(21),
            Background = new SolidColorBrush(accentSolid),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new FontIcon
            {
                Glyph = "\uE713",
                FontSize = 19,
                Foreground = new SolidColorBrush(isDark ? Colors.Black : Colors.White)
            }
        };
        Grid.SetColumn(iconBadge, 0);
        heroGrid.Children.Add(iconBadge);

        StackPanel heroText = new() { Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        heroText.Children.Add(new TextBlock
        {
            Text = isFirstRun ? "首次启动 · 初始化运行环境" : "运行环境组件管理（按需下载）",
            FontSize = 15.5,
            FontWeight = FontWeights.SemiBold
        });
        heroText.Children.Add(new TextBlock
        {
            Text = "本版本采用极简纯净打包，第三方依赖从官方源或 GitHub 按需下载并保存在用户目录（升级免重下）。ADB 为必选核心组件。",
            FontSize = 12.2,
            TextWrapping = TextWrapping.Wrap,
            Foreground = TryGetThemeBrush("TextFillColorSecondaryBrush")
        });
        Grid.SetColumn(heroText, 1);
        heroGrid.Children.Add(heroText);

        Border heroCard = new()
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 10, 14, 10),
            Background = new SolidColorBrush(heroTint),
            BorderBrush = new SolidColorBrush(heroBorder),
            BorderThickness = new Thickness(1),
            Child = heroGrid
        };
        Grid.SetRow(heroCard, 0);
        root.Children.Add(heroCard);

        // 2. 下载通道切换栏（国内镜像加速 / 官方直链）
        Grid mirrorGrid = new() { ColumnSpacing = 12 };
        mirrorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        mirrorGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        mirrorGrid.Children.Add(new TextBlock
        {
            Text = "GitHub 下载线路",
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });

        ComboBox cmbMirror = new()
        {
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        cmbMirror.Items.Add("国内镜像加速（推荐，自动加速 GitHub）");
        cmbMirror.Items.Add("官方直链（直连 github.com）");
        cmbMirror.SelectedIndex = settings.UseChinaMirror ? 0 : 1;
        cmbMirror.SelectionChanged += (_, _) =>
        {
            settings.UseChinaMirror = cmbMirror.SelectedIndex == 0;
            Config.SaveSettings(settings);
        };
        Grid.SetColumn(cmbMirror, 1);
        mirrorGrid.Children.Add(cmbMirror);

        Border mirrorCard = new()
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 9, 14, 9),
            Background = TryGetThemeBrush("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = TryGetThemeBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            Child = mirrorGrid
        };
        Grid.SetRow(mirrorCard, 1);
        root.Children.Add(mirrorCard);

        // 3. 组件勾选卡片列表
        List<EnvComponentSpec> specs = EnvironmentManager.GetComponentSpecs();
        Dictionary<EnvComponentId, ComponentRowRefs> rowMap = new();
        StackPanel listPanel = new() { Spacing = 8 };

        foreach (EnvComponentSpec spec in specs)
        {
            bool defaultChecked = spec.IsRequired
                || !spec.IsInstalled
                || (highlightComponent.HasValue && highlightComponent.Value == spec.Id);

            CheckBox chk = new()
            {
                IsChecked = defaultChecked,
                IsEnabled = !spec.IsRequired,
                MinWidth = 24,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -2, 0, 0)
            };

            TextBlock titleTb = new()
            {
                Text = spec.Title,
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border stateBadge = new()
            {
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(7, 2, 7, 2),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock stateBadgeText = new()
            {
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            };
            stateBadge.Child = stateBadgeText;

            void ApplyBadgeState(bool installed, bool required, string? overrideText = null, Color? overrideBg = null)
            {
                if (!string.IsNullOrEmpty(overrideText))
                {
                    stateBadge.Background = new SolidColorBrush(overrideBg ?? accentSolid);
                    stateBadgeText.Text = overrideText;
                    stateBadgeText.Foreground = new SolidColorBrush(Colors.White);
                    return;
                }

                if (installed)
                {
                    stateBadge.Background = new SolidColorBrush(greenColor);
                    stateBadgeText.Text = required ? "必选 · 已就绪" : "已就绪";
                    stateBadgeText.Foreground = new SolidColorBrush(isDark ? Colors.Black : Colors.White);
                }
                else if (required)
                {
                    stateBadge.Background = new SolidColorBrush(warnColor);
                    stateBadgeText.Text = "必选 · 待下载";
                    stateBadgeText.Foreground = new SolidColorBrush(Colors.White);
                }
                else
                {
                    stateBadge.Background = TryGetThemeBrush("SubtleFillColorSecondaryBrush")
                        ?? new SolidColorBrush(Color.FromArgb(40, 128, 128, 128));
                    stateBadgeText.Text = "可选";
                    stateBadgeText.Foreground = TryGetThemeBrush("TextFillColorSecondaryBrush");
                }
            }

            ApplyBadgeState(spec.IsInstalled, spec.IsRequired);

            StackPanel topLine = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
            topLine.Children.Add(titleTb);
            topLine.Children.Add(stateBadge);

            TextBlock descTb = new()
            {
                Text = spec.Description,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Foreground = TryGetThemeBrush("TextFillColorSecondaryBrush")
            };

            TextBlock metaTb = new()
            {
                Text = $"来源：{spec.SourceHint} · 约 {spec.SizeHint.Replace("约 ", "")}",
                FontSize = 11.5,
                Foreground = TryGetThemeBrush("TextFillColorTertiaryBrush") ?? TryGetThemeBrush("TextFillColorSecondaryBrush")
            };

            ProgressBar rowBar = new()
            {
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Visibility = Visibility.Collapsed
            };

            TextBlock rowStatus = new()
            {
                Text = string.Empty,
                FontSize = 11.5,
                Visibility = Visibility.Collapsed,
                TextWrapping = TextWrapping.Wrap
            };

            StackPanel rightStack = new() { Spacing = 4 };
            rightStack.Children.Add(topLine);
            rightStack.Children.Add(descTb);
            rightStack.Children.Add(metaTb);
            rightStack.Children.Add(rowBar);
            rightStack.Children.Add(rowStatus);

            Grid rowGrid = new() { ColumnSpacing = 10 };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(chk, 0);
            Grid.SetColumn(rightStack, 1);
            rowGrid.Children.Add(chk);
            rowGrid.Children.Add(rightStack);

            bool isHighlighted = highlightComponent.HasValue && highlightComponent.Value == spec.Id;
            Border rowCard = new()
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12, 10, 12, 10),
                Background = TryGetThemeBrush("CardBackgroundFillColorDefaultBrush"),
                BorderBrush = isHighlighted ? new SolidColorBrush(accentSolid) : TryGetThemeBrush("CardStrokeColorDefaultBrush"),
                BorderThickness = new Thickness(isHighlighted ? 1.5 : 1),
                Child = rowGrid
            };
            listPanel.Children.Add(rowCard);

            rowMap[spec.Id] = new ComponentRowRefs(spec, chk, rowBar, rowStatus, ApplyBadgeState);
        }

        ScrollViewer sv = new()
        {
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(0, 0, 8, 0),
            Content = listPanel
        };
        Grid.SetRow(sv, 2);
        root.Children.Add(sv);

        TextBlock summaryBanner = new()
        {
            Text = "提示：若部分组件已就绪，可仅勾选缺失或需要更新的项；不勾选不影响程序启动。",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 2),
            Foreground = TryGetThemeBrush("TextFillColorSecondaryBrush")
        };
        Grid.SetRow(summaryBanner, 3);
        root.Children.Add(summaryBanner);

        root.Loaded += (_, _) =>
        {
            MotionEffects.AnimateDialogEntrance(root);
            MotionEffects.AnimateDialogEntrance(listPanel);
        };

        ContentDialog dlg = new()
        {
            XamlRoot = xamlRoot,
            Title = "运行环境准备 (极简纯净版)",
            Content = root,
            PrimaryButtonText = "一键下载所选组件",
            CloseButtonText = isFirstRun ? "暂不下载" : "关闭",
            DefaultButton = ContentDialogButton.Primary
        };
        dlg.Resources["ContentDialogMaxWidth"] = 600d;

        bool isDownloading = false;
        bool anyDownloaded = false;
        CancellationTokenSource? cts = null;

        dlg.Closing += (_, args) =>
        {
            if (isDownloading)
            {
                cts?.Cancel();
                args.Cancel = true;
            }
        };

        dlg.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            if (isDownloading) return;

            List<EnvComponentSpec> selected = specs
                .Where(s => s.IsRequired || rowMap[s.Id].CheckBox.IsChecked == true)
                .ToList();
            if (selected.Count == 0)
            {
                summaryBanner.Text = "请至少勾选一个需要下载的组件。";
                return;
            }

            isDownloading = true;
            cts = new CancellationTokenSource();
            dlg.IsPrimaryButtonEnabled = false;
            dlg.CloseButtonText = "取消下载";
            cmbMirror.IsEnabled = false;
            foreach (ComponentRowRefs r in rowMap.Values)
            {
                r.CheckBox.IsEnabled = false;
            }

            bool allOk = true;
            bool useMirror = cmbMirror.SelectedIndex == 0;

            try
            {
                foreach (EnvComponentSpec spec in selected)
                {
                    if (cts.IsCancellationRequested)
                    {
                        allOk = false;
                        break;
                    }

                    ComponentRowRefs row = rowMap[spec.Id];
                    row.ProgressBar.Visibility = Visibility.Visible;
                    row.ProgressBar.Value = 0;
                    row.StatusText.Visibility = Visibility.Visible;
                    row.StatusText.Text = "准备下载...";
                    row.StatusText.Foreground = TryGetThemeBrush("TextFillColorSecondaryBrush");
                    row.ApplyBadge(false, spec.IsRequired, "下载中", accentSolid);
                    summaryBanner.Text = $"正在下载：{spec.Title} ...";

                    (bool ok, string msg) = await Task.Run(() =>
                        EnvironmentManager.DownloadComponentAsync(
                            spec.Id,
                            useMirror,
                            (pct, readBytes, totalBytes) => dispatcherQueue.TryEnqueue(() =>
                            {
                                row.ProgressBar.Value = pct;
                                double mb = readBytes / 1048576.0;
                                row.StatusText.Text = totalBytes.HasValue && totalBytes.Value > 0
                                    ? $"正在下载... {pct}%（{mb:F1} / {(totalBytes.Value / 1048576.0):F1} MB）"
                                    : $"正在下载... {mb:F1} MB";
                            }),
                            st => dispatcherQueue.TryEnqueue(() => row.StatusText.Text = st),
                            log,
                            cts.Token));

                    spec.IsInstalled = EnvironmentManager.IsComponentInstalled(spec.Id);
                    if (ok)
                    {
                        anyDownloaded = true;
                        row.ProgressBar.Value = 100;
                        row.StatusText.Text = msg;
                        row.StatusText.Foreground = new SolidColorBrush(greenColor);
                        row.ApplyBadge(true, spec.IsRequired, null, null);
                        row.CheckBox.IsChecked = false;
                    }
                    else
                    {
                        allOk = false;
                        row.StatusText.Text = msg;
                        row.StatusText.Foreground = new SolidColorBrush(warnColor);
                        row.ApplyBadge(spec.IsInstalled, spec.IsRequired, "失败", warnColor);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                allOk = false;
            }
            finally
            {
                bool cancelled = cts?.IsCancellationRequested == true;
                cts?.Dispose();
                cts = null;
                isDownloading = false;

                dlg.IsPrimaryButtonEnabled = true;
                dlg.PrimaryButtonText = allOk ? "重新下载/更新" : "重试失败项";
                dlg.CloseButtonText = EnvironmentManager.IsComponentInstalled(EnvComponentId.Adb) ? "完成并进入工具" : "关闭";
                cmbMirror.IsEnabled = true;
                foreach (ComponentRowRefs r in rowMap.Values)
                {
                    r.CheckBox.IsEnabled = !r.Spec.IsRequired;
                }

                if (cancelled)
                {
                    summaryBanner.Text = "已取消剩余组件下载；已完成的项目已保留，可随时重试。";
                }
                else if (allOk)
                {
                    summaryBanner.Text = "所选运行环境组件已全部准备就绪，请点击【完成并进入工具】开始使用！";
                    summaryBanner.Foreground = new SolidColorBrush(greenColor);
                }
                else
                {
                    summaryBanner.Text = "部分组件下载未成功，可尝试切换上方「GitHub 下载线路」后点击【重试失败项】。";
                    summaryBanner.Foreground = new SolidColorBrush(warnColor);
                }
            }
        };

        await dlg.ShowAsync();
        return anyDownloaded;
    }

    private sealed class ComponentRowRefs
    {
        public EnvComponentSpec Spec { get; }
        public CheckBox CheckBox { get; }
        public ProgressBar ProgressBar { get; }
        public TextBlock StatusText { get; }
        public Action<bool, bool, string?, Color?> ApplyBadge { get; }

        public ComponentRowRefs(
            EnvComponentSpec spec,
            CheckBox checkBox,
            ProgressBar progressBar,
            TextBlock statusText,
            Action<bool, bool, string?, Color?> applyBadge)
        {
            Spec = spec;
            CheckBox = checkBox;
            ProgressBar = progressBar;
            StatusText = statusText;
            ApplyBadge = applyBadge;
        }
    }
}
