using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    string MetricName(string metric)=>metric switch
    {
        "mail.unread"=>L("未读邮件","Unread emails"),
        "reminders.next"=>L("下次提醒","Next reminder"),
        "reminders.pending"=>L("待处理提醒","Pending reminders"),
        _=>Assistant.Data.Accounts.FirstOrDefault(a=>"mail."+a.Id==metric)?.Address??metric
    };
    string MetricText(WidgetConfig w, DateTimeOffset now)
    {
        vm.Metrics.TryGetValue(w.Metric, out var v);
        if (w.Kind == WidgetKind.Countdown)
            return UiTheme.FormatCountdown(v?.ResetAt, now);
        if (v?.Value is not double n)
            return !string.IsNullOrWhiteSpace(v?.Status) ? v.Status : L("暂无数据", "Unavailable");
        try { return n.ToString(w.Format) + (string.IsNullOrEmpty(v.Unit) ? "" : " " + v.Unit); }
        catch (FormatException) { return n.ToString("0.0") + (string.IsNullOrEmpty(v.Unit) ? "" : " " + v.Unit); }
    }

    sealed class PreviewItem
    {
        public required WidgetConfig Config { get; init; }
        public required Border Card { get; init; }
        public TextBlock? ValueText { get; init; }
        public ProgressBar? Bar { get; init; }
        public Polyline? Sparkline { get; init; }
        public QuotaGaugeView? Gauge { get; init; }
        public required IBrush MetricBrush { get; init; }
    }

    Control Widgets()
    {
        var left = Section(
            L("可用监控项", "Available metrics"),
            L("添加、排序或拖拽调整监控组件", "Add, remove, or drag rows to reorder"));
        var middle = Section(
            L("悬停面板实时预览", "Live hover panel preview"),
            L("绑定真实采样数据，点击卡片快速选中编辑", "Bound to real telemetry; click a card to edit"));
        var right = Column(10);
        var root = Column(12);

        var available = new ComboBox
        {
            ItemsSource = vm.MetricIds,
            ItemTemplate = new FuncDataTemplate<string>((id,_)=>Text(MetricName(id))),
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var rowLabels = new Dictionary<string, (TextBlock Title, TextBlock Sub, Ellipse Dot)>();
        var list = new ListBox
        {
            Height = 205,
            ItemTemplate = new FuncDataTemplate<WidgetConfig>((w, _) =>
            {
                if (w is null) return new TextBlock();
                var dot = new Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Fill = w.Enabled ? UiTheme.ResolveMetricBrush(w.Color, vm.Settings.LightTheme) : Palette.TextSubtle,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                var title = new TextBlock
                {
                    Text = w.Name,
                    FontSize = 13,
                    FontWeight = FontWeight.Medium,
                    Foreground = w.Enabled ? Palette.TextPrimary : Palette.TextSubtle,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                var sub = new TextBlock
                {
                    Text = $"{w.Metric}  ·  {w.Kind}" + (w.Enabled ? "" : $"  ·  {L("已隐藏", "Hidden")}"),
                    FontSize = 11,
                    Foreground = Palette.TextMuted,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                };
                rowLabels[w.Id] = (title, sub, dot);
                var textStack = new StackPanel { Spacing = 1, Children = { title, sub } };
                var grid = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    ColumnSpacing = 8,
                };
                grid.Children.Add(dot);
                Grid.SetColumn(textStack, 1);
                grid.Children.Add(textStack);
                return grid;
            }),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);

        var liveStack = Column(7);
        var previewItems = new List<PreviewItem>();
        var gaugeCache = new Dictionary<string, QuotaGaugeView>(StringComparer.Ordinal);
        bool rebuildingList = false;

        void SyncListLabels()
        {
            foreach (var w in vm.Settings.Widgets)
            {
                if (!rowLabels.TryGetValue(w.Id, out var row)) continue;
                row.Title.Text = w.Name;
                row.Title.Foreground = w.Enabled ? Palette.TextPrimary : Palette.TextSubtle;
                row.Sub.Text = $"{w.Metric}  ·  {w.Kind}" + (w.Enabled ? "" : $"  ·  {L("已隐藏", "Hidden")}");
                row.Dot.Fill = w.Enabled ? UiTheme.ResolveMetricBrush(w.Color, vm.Settings.LightTheme) : Palette.TextSubtle;
            }
        }

        void UpdatePreviewValues()
        {
            var now = DateTimeOffset.Now;
            var palette = Palette;
            var english = vm.Settings.Language == "en";
            foreach (var item in previewItems)
            {
                var w = item.Config;
                if (item.Gauge is not null)
                {
                    item.Gauge.Update(vm, w, now);
                    continue;
                }
                vm.Metrics.TryGetValue(w.Metric, out var metric);
                var text = MetricText(w, now);
                if (item.ValueText is not null)
                {
                    if (item.ValueText.Text != text) item.ValueText.Text = text;
                    var hasValue = metric?.Value is double ||
                                   (w.Kind == WidgetKind.Countdown && text != "—") ||
                                   (w.Metric == "clock" && !string.IsNullOrWhiteSpace(metric?.Status));
                    item.ValueText.Foreground = hasValue ? item.MetricBrush : palette.TextSubtle;
                }
                if (item.Bar is not null)
                {
                    item.Bar.IsVisible = metric?.Value is double;
                    if (metric?.Value is double pct) item.Bar.Value = Math.Clamp(pct, 0, 100);
                }
                if (item.Sparkline is not null && vm.History.TryGetValue(w.Metric, out var history) && history.Count > 1)
                {
                    var values = history.ToArray();
                    var max = Math.Max(1, values.Max());
                    var width = Math.Min(w.Width, 220);
                    item.Sparkline.Points = new Avalonia.Collections.AvaloniaList<Point>(
                        values.Select((v, i) => new Point(i * width / (values.Length - 1), 32 - v / max * 30)));
                }
            }
        }

        void RebuildPreview()
        {
            SyncListLabels();
            foreach (var gauge in gaugeCache.Values)
                if (gauge.Parent is Panel parent) parent.Children.Remove(gauge);
            liveStack.Children.Clear();
            previewItems.Clear();

            var palette = Palette;
            var selected = list.SelectedItem as WidgetConfig;
            var enabledWidgets = QuotaWidgets.Visible(vm.Settings.Widgets).ToArray();
            var ringIds = enabledWidgets.Where(w => w.Kind == WidgetKind.QuotaRing).Select(w => w.Id).ToHashSet();
            foreach (var id in gaugeCache.Keys.Where(id => !ringIds.Contains(id)).ToArray()) gaugeCache.Remove(id);

            if (enabledWidgets.Length == 0)
            {
                liveStack.Children.Add(new TextBlock
                {
                    Text = L("当前没有启用的监控组件", "No enabled widgets"),
                    Foreground = palette.TextSubtle,
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 16),
                });
                return;
            }

            foreach (var w in enabledWidgets)
            {
                var widget = w;
                var isSelected = ReferenceEquals(w, selected);
                var color = UiTheme.ResolveMetricBrush(w.Color, vm.Settings.LightTheme);
                var inner = Column(5);

                TextBlock? valueBlock = null;
                ProgressBar? bar = null;
                Polyline? spark = null;
                QuotaGaugeView? gauge = null;

                if (w.Kind == WidgetKind.QuotaRing)
                {
                    inner.Children.Add(new TextBlock
                    {
                        Text = QuotaWidgets.Title(w),
                        FontSize = 12,
                        FontWeight = FontWeight.Medium,
                        Foreground = palette.TextMuted,
                        TextWrapping = TextWrapping.Wrap,
                    });
                    if (!gaugeCache.TryGetValue(w.Id, out gauge))
                        gaugeCache[w.Id] = gauge = new QuotaGaugeView();
                    gauge.Compact = vm.Settings.CompactMode;
                    inner.Children.Add(gauge);
                }
                else
                {
                    var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
                    header.Children.Add(new TextBlock
                    {
                        Text = w.Name,
                        FontSize = 12,
                        FontWeight = FontWeight.Medium,
                        Foreground = palette.TextMuted,
                        VerticalAlignment = VerticalAlignment.Center,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                    });
                    valueBlock = new TextBlock
                    {
                        FontSize = Math.Clamp(w.FontSize, 11, 20),
                        FontWeight = FontWeight.SemiBold,
                        Foreground = color,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        TextWrapping = TextWrapping.Wrap,
                    };
                    Grid.SetColumn(valueBlock, 1);
                    header.Children.Add(valueBlock);
                    inner.Children.Add(header);
                }

                if (w.Kind == WidgetKind.Progress)
                {
                    bar = new ProgressBar
                    {
                        Minimum = 0,
                        Maximum = 100,
                        Height = 5,
                        Foreground = color,
                        Background = palette.RingFullTrack,
                    };
                    inner.Children.Add(bar);
                }

                if (w.Kind == WidgetKind.Sparkline)
                {
                    spark = new Polyline
                    {
                        Height = 34,
                        Width = Math.Min(w.Width, 220),
                        Stroke = color,
                        StrokeThickness = 1.8,
                    };
                    inner.Children.Add(spark);
                }

                inner.Children.Add(new TextBlock
                {
                    Text = $"{w.Width:0} × {w.Height:0}  ·  {w.Kind}",
                    FontSize = 10,
                    Foreground = palette.TextSubtle,
                });

                var card = new Border
                {
                    Background = palette.ElevatedBg,
                    BorderBrush = isSelected ? palette.AccentBright : palette.ElevatedBorder,
                    BorderThickness = new Thickness(isSelected ? 1.5 : 1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 8),
                    MinHeight = w.Kind == WidgetKind.QuotaRing ? 0 : Math.Min(w.Height, 62),
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Cursor = new Cursor(StandardCursorType.Hand),
                    Child = inner,
                };
                card.PointerPressed += (_, _) =>
                {
                    var idx = vm.Settings.Widgets.IndexOf(widget);
                    if (idx >= 0) list.SelectedIndex = idx;
                };

                previewItems.Add(new PreviewItem
                {
                    Config = w,
                    Card = card,
                    ValueText = valueBlock,
                    Bar = bar,
                    Sparkline = spark,
                    Gauge = gauge,
                    MetricBrush = color,
                });
                liveStack.Children.Add(card);
            }

            UpdatePreviewValues();
        }

        void Reload(int index = 0)
        {
            rebuildingList = true;
            rowLabels.Clear();
            list.ItemsSource = vm.Settings.Widgets.ToArray();
            list.SelectedIndex = vm.Settings.Widgets.Count > 0
                ? Math.Clamp(index, 0, vm.Settings.Widgets.Count - 1)
                : -1;
            rebuildingList = false;
            RebuildInspector();
            RebuildPreview();
        }

        void Move(int delta)
        {
            int i = list.SelectedIndex, j = i + delta;
            if (i < 0 || j < 0 || j >= vm.Settings.Widgets.Count) return;
            var w = vm.Settings.Widgets[i];
            vm.Settings.Widgets.RemoveAt(i);
            vm.Settings.Widgets.Insert(j, w);
            Reload(j);
        }

        void RebuildInspector()
        {
            right.Children.Clear();
            right.Children.Add(new TextBlock
            {
                Text = L("组件属性", "Widget properties"),
                FontSize = 15,
                FontWeight = FontWeight.SemiBold,
                Foreground = Palette.TextPrimary,
            });
            right.Children.Add(Divider());

            if (list.SelectedItem is not WidgetConfig w)
            {
                right.Children.Add(Caption(L("请从左侧列表或预览面板中选择一个组件。", "Select a widget from the list or live preview.")));
                return;
            }

            right.Children.Add(new TextBlock { Text = L("数据来源", "Metric source"), FontSize = 12, Foreground = Palette.TextMuted });
            var source = new ComboBox
            {
                ItemsSource = vm.MetricIds,
                ItemTemplate = new FuncDataTemplate<string>((id,_)=>Text(MetricName(id))),
                SelectedItem = w.Metric,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            static WidgetKind[] StylesFor(string metric) => QuotaWidgets.IsUsage(metric)
                ? [WidgetKind.QuotaRing, WidgetKind.Countdown, WidgetKind.Sparkline, WidgetKind.Status]
                : Enum.GetValues<WidgetKind>().Where(k => k != WidgetKind.QuotaRing).ToArray();
            var kind = new ComboBox
            {
                ItemsSource = StylesFor(w.Metric),
                SelectedItem = w.Kind,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            var gaugeOptions = Column(8);

            source.SelectionChanged += (_, _) =>
            {
                if (source.SelectedItem is string metric)
                {
                    w.Metric = metric;
                    w.QuotaGroupId = null;
                    kind.ItemsSource = StylesFor(metric);
                    if (QuotaWidgets.IsUsage(metric))
                    {
                        w.Kind = WidgetKind.QuotaRing;
                        kind.SelectedItem = WidgetKind.QuotaRing;
                    }
                    else if(w.Kind == WidgetKind.QuotaRing || metric.StartsWith("mail.") || metric.StartsWith("reminders."))
                    {
                        w.Kind=metric=="reminders.next"?WidgetKind.Countdown:WidgetKind.Value;
                        kind.SelectedItem=w.Kind;
                        w.Format="0";
                    }
                    BuildGaugeOptions(gaugeOptions, w, RebuildPreview);
                    RebuildPreview();
                }
            };
            right.Children.Add(source);

            Input(right, L("显示名称", "Label"), w.Name, v => { w.Name = v; RebuildPreview(); });
            Toggle(right, L("在面板中显示", "Visible"), w.Enabled, v => { w.Enabled = v; RebuildPreview(); });

            right.Children.Add(new TextBlock { Text = L("显示样式", "Visualization"), FontSize = 12, Foreground = Palette.TextMuted });
            kind.SelectionChanged += (_, _) =>
            {
                if (kind.SelectedItem is WidgetKind k)
                {
                    w.Kind = k;
                    BuildGaugeOptions(gaugeOptions, w, RebuildPreview);
                    RebuildPreview();
                }
            };
            right.Children.Add(kind);

            BuildGaugeOptions(gaugeOptions, w, RebuildPreview);
            right.Children.Add(gaugeOptions);

            // Color swatches + hex input
            right.Children.Add(new TextBlock { Text = L("强调色", "Accent color"), FontSize = 12, Foreground = Palette.TextMuted });
            TextBox? colorBox = null;
            var swatchBar = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var hex in UiTheme.ColorSwatches)
            {
                var swatchHex = hex;
                var swatch = new Button
                {
                    Width = 24,
                    Height = 24,
                    Padding = new Thickness(0),
                    CornerRadius = new CornerRadius(999),
                    Background = UiTheme.ResolveMetricBrush(swatchHex, false),
                    BorderBrush = Palette.SurfaceBorder,
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 6, 4),
                };
                ToolTip.SetTip(swatch, swatchHex);
                swatch.Click += (_, _) =>
                {
                    w.Color = swatchHex;
                    if (colorBox is not null) colorBox.Text = swatchHex;
                    RebuildPreview();
                };
                swatchBar.Children.Add(swatch);
            }
            right.Children.Add(swatchBar);
            colorBox = Input(right, L("自定义色值 (Hex)", "Custom color (Hex)"), w.Color, v => { w.Color = v; RebuildPreview(); });

            Number(right, L("宽度 (px)", "Width (px)"), w.Width, 120, 600, v => { w.Width = v; RebuildPreview(); }, increment: 10);
            Number(right, L("高度 (px)", "Height (px)"), w.Height, 48, 300, v => { w.Height = v; RebuildPreview(); }, increment: 4);
            Number(right, L("字体大小", "Font size"), w.FontSize, 10, 48, v => { w.FontSize = v; RebuildPreview(); });
            Input(right, L("数字格式", "Number format"), w.Format, v => { w.Format = v; RebuildPreview(); }, "0.0");
            Number(right, L("刷新间隔 (秒)", "Refresh seconds"), w.RefreshSeconds, 1, 3600, v => w.RefreshSeconds = (int)v);
        }

        // Left column layout
        left.Children.Add(available);
        left.Children.Add(StyledButton("＋ " + L("添加到面板", "Add widget"), () =>
        {
            if (available.SelectedItem is string id)
            {
                var defaultKind = QuotaWidgets.IsUsage(id)
                    ? WidgetKind.QuotaRing
                    : id=="reminders.next" ? WidgetKind.Countdown
                    : id.StartsWith("mail.") || id=="reminders.pending" ? WidgetKind.Value
                    : id == "memory" ? WidgetKind.Progress
                    : id == "clock" ? WidgetKind.Status
                    : WidgetKind.Percent;
                vm.Settings.Widgets.Add(new WidgetConfig
                {
                    Metric = id,
                    Name = MetricName(id),
                    Format = defaultKind==WidgetKind.Value?"0":"0.0",
                    Kind = defaultKind,
                    Width = defaultKind == WidgetKind.QuotaRing ? 320 : 220,
                });
                Reload(vm.Settings.Widgets.Count - 1);
            }
        }, styleClass: "primary"));
        left.Children.Add(list);
        left.Children.Add(EqualRow(
            StyledButton("↑ " + L("上移", "Up"), () => Move(-1)),
            StyledButton("↓ " + L("下移", "Down"), () => Move(1)),
            StyledButton(L("移除", "Remove"), () =>
            {
                if (list.SelectedItem is WidgetConfig w)
                {
                    vm.Settings.Widgets.Remove(w);
                    Reload(Math.Max(0, list.SelectedIndex - 1));
                }
            }, styleClass: "danger")));
        left.Children.Add(Caption(L("支持上下拖动列表项或使用按钮排序。", "Drag rows up/down or use arrow buttons to reorder.")));
        left.Children.Add(Divider());
        Toggle(left, L("显示监控面板", "Show panel"), vm.Settings.PanelVisible, v => vm.Settings.PanelVisible = v);
        Toggle(left, L("面板优先靠左", "Prefer left side"), vm.Settings.PanelLeft, v => vm.Settings.PanelLeft = v);
        Toggle(left, L("紧凑模式", "Compact mode"), vm.Settings.CompactMode, v => { vm.Settings.CompactMode = v; RebuildPreview(); });

        int drag = -1;
        double startY = 0;
        list.AddHandler(InputElement.PointerPressedEvent, (_, e) =>
        {
            drag = list.SelectedIndex;
            startY = e.GetPosition(list).Y;
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
        list.AddHandler(InputElement.PointerReleasedEvent, (_, e) =>
        {
            if (drag >= 0 && Math.Abs(e.GetPosition(list).Y - startY) > 12)
            {
                list.SelectedIndex = drag;
                Move(e.GetPosition(list).Y > startY ? 1 : -1);
            }
            drag = -1;
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, true);

        list.SelectionChanged += (_, _) =>
        {
            if (rebuildingList) return;
            RebuildInspector();
            RebuildPreview();
        };

        // Middle column simulated hover panel shell
        var previewShellHeader = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 0, 0, 8),
            Children =
            {
                new Ellipse { Width = 7, Height = 7, Fill = Palette.AccentBright, VerticalAlignment = VerticalAlignment.Center },
                new TextBlock { Text = "DesktopPet · " + L("实时预览", "Live Preview"), FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Palette.TextPrimary },
            },
        };
        var previewFrame = new Border
        {
            Background = Palette.PanelBg,
            BorderBrush = Palette.PanelBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(11),
            Child = new StackPanel
            {
                Children = { previewShellHeader, liveStack },
            },
        };
        middle.Children.Add(previewFrame);

        vm.Updated += UpdatePreviewValues;
        var previewTick = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        previewTick.Tick += (_, _) => UpdatePreviewValues();
        previewTick.Start();
        cleanup.Add(() =>
        {
            vm.Updated -= UpdatePreviewValues;
            previewTick.Stop();
        });

        root.Children.Add(Columns(Card(left), Card(middle), Card(right)));

        // Bottom layout presets card
        var presetsSection = Section(
            L("布局预设", "Layout presets"),
            L("保存、切换或重置默认监控面板布局", "Save named layouts, load presets, or restore defaults"));
        var presetName = new TextBox
        {
            PlaceholderText = L("输入预设名称", "Preset name"),
            Width = 200,
            MinHeight = 34,
        };
        var presets = new ComboBox
        {
            ItemsSource = vm.Settings.Presets.Keys.ToArray(),
            Width = 200,
            PlaceholderText = L("选择已保存预设", "Select preset"),
        };

        static List<WidgetConfig> Clone(List<WidgetConfig> w) =>
            JsonSerializer.Deserialize<List<WidgetConfig>>(JsonSerializer.Serialize(w))!;

        presetsSection.Children.Add(Row(
            presetName,
            StyledButton(L("保存预设", "Save preset"), () =>
            {
                if (string.IsNullOrWhiteSpace(presetName.Text))
                {
                    SetMessage(L("请先输入预设名称", "Enter a preset name first"), MessageTone.Warning);
                    return;
                }
                vm.Settings.Presets[presetName.Text.Trim()] = Clone(vm.Settings.Widgets);
                presets.ItemsSource = vm.Settings.Presets.Keys.ToArray();
                presets.SelectedItem = presetName.Text.Trim();
                Save();
            }, styleClass: "primary", stretch: false),
            presets,
            StyledButton(L("加载预设", "Load preset"), () =>
            {
                if (presets.SelectedItem is string key && vm.Settings.Presets.TryGetValue(key, out var loaded))
                {
                    vm.Settings.Widgets = Clone(loaded);
                    SettingsStore.Normalize(vm.Settings);
                    Reload();
                    SetMessage(L("已加载预设：", "Loaded preset: ") + key, MessageTone.Success);
                }
            }, stretch: false),
            StyledButton(L("恢复默认布局", "Reset default"), () =>
            {
                vm.Settings.Widgets = AppSettings.Defaults();
                Reload();
                SetMessage(L("已恢复默认面板布局", "Default widget layout restored"), MessageTone.Info);
            }, stretch: false)));

        root.Children.Add(Card(presetsSection));
        Reload();
        return root;
    }

    void BuildGaugeOptions(StackPanel options, WidgetConfig widget, Action render)
    {
        options.Children.Clear();
        if (widget.Kind != WidgetKind.QuotaRing) return;

        var boxContent = Column(8);
        boxContent.Children.Add(new TextBlock
        {
            Text = L("AI 圆环可视化设置", "AI quota ring settings"),
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.AccentBright,
        });

        boxContent.Children.Add(Caption(L("同组额度共用一环，5h 在上方，周额度在下方。", "One ring per group. 5h above, Weekly below.")));
        boxContent.Children.Add(Caption(L("圆环模式","Ring mode")));
        var mode = new ComboBox
        {
            ItemsSource = Enum.GetValues<QuotaRingMode>(),
            SelectedItem = widget.RingMode,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        mode.SelectionChanged += (_, _) =>
        {
            if (mode.SelectedItem is QuotaRingMode selected)
            {
                widget.RingMode = selected;
                render();
            }
        };
        boxContent.Children.Add(mode);

        var id = widget.Metric.Split('.')[0];
        var groups = vm.QuotaWindows(id, DateTimeOffset.UtcNow)
            .Select(w => w.GroupId).Distinct()
            .Append(widget.QuotaGroupId)
            .Where(g => g is not null)
            .Distinct();
        var all = L("所有模型组（分组独立显示）", "All model groups (separate rings)");
        boxContent.Children.Add(new TextBlock { Text = L("模型组筛选", "Model group filter"), FontSize = 11, Foreground = Palette.TextMuted });
        var group = new ComboBox
        {
            ItemsSource = groups.Prepend(all).ToArray(),
            SelectedItem = widget.QuotaGroupId ?? all,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        group.SelectionChanged += (_, _) =>
        {
            widget.QuotaGroupId = group.SelectedItem as string == all ? null : group.SelectedItem as string;
            render();
        };
        boxContent.Children.Add(group);

        Toggle(boxContent, L("显示剩余百分比", "Show remaining percent"), widget.ShowRemainingPercent, v => { widget.ShowRemainingPercent = v; render(); });
        Toggle(boxContent, L("显示重置倒计时", "Show reset countdown"), widget.ShowResetCountdown, v => { widget.ShowResetCountdown = v; render(); });
        Toggle(boxContent, L("显示提供方名称", "Show provider name"), widget.ShowProviderName, v => { widget.ShowProviderName = v; render(); });
        Toggle(boxContent, L("显示模型组名称", "Show model group"), widget.ShowModelGroup, v => { widget.ShowModelGroup = v; render(); });
        Number(boxContent, L("圆环直径 (px)", "Gauge size (px)"), widget.GaugeSize, 64, 220, v => { widget.GaugeSize = v; render(); }, increment: 8);
        Number(boxContent, L("圆环线宽 (px)", "Ring thickness (px)"), widget.GaugeThickness, 3, 24, v => { widget.GaugeThickness = v; render(); });
        Number(boxContent, L("低额度告警阈值 (%)", "Warning threshold (%)"), widget.WarningThreshold, 0, 100, v => { widget.WarningThreshold = v; render(); }, increment: 5);

        options.Children.Add(SubCard(boxContent));
    }

    Control Ai()
    {
        var root = Column(12);

        // Top polling toolbar card
        var controls = Section(
            L("AI 额度查询", "AI quota polling"),
            L("调用官方本地 CLI 获取真实额度；获取失败绝不显示虚假 0%", "Queries official local CLIs; failed queries never show fake 0%"));

        var controlsGrid = ColumnsWithLimit(2,
            new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    BuildInlineNumber(L("查询间隔 (秒)", "Polling interval (s)"), vm.Settings.AiSeconds, 30, 3600, v => vm.Settings.AiSeconds = (int)v, 10),
                },
            },
            new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    BuildInlineToggle(L("后台定期查询 AI", "Poll AI in background"), vm.Settings.RefreshAiInBackground, v => vm.Settings.RefreshAiInBackground = v),
                },
            });
        controls.Children.Add(controlsGrid);

        var refreshBtn = AsyncButton("↻ " + L("立即刷新所有 AI 额度", "Refresh all AI quotas now"), async () =>
        {
            SetMessage(L("正在查询 AI 额度…", "Querying AI quotas…"), MessageTone.Working);
            await vm.RefreshAi();
            SetMessage(L("AI 额度刷新完成", "AI quota refresh finished"), MessageTone.Success);
        }, styleClass: "primary", stretch: false);
        controls.Children.Add(refreshBtn);
        root.Children.Add(Card(controls));

        // Provider cards
        var providers = new List<Control>();
        var refreshViews = new List<Action>();

        foreach (var id in new[] { "codex", "antigravity" })
        {
            var providerId = id;
            var codex = id == "codex";
            var p = Column(10);

            var statusDot = new Ellipse { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center };
            var statusLabel = new TextBlock { FontSize = 11, FontWeight = FontWeight.Medium };
            var statusPill = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(8, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    Children = { statusDot, statusLabel },
                },
            };

            var enableToggle = new ToggleSwitch
            {
                IsChecked = vm.IsProviderEnabled(providerId),
                OnContent = "",
                OffContent = "",
                MinWidth = 0,
                Padding = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            enableToggle.IsCheckedChanged += (_, _) =>
            {
                var enabled = enableToggle.IsChecked == true;
                if (codex) vm.Settings.CodexEnabled = enabled;
                else vm.Settings.AntigravityEnabled = enabled;
                foreach (var refresh in refreshViews) refresh();
            };

            var titleStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock
                    {
                        Text = codex ? "Codex" : "Antigravity",
                        FontSize = 16,
                        FontWeight = FontWeight.SemiBold,
                        Foreground = Palette.TextPrimary,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                    statusPill,
                },
            };

            var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
            header.Children.Add(titleStack);
            Grid.SetColumn(enableToggle, 1);
            header.Children.Add(enableToggle);
            p.Children.Add(header);
            p.Children.Add(Divider());

            var path = Input(
                p,
                L("官方 CLI 可执行文件路径", "Official CLI executable path"),
                codex ? vm.Settings.CodexPath : vm.Settings.AntigravityPath,
                v =>
                {
                    if (codex) vm.Settings.CodexPath = v;
                    else vm.Settings.AntigravityPath = v;
                },
                codex ? "codex" : "agy");

            p.Children.Add(EqualRow(
                AsyncButton(L("选择文件", "Browse"), async () =>
                {
                    var files = await StorageProvider.OpenFilePickerAsync(new() { AllowMultiple = false });
                    if (files.FirstOrDefault()?.TryGetLocalPath() is { } file) path.Text = file;
                }),
                AsyncButton(L("复制路径", "Copy path"), async () =>
                {
                    if (Clipboard is { } c)
                    {
                        await c.SetTextAsync(path.Text ?? "");
                        SetMessage(L("CLI 路径已复制", "CLI path copied"), MessageTone.Success);
                    }
                })));

            var timeText = new TextBlock { FontSize = 11, Foreground = Palette.TextMuted, TextWrapping = TextWrapping.Wrap };
            var diagText = new TextBlock { FontSize = 11, TextWrapping = TextWrapping.Wrap };
            var diagBox = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 7),
                IsVisible = false,
                Child = diagText,
            };

            var gauge = new QuotaGaugeView { ShowConnectedBadge = false, FrameGroups = true };
            var config = new WidgetConfig
            {
                Metric = providerId + ".quota",
                Width = 380,
                GaugeSize = 136,
                GaugeThickness = 10,
            };

            p.Children.Add(timeText);
            p.Children.Add(diagBox);
            p.Children.Add(SubCard(gauge));

            void Refresh()
            {
                var now = DateTimeOffset.UtcNow;
                var palette = Palette;
                var english = vm.Settings.Language == "en";
                var enabled = vm.IsProviderEnabled(providerId);
                var snapshot = enabled ? vm.AiSnapshots.GetValueOrDefault(providerId) : null;
                var windows = vm.QuotaWindows(config, now);
                var querying = vm.AiRefreshing.Contains(providerId);
                var status = QuotaGaugeView.ResolveProviderStatus(enabled, snapshot, windows);

                var (fg, bg) = QuotaGaugeView.StatusColors(status, querying, palette);
                statusDot.Fill = fg;
                statusLabel.Foreground = fg;
                statusPill.Background = bg;
                statusLabel.Text = querying
                    ? (english ? "Querying…" : "查询中 / Querying…")
                    : QuotaGaugeView.StatusText(status, english);

                timeText.Text = snapshot is null
                    ? (enabled ? L("尚未完成查询，点击上方「立即刷新」获取", "Not queried yet. Click Refresh to fetch.") : L("已停用", "Provider disabled"))
                    : L("最近更新", "Last updated") + " · " + snapshot.UpdatedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");

                if (enabled && snapshot is not null && status is QuotaStatus.Failed or QuotaStatus.LoginRequired or QuotaStatus.Unsupported &&
                    !string.IsNullOrWhiteSpace(snapshot.Status))
                {
                    diagBox.IsVisible = true;
                    diagBox.Background = status == QuotaStatus.LoginRequired ? palette.WarningSoftBg : palette.DangerSoftBg;
                    diagBox.BorderBrush = status == QuotaStatus.LoginRequired ? palette.Warning : palette.Danger;
                    diagText.Foreground = status == QuotaStatus.LoginRequired ? palette.Warning : palette.Danger;
                    diagText.Text = snapshot.Status;
                }
                else
                {
                    diagBox.IsVisible = false;
                }

                gauge.Update(vm, config, now);
            }

            refreshViews.Add(Refresh);
            providers.Add(Card(p));
        }

        void RefreshAll()
        {
            foreach (var refresh in refreshViews) refresh();
        }

        var tick = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        tick.Tick += (_, _) => RefreshAll();
        tick.Start();
        vm.Updated += RefreshAll;
        cleanup.Add(() =>
        {
            vm.Updated -= RefreshAll;
            tick.Stop();
        });
        RefreshAll();

        root.Children.Add(ColumnsWithLimit(2, providers.ToArray()));
        return root;
    }

    Control BuildInlineNumber(string label, double value, double min, double max, Action<double> set, double increment)
    {
        var panel = Column(0);
        Number(panel, label, value, min, max, set, increment);
        return panel;
    }

    Control BuildInlineToggle(string label, bool value, Action<bool> set)
    {
        var panel = Column(0);
        Toggle(panel, label, value, set);
        return panel;
    }
}
