using System.Text.RegularExpressions;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Y700FlashTool;

internal static class UpdateDialogBuilder
{
    private static readonly FontFamily MonoFont = new("Cascadia Mono, Consolas, Microsoft YaHei UI");

    private static Brush? TryGetThemeBrush(string key)
    {
        if (Application.Current?.Resources != null && Application.Current.Resources.TryGetValue(key, out object val) && val is Brush b)
        {
            return b;
        }
        return null;
    }

    public static ContentDialog CreateUpdateDialog(XamlRoot xamlRoot, UpdateCheckResult info)
    {
        bool isDark = Application.Current?.RequestedTheme == ApplicationTheme.Dark;
        if (xamlRoot.Content is FrameworkElement fe)
        {
            isDark = fe.ActualTheme == ElementTheme.Dark;
        }

        Color heroTint = info.IsForceUpdate
            ? (isDark ? Color.FromArgb(44, 216, 59, 1) : Color.FromArgb(24, 216, 59, 1))
            : (isDark ? Color.FromArgb(44, 0, 120, 212) : Color.FromArgb(22, 0, 120, 212));
        Color heroBorder = info.IsForceUpdate
            ? (isDark ? Color.FromArgb(110, 255, 140, 66) : Color.FromArgb(80, 202, 80, 16))
            : (isDark ? Color.FromArgb(100, 96, 205, 255) : Color.FromArgb(75, 0, 103, 192));
        Color accentSolid = info.IsForceUpdate
            ? (isDark ? Color.FromArgb(255, 255, 148, 77) : Color.FromArgb(255, 196, 62, 0))
            : (isDark ? Color.FromArgb(255, 96, 205, 255) : Color.FromArgb(255, 0, 103, 192));

        double availableHeight = xamlRoot.Size.Height > 0
            ? Math.Clamp(xamlRoot.Size.Height - 230, 300, 500)
            : 430;

        Grid root = new()
        {
            RowSpacing = 12,
            MinWidth = 460,
            MaxHeight = availableHeight
        };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // 1. 顶部 Hero 卡片
        Grid heroGrid = new() { ColumnSpacing = 14 };
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        Border iconBadge = new()
        {
            Width = 44,
            Height = 44,
            CornerRadius = new CornerRadius(22),
            Background = new SolidColorBrush(accentSolid),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new FontIcon
            {
                Glyph = info.IsForceUpdate ? "\uE7BA" : "\uE896",
                FontSize = 20,
                Foreground = new SolidColorBrush(isDark && !info.IsForceUpdate ? Colors.Black : Colors.White)
            }
        };
        Grid.SetColumn(iconBadge, 0);
        heroGrid.Children.Add(iconBadge);

        StackPanel heroTextStack = new() { Spacing = 6, VerticalAlignment = VerticalAlignment.Center };

        StackPanel titleRow = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
        titleRow.Children.Add(new TextBlock
        {
            Text = info.IsForceUpdate ? "发现重要强制更新" : "发现新版本",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleRow.Children.Add(CreatePillBadge(info.LatestVersion, accentSolid, isDark && !info.IsForceUpdate ? Colors.Black : Colors.White));
        if (info.IsForceUpdate)
        {
            titleRow.Children.Add(CreatePillBadge("必须升级", Color.FromArgb(255, 196, 43, 28), Colors.White));
        }
        heroTextStack.Children.Add(titleRow);

        StackPanel versionRow = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
        versionRow.Children.Add(new TextBlock
        {
            Text = $"当前版本 V{Config.Version}",
            FontSize = 12.5,
            Foreground = TryGetThemeBrush("TextFillColorSecondaryBrush"),
            VerticalAlignment = VerticalAlignment.Center
        });
        versionRow.Children.Add(new FontIcon
        {
            Glyph = "\uE72A",
            FontSize = 11,
            Foreground = new SolidColorBrush(accentSolid),
            VerticalAlignment = VerticalAlignment.Center
        });
        versionRow.Children.Add(new TextBlock
        {
            Text = $"目标版本 {info.LatestVersion}",
            FontSize = 12.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(accentSolid),
            VerticalAlignment = VerticalAlignment.Center
        });
        heroTextStack.Children.Add(versionRow);

        Grid.SetColumn(heroTextStack, 1);
        heroGrid.Children.Add(heroTextStack);

        Border heroCard = new()
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(16, 12, 16, 12),
            Background = new SolidColorBrush(heroTint),
            BorderBrush = new SolidColorBrush(heroBorder),
            BorderThickness = new Thickness(1),
            Child = heroGrid
        };
        Grid.SetRow(heroCard, 0);
        root.Children.Add(heroCard);

        // 2. 结构化更新日志分组卡片列表
        string notes = string.IsNullOrWhiteSpace(info.ReleaseNotes)
            ? "详见 GitHub Release 发布说明。"
            : info.ReleaseNotes.Trim();
        if (notes.Length > 4000)
        {
            notes = notes[..4000] + "\n...";
        }

        StackPanel sectionsPanel = new() { Spacing = 10 };
        List<NoteSection> sections = ParseReleaseSections(notes);
        foreach (NoteSection sec in sections)
        {
            sectionsPanel.Children.Add(BuildSectionCard(sec, accentSolid, isDark));
        }

        ScrollViewer scrollViewer = new()
        {
            VerticalAlignment = VerticalAlignment.Stretch,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(0, 0, 8, 0),
            Content = sectionsPanel
        };
        Grid.SetRow(scrollViewer, 1);
        root.Children.Add(scrollViewer);

        root.Loaded += (_, _) =>
        {
            MotionEffects.AnimateDialogEntrance(root);
            MotionEffects.AnimateDialogEntrance(sectionsPanel);
        };

        ContentDialog dlg = new()
        {
            XamlRoot = xamlRoot,
            Title = info.IsForceUpdate ? $"版本安全提示 · 需升级至 {info.LatestVersion}" : $"Y700 一键刷机工具更新 · {info.LatestVersion}",
            Content = root,
            PrimaryButtonText = "立即下载并安装",
            SecondaryButtonText = "浏览器打开",
            CloseButtonText = info.IsForceUpdate ? "退出程序" : "稍后再说",
            DefaultButton = ContentDialogButton.Primary
        };
        dlg.Resources["ContentDialogMaxWidth"] = 580d;
        return dlg;
    }

    public static (ContentDialog Dialog, ProgressBar Bar, TextBlock StatusText, TextBlock PercentText, TextBlock DetailText)
        CreateDownloadProgressDialog(XamlRoot xamlRoot, string latestVersion)
    {
        bool isDark = Application.Current?.RequestedTheme == ApplicationTheme.Dark;
        if (xamlRoot.Content is FrameworkElement fe)
        {
            isDark = fe.ActualTheme == ElementTheme.Dark;
        }

        Color accentSolid = isDark ? Color.FromArgb(255, 96, 205, 255) : Color.FromArgb(255, 0, 103, 192);

        StackPanel root = new()
        {
            Spacing = 12,
            MinWidth = 420
        };

        Grid headerGrid = new() { ColumnSpacing = 12 };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        ProgressRing ring = new()
        {
            IsActive = true,
            Width = 26,
            Height = 26,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(ring, 0);
        headerGrid.Children.Add(ring);

        TextBlock statusText = new()
        {
            Text = "正在连接 GitHub 下载安装包...",
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(statusText, 1);
        headerGrid.Children.Add(statusText);

        TextBlock percentText = new()
        {
            Text = "0%",
            FontSize = 13,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(accentSolid),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(percentText, 2);
        headerGrid.Children.Add(percentText);

        ProgressBar bar = new()
        {
            Minimum = 0,
            Maximum = 100,
            Value = 0
        };

        TextBlock detailText = new()
        {
            Text = "准备接收数据流，下载完成将自动启动安装向导...",
            FontSize = 12,
            Foreground = TryGetThemeBrush("TextFillColorSecondaryBrush")
        };

        Border card = new()
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16, 14, 16, 14),
            Background = TryGetThemeBrush("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = TryGetThemeBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                Spacing = 10,
                Children = { headerGrid, bar, detailText }
            }
        };
        root.Children.Add(card);
        root.Loaded += (_, _) => MotionEffects.AnimateSlideFadeIn(card, 10f, 200);

        ContentDialog dlg = new()
        {
            XamlRoot = xamlRoot,
            Title = $"正在下载更新 {latestVersion}",
            Content = root,
            CloseButtonText = "取消"
        };
        dlg.Resources["ContentDialogMaxWidth"] = 520d;
        return (dlg, bar, statusText, percentText, detailText);
    }

    private static Border CreatePillBadge(string text, Color bg, Color fg)
    {
        return new Border
        {
            Background = new SolidColorBrush(bg),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 2, 8, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(fg)
            }
        };
    }

    private static Border BuildSectionCard(NoteSection section, Color accentColor, bool isDark)
    {
        StackPanel bodyStack = new() { Spacing = 8 };

        StackPanel header = new() { Orientation = Orientation.Horizontal, Spacing = 8 };
        header.Children.Add(new FontIcon
        {
            Glyph = section.Glyph,
            FontSize = 14,
            Foreground = new SolidColorBrush(accentColor),
            VerticalAlignment = VerticalAlignment.Center
        });
        header.Children.Add(new TextBlock
        {
            Text = section.Title,
            FontSize = 13.5,
            FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        bodyStack.Children.Add(header);

        StackPanel itemsStack = new() { Spacing = 5 };
        foreach (string line in section.Lines)
        {
            bool isSubItem = line.StartsWith("  ") || line.StartsWith("\t");
            string clean = line.TrimStart();
            if (clean.StartsWith("- ") || clean.StartsWith("* ") || clean.StartsWith("• "))
            {
                clean = clean[2..].Trim();
            }

            Grid row = new()
            {
                ColumnSpacing = 8,
                Margin = isSubItem ? new Thickness(14, 0, 0, 0) : new Thickness(0)
            };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border dot = new()
            {
                Width = isSubItem ? 4 : 5,
                Height = isSubItem ? 4 : 5,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(2, 7, 0, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(isSubItem
                    ? (isDark ? Color.FromArgb(160, 200, 200, 200) : Color.FromArgb(160, 100, 100, 100))
                    : accentColor)
            };
            Grid.SetColumn(dot, 0);
            row.Children.Add(dot);

            TextBlock tb = new()
            {
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12.8,
                LineHeight = 20,
                IsTextSelectionEnabled = true
            };
            PopulateFormattedInlines(tb, clean, accentColor, isDark);
            Grid.SetColumn(tb, 1);
            row.Children.Add(tb);

            itemsStack.Children.Add(row);
        }

        bodyStack.Children.Add(itemsStack);

        return new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 12, 14, 12),
            Background = TryGetThemeBrush("CardBackgroundFillColorDefaultBrush"),
            BorderBrush = TryGetThemeBrush("CardStrokeColorDefaultBrush"),
            BorderThickness = new Thickness(1),
            Child = bodyStack
        };
    }

    private static void PopulateFormattedInlines(TextBlock tb, string text, Color accentColor, bool isDark)
    {
        Color codeFg = isDark ? Color.FromArgb(255, 130, 215, 255) : Color.FromArgb(255, 0, 90, 158);
        MatchCollection matches = Regex.Matches(text, @"(\*\*[^*]+\*\*|`[^`]+`)");
        int pos = 0;

        foreach (Match m in matches)
        {
            if (m.Index > pos)
            {
                tb.Inlines.Add(new Run { Text = text[pos..m.Index] });
            }

            string token = m.Value;
            if (token.StartsWith("**", StringComparison.Ordinal) && token.EndsWith("**", StringComparison.Ordinal) && token.Length > 4)
            {
                tb.Inlines.Add(new Run
                {
                    Text = token[2..^2],
                    FontWeight = FontWeights.SemiBold
                });
            }
            else if (token.StartsWith("`", StringComparison.Ordinal) && token.EndsWith("`", StringComparison.Ordinal) && token.Length > 2)
            {
                tb.Inlines.Add(new Run
                {
                    Text = token[1..^1],
                    FontFamily = MonoFont,
                    Foreground = new SolidColorBrush(codeFg)
                });
            }
            else
            {
                tb.Inlines.Add(new Run { Text = token });
            }

            pos = m.Index + m.Length;
        }

        if (pos < text.Length)
        {
            tb.Inlines.Add(new Run { Text = text[pos..] });
        }
    }

    private static List<NoteSection> ParseReleaseSections(string raw)
    {
        List<NoteSection> sections = new();
        NoteSection? current = null;

        string[] lines = raw.Replace("\r\n", "\n").Split('\n');
        foreach (string rawLine in lines)
        {
            string trimmed = rawLine.Trim();
            if (string.IsNullOrEmpty(trimmed) || trimmed == "---") continue;

            // 跳过已在顶部 Hero 卡片展示的顶级版本号标题（例如 ## V1.0.1 (2026-12-07)）
            if (Regex.IsMatch(trimmed, @"^#{1,2}\s*v?\d+\.\d+", RegexOptions.IgnoreCase) ||
                Regex.IsMatch(trimmed, @"^V\d+\.\d+\.\d+\s*\(\d{4}-\d{2}-\d{2}\)$", RegexOptions.IgnoreCase))
            {
                continue;
            }

            if (trimmed.StartsWith("### ") || trimmed.StartsWith("## ") ||
                trimmed is "新增功能" or "优化与修复" or "安装包信息" or "修复问题")
            {
                string title = trimmed.TrimStart('#', ' ');
                current = new NoteSection(title, PickGlyphForSection(title));
                sections.Add(current);
                continue;
            }

            if (current == null)
            {
                current = new NoteSection("更新内容", "\uE82D");
                sections.Add(current);
            }

            current.Lines.Add(rawLine.TrimEnd());
        }

        sections.RemoveAll(s => s.Lines.Count == 0);
        if (sections.Count == 0)
        {
            NoteSection fallback = new("更新说明", "\uE82D");
            fallback.Lines.Add(raw);
            sections.Add(fallback);
        }

        return sections;
    }

    private static string PickGlyphForSection(string title)
    {
        if (title.Contains("新增", StringComparison.OrdinalIgnoreCase) || title.Contains("功能", StringComparison.OrdinalIgnoreCase))
            return "\uE734"; // 星星/新特性
        if (title.Contains("优化", StringComparison.OrdinalIgnoreCase) || title.Contains("修复", StringComparison.OrdinalIgnoreCase) || title.Contains("性能", StringComparison.OrdinalIgnoreCase))
            return "\uE90F"; // 扳手/修复优化
        if (title.Contains("安装", StringComparison.OrdinalIgnoreCase) || title.Contains("校验", StringComparison.OrdinalIgnoreCase))
            return "\uE7B8"; // 包裹/安装包信息
        return "\uE82D";
    }

    private sealed class NoteSection
    {
        public string Title { get; }
        public string Glyph { get; }
        public List<string> Lines { get; } = new();

        public NoteSection(string title, string glyph)
        {
            Title = title;
            Glyph = glyph;
        }
    }
}
