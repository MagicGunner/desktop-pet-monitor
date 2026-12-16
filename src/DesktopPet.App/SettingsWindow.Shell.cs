using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    enum MessageTone { Info, Success, Warning, Error, Working }

    readonly Dictionary<string, Button> navButtons = [];
    readonly List<Action> cleanup = [];
    readonly ContentControl page = new();
    string currentPage = "General";

    UiPalette Palette => UiPalette.For(vm.Settings.LightTheme);
    IBrush Surface => Palette.SurfaceBg;
    IBrush Muted => Palette.TextMuted;

    string L(string zh, string en) => vm.Settings.Language == "en" ? en : $"{zh} / {en}";

    void SetMessage(string text, MessageTone tone = MessageTone.Info)
    {
        var palette = Palette;
        message.Text = text;
        message.Foreground = tone switch
        {
            MessageTone.Success => palette.Success,
            MessageTone.Warning => palette.Warning,
            MessageTone.Error => palette.Danger,
            MessageTone.Working => palette.AccentBright,
            _ => palette.TextMuted,
        };
    }

    Border Card(Control child) => new()
    {
        Background = Palette.SurfaceBg,
        BorderBrush = Palette.SurfaceBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(12),
        Padding = new Thickness(16),
        Margin = new Thickness(0, 0, 0, 12),
        Child = child,
    };

    Border SubCard(Control child) => new()
    {
        Background = Palette.ElevatedBg,
        BorderBrush = Palette.ElevatedBorder,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(10),
        Padding = new Thickness(12),
        Child = child,
    };

    Border Divider() => new()
    {
        Height = 1,
        Background = Palette.SurfaceBorder,
        Margin = new Thickness(0, 2, 0, 4),
    };

    static WrapPanel Row(params Control[] controls)
    {
        var row = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var c in controls)
        {
            c.Margin = new Thickness(0, 0, 8, 8);
            row.Children.Add(c);
        }
        return row;
    }

    static Grid EqualRow(params Control[] controls)
    {
        var grid = new Grid { ColumnSpacing = 8 };
        for (var i = 0; i < controls.Length; i++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(1, GridUnitType.Star));
            controls[i].VerticalAlignment = VerticalAlignment.Stretch;
            Grid.SetColumn(controls[i], i);
            grid.Children.Add(controls[i]);
        }
        return grid;
    }

    Button StyledButton(string label, Action action, string? styleClass = null, bool stretch = true)
    {
        var b = new Button
        {
            Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center },
            MinHeight = 34,
            HorizontalAlignment = stretch ? HorizontalAlignment.Stretch : HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(12, 6),
        };
        if (!string.IsNullOrEmpty(styleClass)) b.Classes.Add(styleClass);
        b.Click += (_, _) => action();
        return b;
    }

    Button AsyncButton(string label, Func<Task> action, string? styleClass = null, bool stretch = true)
    {
        var b = StyledButton(label, () => { }, styleClass, stretch);
        b.Click += async (_, _) =>
        {
            b.IsEnabled = false;
            try { await action(); }
            catch (Exception e) { SetMessage(e.Message, MessageTone.Error); }
            finally { b.IsEnabled = true; }
        };
        return b;
    }

    void Toggle(StackPanel p, string label, bool value, Action<bool> set, string? hint = null)
    {
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12,
            MinHeight = 30,
        };
        var textCol = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        textCol.Children.Add(new TextBlock
        {
            Text = label,
            Foreground = Palette.TextPrimary,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
        });
        if (!string.IsNullOrEmpty(hint))
        {
            textCol.Children.Add(new TextBlock
            {
                Text = hint,
                Foreground = Palette.TextSubtle,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
            });
        }

        var toggle = new ToggleSwitch
        {
            IsChecked = value,
            OnContent = "",
            OffContent = "",
            MinWidth = 0,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Padding = new Thickness(0),
        };
        toggle.IsCheckedChanged += (_, _) => set(toggle.IsChecked == true);

        row.Children.Add(textCol);
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        p.Children.Add(row);
    }

    void BuildShell()
    {
        if (page.Parent is ScrollViewer oldScroll) oldScroll.Content = null;
        if (message.Parent is Panel oldFooter) oldFooter.Children.Remove(message);
        foreach (var close in cleanup) close();
        cleanup.Clear();

        var palette = Palette;
        Background = palette.WindowBg;

        var root = new DockPanel { Background=palette.WindowBg };

        // Top header bar
        var headerTitle = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        headerTitle.Children.Add(new TextBlock
        {
            Text = "DesktopPet Monitor",
            FontSize = 20,
            FontWeight = FontWeight.Bold,
            Foreground = palette.TextPrimary,
        });
        headerTitle.Children.Add(new TextBlock
        {
            Text = L("桌面伙伴与实时监控", "Desktop companion & live telemetry"),
            FontSize = 12,
            Foreground = palette.TextMuted,
        });

        var quickTheme = StyledButton(
            vm.Settings.LightTheme ? L("深色", "Dark") : L("浅色", "Light"),
            () =>
            {
                vm.Settings.LightTheme = !vm.Settings.LightTheme;
                pet.Apply();
                BuildShell();
            },
            stretch: false);
        quickTheme.MinHeight = 30;
        quickTheme.Padding = new Thickness(10, 4);

        var quickLang = StyledButton(
            vm.Settings.Language == "en" ? "中文 / EN" : "EN",
            () =>
            {
                vm.Settings.Language = vm.Settings.Language == "en" ? "zh" : "en";
                pet.Apply();
                BuildShell();
            },
            stretch: false);
        quickLang.MinHeight = 30;
        quickLang.Padding = new Thickness(10, 4);

        var quickTools = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { quickTheme, quickLang },
        };

        var titleBar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 12,
        };
        titleBar.Children.Add(headerTitle);
        Grid.SetColumn(quickTools, 1);
        titleBar.Children.Add(quickTools);

        // Navigation pill bar
        var navPanel = new WrapPanel { Orientation = Orientation.Horizontal };
        navButtons.Clear();
        foreach (var key in new[] { "General", "Pets", "Widgets", "Taskbar", "Traffic", "Email", "Reminders", "Notifications", "AI", "Rules", "About" })
        {
            if(key=="Taskbar"&&!OperatingSystem.IsWindows())continue;
            var item = key;
            var label = key switch
            {
                "General" => L("通用", key),
                "Pets" => L("角色", key),
                "Widgets" => L("面板", key),
                "Taskbar" => L("任务栏",key),
                "Traffic" => L("流量",key),
                "Email" => L("邮箱", key),
                "Reminders" => L("提醒", key),
                "Notifications" => L("通知", key),
                "Rules" => L("规则", key),
                "About" => L("关于", key),
                _ => key,
            };
            var button = new Button
            {
                Content = new TextBlock { Text = label, TextWrapping = TextWrapping.NoWrap },
                Padding = new Thickness(5,7),
                Margin = new Thickness(0, 0, 2, 4),
                MinHeight = 32,
            };
            button.Classes.Add("nav-tab");
            button.Click += (_, _) => ShowPage(item);
            navButtons[item] = button;
            navPanel.Children.Add(button);
        }

        var navContainer = new Border
        {
            Background = palette.ElevatedBg,
            BorderBrush = palette.SurfaceBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(4, 4, 0, 0),
            Margin = new Thickness(0, 12, 0, 0),
            Child = navPanel,
        };

        var header = new Border
        {
            Background = palette.SurfaceBg,
            BorderBrush = palette.SurfaceBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(20, 14, 20, 12),
            Child = new StackPanel
            {
                Children = { titleBar, navContainer },
            },
        };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        // Fixed bottom footer bar
        var footerGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 16,
        };
        message.VerticalAlignment = VerticalAlignment.Center;
        message.MaxHeight = 56;
        message.FontSize = 12;
        footerGrid.Children.Add(message);

        var save = StyledButton(L("保存全部", "Save all"), Save, styleClass: "primary", stretch: false);
        save.MinWidth = 136;
        save.MinHeight = 36;
        Grid.SetColumn(save, 1);
        footerGrid.Children.Add(save);

        var footer = new Border
        {
            Background = palette.SurfaceBg,
            BorderBrush = palette.SurfaceBorder,
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(20, 11),
            Child = footerGrid,
        };
        DockPanel.SetDock(footer, Dock.Bottom);
        root.Children.Add(footer);

        // Main scrollable page container
        var scrollHost = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(20, 16, 20, 16),
            Content = page,
        };
        root.Children.Add(scrollHost);

        Content = root;
        ShowPage(currentPage);
    }

    internal void ShowPage(string name)
    {
        foreach (var close in cleanup) close();
        cleanup.Clear();
        currentPage = name;
        saveEditor=null;
        if(page.Parent is ScrollViewer host)host.Offset=default;
        foreach (var (key, b) in navButtons)
            b.Classes.Set("accent-active", key == name);
        page.Content = name switch
        {
            "Pets" => Pets(),
            "Widgets" => Widgets(),
            "Taskbar" => TaskbarPage(),
            "Traffic" => TrafficPage(),
            "Email" => Email(),
            "Reminders" => Reminders(),
            "Notifications" => Notifications(),
            "AI" => Ai(),
            "Rules" => Rules(),
            "About" => About(),
            _ => General(),
        };
    }

    void CopyPath(StackPanel p, string path, string? label = null)
    {
        if (!string.IsNullOrEmpty(label))
            p.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Palette.TextMuted, TextWrapping=TextWrapping.Wrap });

        var pathBox = new Border
        {
            Background = Palette.ElevatedBg,
            BorderBrush = Palette.ElevatedBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 8),
            Child = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 10,
                Children =
                {
                    new SelectableTextBlock
                    {
                        Text = path,
                        TextWrapping = TextWrapping.Wrap,
                        Foreground = Palette.TextMuted,
                        FontSize = 12,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                },
            },
        };
        var copyBtn = AsyncButton(L("复制", "Copy"), async () =>
        {
            if (Clipboard is { } c)
            {
                await c.SetTextAsync(path);
                SetMessage(L("已复制到剪贴板", "Copied to clipboard"), MessageTone.Success);
            }
        }, stretch: false);
        copyBtn.MinHeight = 30;
        copyBtn.Padding = new Thickness(10, 4);
        copyBtn.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(copyBtn, 1);
        ((Grid)pathBox.Child!).Children.Add(copyBtn);
        p.Children.Add(pathBox);
    }

    AdaptiveColumns Columns(params Control[] panels) => ColumnsWithLimit(3, panels);

    AdaptiveColumns ColumnsWithLimit(int limit, params Control[] panels)
    {
        var row = new AdaptiveColumns { MaximumColumns = limit };
        foreach (var p in panels) row.Children.Add(p);
        return row;
    }
}
