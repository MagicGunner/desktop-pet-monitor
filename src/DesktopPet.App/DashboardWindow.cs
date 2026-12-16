using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>Owns the monitor visuals. PetWindow owns the hover policy.</summary>
public sealed class DashboardWindow : Window, IDisposable
{
    readonly MonitorViewModel vm;
    readonly StackPanel cards = new() { Spacing = 7 };
    readonly TextBlock titleText = new() { Text = "DesktopPet", FontWeight = FontWeight.SemiBold, FontSize = 13 };
    readonly Ellipse statusDot = new() { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock updated = new() { FontSize = 10 };
    readonly Border noticeBox;
    readonly TextBlock notice = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap };
    readonly Border headerDivider = new() { Height = 1, Margin = new Thickness(0, 8, 0, 8) };
    readonly Border surface;
    readonly Button pin;
    readonly Button refresh;
    readonly Button settingsBtn;
    readonly Button traffic;
    readonly TextBlock trafficText = new(){FontSize=12,TextWrapping=TextWrapping.Wrap};
    readonly List<WidgetCard> widgets = [];
    readonly DispatcherTimer countdown = new() { Interval = TimeSpan.FromSeconds(1) };
    Window? anchor;
    DateTimeOffset lastUpdate;

    // Crisp 16x16 vector icon paths
    static readonly Geometry RefreshIcon = Geometry.Parse("M13.5 8a5.5 5.5 0 1 1-1.35-3.6M13.5 2.5v2.4h-2.4");
    static readonly Geometry PinIcon = Geometry.Parse("M9.8 2.2l4 4-1.2 1.2-.8-.3-2.6 2.6.5 1.8-1 1-2.5-2.5-3.5 3.5-.7-.7 3.5-3.5L3 6.8l1-1 1.8.5 2.6-2.6-.3-.8 1.7-.7z");
    static readonly Geometry SettingsIcon = Geometry.Parse("M8 5.2a2.8 2.8 0 1 0 0 5.6 2.8 2.8 0 0 0 0-5.6zM8 1.8v1.5M8 12.7v1.5M1.8 8h1.5M12.7 8h1.5M3.6 3.6l1.1 1.1M11.3 11.3l1.1 1.1M12.4 3.6l-1.1 1.1M4.7 11.3l-1.1 1.1");

    public DashboardWindow(MonitorViewModel vm, Action openSettings, Action togglePin,Action? openTraffic=null)
    {
        this.vm = vm;
        Title = "DesktopPet Monitor · Dashboard";
        WindowDecorations = WindowDecorations.None;
        CanResize = false;
        ShowInTaskbar = false;
        ShowActivated = false;
        Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        SizeToContent = SizeToContent.Height;

        refresh = IconButton(RefreshIcon, () => _ = vm.RefreshAi());
        refresh.Name = "RefreshQuota";
        pin = IconButton(PinIcon, togglePin);
        settingsBtn = IconButton(SettingsIcon, openSettings);
        traffic=new Button{Name="QueryTraffic",Content=trafficText,HorizontalAlignment=HorizontalAlignment.Stretch,
            HorizontalContentAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,7),Padding=new Thickness(6,5)};
        traffic.Click+=(_,_)=> (openTraffic??openSettings)();

        var titleStack = new StackPanel
        {
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { statusDot, titleText },
                },
                updated,
            },
        };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { refresh, pin, settingsBtn },
        };

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 8,
        };
        header.Children.Add(titleStack);
        Grid.SetColumn(actions, 1);
        header.Children.Add(actions);

        noticeBox = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(9, 6),
            Margin = new Thickness(0, 0, 0, 7),
            IsVisible = false,
            Child = notice,
        };

        var scroll = new ScrollViewer
        {
            Content = cards,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };

        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(headerDivider, Dock.Top);
        DockPanel.SetDock(noticeBox, Dock.Top);
        DockPanel.SetDock(traffic,Dock.Top);
        layout.Children.Add(header);
        layout.Children.Add(headerDivider);
        layout.Children.Add(noticeBox);
        layout.Children.Add(traffic);
        layout.Children.Add(scroll);

        surface = new Border
        {
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Child = layout,
        };
        Content = surface;

        vm.Updated += OnUpdated;
        countdown.Tick += (_, _) => Paint();
        PropertyChanged += (_, e) =>
        {
            if (e.Property != IsVisibleProperty) return;
            if (IsVisible) countdown.Start();
            else countdown.Stop();
        };
        SizeChanged += (_, _) => { if (anchor is not null) Reposition(anchor); };
    }

    static Button IconButton(Geometry geometry, Action action)
    {
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = geometry,
            Width = 14,
            Height = 14,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.45,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
        };
        var button = new Button
        {
            Content = path,
        };
        button.Classes.Add("icon-btn");
        button.Click += (_, _) => action();
        return button;
    }

    static void TintIcon(Button button, IBrush stroke)
    {
        if (button.Content is Avalonia.Controls.Shapes.Path path)
            path.Stroke = stroke;
    }

    public void Configure()
    {
        var settings = vm.Settings;
        var palette = UiPalette.For(settings.LightTheme);
        var english = settings.Language == "en";

        Width = settings.CompactMode ? Math.Min(settings.PanelWidth, 280) : settings.PanelWidth;
        surface.Padding = settings.CompactMode ? new Thickness(10) : new Thickness(12);
        surface.Background = palette.PanelBg;
        surface.BorderBrush = palette.PanelBorder;
        headerDivider.Background = palette.SurfaceBorder;
        statusDot.Fill = palette.AccentBright;
        titleText.Foreground = palette.TextPrimary;
        updated.Foreground = palette.TextSubtle;
        noticeBox.Background = palette.AccentSoftBg;
        notice.Foreground = palette.AccentBright;
        trafficText.Foreground=palette.AccentBright;
        traffic.Background=palette.AccentSoftBg;

        ToolTip.SetTip(refresh, english ? "Refresh AI quota" : "刷新 AI 额度 / Refresh AI");
        ToolTip.SetTip(settingsBtn, english ? "Settings" : "设置 / Settings");
        TintIcon(refresh, palette.TextPrimary);
        TintIcon(settingsBtn, palette.TextPrimary);

        cards.Spacing = settings.CompactMode ? 5 : 7;
        cards.Children.Clear();
        widgets.Clear();
        foreach (var config in QuotaWidgets.Visible(settings.Widgets))
        {
            var card = new WidgetCard(vm, config);
            widgets.Add(card);
            cards.Children.Add(card);
        }

        UpdatePin();
        if (IsVisible) Paint(force: true);
    }

    public void UpdatePin()
    {
        var pinned = vm.Settings.PanelPinned;
        var palette = UiPalette.For(vm.Settings.LightTheme);
        var english = vm.Settings.Language == "en";
        pin.Classes.Set("accent-active", pinned);
        TintIcon(pin, pinned ? palette.AccentBright : palette.TextPrimary);
        ToolTip.SetTip(pin, pinned
            ? (english ? "Unpin panel" : "取消固定 / Unpin")
            : (english ? "Pin panel" : "固定面板 / Pin"));
    }

    public void SetStatus(string status)
    {
        notice.Text = status;
        noticeBox.IsVisible = !string.IsNullOrWhiteSpace(status);
    }

    public void Reveal(Window pet)
    {
        anchor = pet;
        // Hover only renders the last manual sample.
        Paint(force: true);
        Reposition(pet, opening: true);
        Show(pet);
        Reposition(pet);
    }

    public void Reposition(Window pet, bool opening = false)
    {
        if (!opening && !IsVisible) return;
        var box = new PixelRect(pet.Position, PixelSize.FromSize(pet.ClientSize, pet.RenderScaling));
        var center = new PixelPoint(box.X + box.Width / 2, box.Y + box.Height / 2);
        var screen = pet.Screens.ScreenFromPoint(center) ?? pet.Screens.Primary;
        if (screen is null) return;
        var area = screen.WorkingArea;
        var scale = screen.Scaling;
        var desiredWidth = vm.Settings.CompactMode ? Math.Min(vm.Settings.PanelWidth, 280) : vm.Settings.PanelWidth;
        Width = Math.Min(desiredWidth, area.Width / scale);
        MaxHeight = Math.Min(660, area.Height / scale - 16);
        surface.Measure(new Size(Width, MaxHeight));
        var size = PixelSize.FromSize(new Size(Width, Math.Min(surface.DesiredSize.Height, MaxHeight)), scale);
        if(pet is PetWindow {OnTaskbar:true} && (box.Y>=area.Bottom-1 || box.Bottom<=area.Y+1))
        {
            Position=new PixelPoint(Math.Clamp(center.X-size.Width/2,area.X,Math.Max(area.X,area.Right-size.Width)),
                box.Y>=area.Bottom-1?Math.Max(area.Y,area.Bottom-size.Height):area.Y);
        }
        else Position=Place(box,area,size,vm.Settings.PanelLeft);
    }

    public static PixelPoint Place(PixelRect pet,PixelRect area,PixelSize panel,bool preferLeft)
    {
        var left = pet.X - panel.Width;
        var right = pet.Right;
        var x = preferLeft
            ? left >= area.X || right + panel.Width > area.Right ? left : right
            : right + panel.Width <= area.Right || left < area.X ? right : left;
        return new PixelPoint(
            Math.Clamp(x, area.X, Math.Max(area.X, area.Right - panel.Width)),
            Math.Clamp(pet.Y, area.Y, Math.Max(area.Y, area.Bottom - panel.Height)));
    }

    void OnUpdated()
    {
        lastUpdate = DateTimeOffset.Now;
        if (IsVisible) Paint();
    }

    void Paint(bool force = false)
    {
        var now = DateTimeOffset.Now;
        var english = vm.Settings.Language == "en";
        var stamp = lastUpdate == default
            ? (english ? "Waiting for samples" : "等待采样 / Waiting")
            : (english ? $"System {lastUpdate:HH:mm:ss}" : $"系统 {lastUpdate:HH:mm:ss}");
        if (updated.Text != stamp) updated.Text = stamp;
        var caption=(english?"Traffic":"查询流量")+"   ↓ "+vm.TrafficText("network.received")+"   ↑ "+vm.TrafficText("network.sent")+"  ›";
        var speeds=vm.SpeedSummary("    ");
        if(speeds.Length>0)caption+="\n"+speeds;
        if(trafficText.Text!=caption)trafficText.Text=caption;
        foreach (var widget in widgets) widget.Update(now, force);
    }

    internal void Capture(string path)
    {
        var dpi=96*RenderScaling;
        using var bitmap=new RenderTargetBitmap(PixelSize.FromSize(surface.Bounds.Size,RenderScaling),new Vector(dpi,dpi));
        bitmap.Render(surface);
        bitmap.Save(path,PngBitmapEncoderOptions.Default);
    }

    public void Dispose()
    {
        countdown.Stop();
        anchor = null;
        vm.Updated -= OnUpdated;
        Close();
    }

    sealed class WidgetCard : Border
    {
        readonly MonitorViewModel vm;
        readonly WidgetConfig config;
        readonly TextBlock value;
        readonly ProgressBar? bar;
        readonly Polyline? sparkline;
        readonly QuotaGaugeView? gauge;
        readonly TextBlock? quotaTime;
        readonly UiPalette palette;
        readonly IBrush metricBrush;
        DateTimeOffset due;

        public WidgetCard(MonitorViewModel vm, WidgetConfig config)
        {
            this.vm = vm;
            this.config = config;
            var settings = vm.Settings;
            var compact = settings.CompactMode;
            palette = UiPalette.For(settings.LightTheme);
            metricBrush = UiTheme.ResolveMetricBrush(config.Color, settings.LightTheme);

            var title = new TextBlock
            {
                Text = QuotaWidgets.Title(config),
                FontSize = compact ? 11 : 12,
                FontWeight = FontWeight.Medium,
                Foreground = palette.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };

            value = new TextBlock
            {
                Foreground = metricBrush,
                FontSize = compact ? Math.Min(config.FontSize, 13) : Math.Min(config.FontSize, 16),
                FontWeight = FontWeight.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
                TextAlignment = TextAlignment.Right,
                TextWrapping = TextWrapping.Wrap,
            };

            var column = new StackPanel { Spacing = compact ? 4 : 6 };

            if (config.Kind == WidgetKind.QuotaRing)
            {
                var heading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 6 };
                quotaTime = new TextBlock { FontSize = compact ? 10 : 11, Foreground = palette.TextMuted };
                Grid.SetColumn(quotaTime, 1);
                heading.Children.Add(title);
                heading.Children.Add(quotaTime);
                column.Children.Add(heading);
                gauge = new QuotaGaugeView { Compact = compact };
                column.Children.Add(gauge);
            }
            else
            {
                var header = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    ColumnSpacing = 8,
                };
                header.Children.Add(title);
                Grid.SetColumn(value, 1);
                header.Children.Add(value);
                column.Children.Add(header);
            }

            if (config.Kind == WidgetKind.Progress)
            {
                bar = new ProgressBar
                {
                    Minimum = 0,
                    Maximum = 100,
                    Height = compact ? 4 : 5,
                    Foreground = metricBrush,
                    Background = palette.RingFullTrack,
                };
                column.Children.Add(bar);
            }

            if (config.Kind == WidgetKind.Sparkline)
            {
                sparkline = new Polyline
                {
                    Height = compact ? 24 : 30,
                    Stroke = metricBrush,
                    StrokeThickness = 1.8,
                };
                column.Children.Add(sparkline);
            }

            MinHeight = config.Kind == WidgetKind.QuotaRing
                ? 0
                : compact
                    ? 36
                    : Math.Min(config.Height, 56);
            HorizontalAlignment = HorizontalAlignment.Stretch;
            Padding = compact ? new Thickness(9, 7) : new Thickness(11, 9);
            CornerRadius = new CornerRadius(10);
            Background = palette.ElevatedBg;
            BorderBrush = palette.ElevatedBorder;
            BorderThickness = new Thickness(1);
            Child = column;
        }

        public void Update(DateTimeOffset now, bool force)
        {
            if (!force && now < due) return;
            due = now.AddSeconds(config.Kind is WidgetKind.Countdown or WidgetKind.QuotaRing ? 1 : config.RefreshSeconds);
            if (gauge is not null)
            {
                var provider = config.Metric.Split('.')[0];
                var sample = vm.IsProviderEnabled(provider) ? vm.AiSnapshots.GetValueOrDefault(provider) : null;
                quotaTime!.Text = sample?.QueryStatus == QuotaStatus.Available
                    ? sample.UpdatedAt.ToLocalTime().ToString("HH:mm:ss") : "";
                gauge.Update(vm, config, now);
                return;
            }

            vm.Metrics.TryGetValue(config.Metric, out var metric);
            var english = vm.Settings.Language == "en";
            var unavailable = english ? "Unavailable" : "暂无数据";
            string text;
            bool hasNumeric = false;

            if (config.Kind == WidgetKind.Countdown)
            {
                text = UiTheme.FormatCountdown(metric?.ResetAt, now);
                hasNumeric = text != "—";
            }
            else if (metric is { Unit:"B", Value:double bytes })
            {
                hasNumeric = true;
                text = TrafficBytes.Format(bytes);
            }
            else if (metric?.Value is double number)
            {
                hasNumeric = true;
                try { text = number.ToString(config.Format) + (string.IsNullOrEmpty(metric.Unit) ? "" : " " + metric.Unit); }
                catch (FormatException) { text = number.ToString("0.0") + (string.IsNullOrEmpty(metric.Unit) ? "" : " " + metric.Unit); }
            }
            else
            {
                text = !string.IsNullOrWhiteSpace(metric?.Status) ? metric.Status : unavailable;
                hasNumeric = config.Metric == "clock" && !string.IsNullOrWhiteSpace(metric?.Status);
            }

            if (value.Text != text) value.Text = text;
            value.Foreground = hasNumeric ? metricBrush : palette.TextSubtle;

            if (bar is not null)
            {
                bar.IsVisible = metric?.Value is double;
                if (metric?.Value is double percent) bar.Value = Math.Clamp(percent, 0, 100);
            }

            if (sparkline is not null && vm.History.TryGetValue(config.Metric, out var history) && history.Count > 1)
            {
                var maximum = Math.Max(1, history.Max());
                var height = sparkline.Height - 2;
                var width = Math.Max(40, (Bounds.Width > 24 ? Bounds.Width - 22 : Math.Min(config.Width, 240)));
                sparkline.Points = new Avalonia.Collections.AvaloniaList<Point>(
                    history.Select((n, i) => new Point(i * width / (history.Count - 1), height - n / maximum * (height - 2))));
            }
        }
    }
}
