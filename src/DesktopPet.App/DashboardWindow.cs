using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>Owns the monitor visuals. PetWindow owns the hover policy.</summary>
public sealed class DashboardWindow : Window, IDisposable
{
    readonly MonitorViewModel vm;
    readonly StackPanel cards = new() { Spacing = 6 };
    readonly TextBlock updated = new() { FontSize = 11 };
    readonly TextBlock notice = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap };
    readonly Border surface;
    readonly Button pin;
    readonly List<WidgetCard> widgets = [];
    readonly DispatcherTimer countdown = new() { Interval = TimeSpan.FromSeconds(1) };
    Window? anchor;
    DateTimeOffset lastUpdate;

    public DashboardWindow(MonitorViewModel vm, Action openSettings, Action togglePin)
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

        var header = new TextBlock { Text = "DesktopPet Monitor", FontWeight = FontWeight.SemiBold, FontSize = 15 };
        pin = PetWindow.Button("", togglePin);
        var refresh = PetWindow.Button("↻", () => _ = vm.RefreshAi());
        var settings = PetWindow.Button("⚙", openSettings);
        ToolTip.SetTip(refresh, "刷新 AI / Refresh AI");
        ToolTip.SetTip(settings, "设置 / Settings");
        var buttons = new WrapPanel { Children = { settings, refresh, pin } };
        var footer = new StackPanel { Spacing = 5, Children = { notice, updated, buttons } };
        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        layout.Children.Add(header);
        layout.Children.Add(footer);
        layout.Children.Add(new ScrollViewer
        {
            Margin = new(0,8),
            Content = cards,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });
        surface = new Border { Padding = new(12), CornerRadius = new(14), Child = layout };
        Content = surface;
        vm.Updated += OnUpdated;
        countdown.Tick += (_,_) => Paint();
        PropertyChanged += (_,e) =>
        {
            if (e.Property != IsVisibleProperty) return;
            if (IsVisible) countdown.Start();
            else countdown.Stop();
        };
        SizeChanged += (_,_) => { if (anchor is not null) Reposition(anchor); };
    }

    public void Configure()
    {
        var settings = vm.Settings;
        Width = settings.CompactMode ? Math.Min(settings.PanelWidth, 280) : settings.PanelWidth;
        surface.Background = Brush.Parse(settings.LightTheme ? "#FAF4F7FC" : "#FA172131");
        var muted = Brush.Parse(settings.LightTheme ? "#526479" : "#B8C7DA");
        notice.Foreground = updated.Foreground = muted;
        cards.Children.Clear();
        widgets.Clear();
        foreach (var config in settings.Widgets.Where(w => w.Enabled))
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
        pin.Content = vm.Settings.PanelPinned ? "取消固定 / Unpin" : "固定 / Pin";
    }

    public void SetStatus(string status) => notice.Text = status;

    public void Reveal(Window pet)
    {
        anchor = pet;
        // Cached metrics are available before the window is shown or a query starts.
        Paint(force: true);
        Reposition(pet, opening: true);
        Show(pet);
        Reposition(pet);
        _ = vm.RefreshAiIfDue();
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
        MaxHeight = Math.Min(640, area.Height / scale);
        surface.Measure(new Size(Width, MaxHeight));
        var size = PixelSize.FromSize(new Size(Width, Math.Min(surface.DesiredSize.Height, MaxHeight)), scale);
        Position=Place(box,area,size,vm.Settings.PanelLeft);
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
        updated.Text = lastUpdate == default ? "等待采样 / Waiting for samples" : $"更新 / Updated  {lastUpdate:HH:mm:ss}";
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
        readonly Avalonia.Controls.Shapes.Polyline? sparkline;
        readonly QuotaGaugeView? gauge;
        DateTimeOffset due;

        public WidgetCard(MonitorViewModel vm, WidgetConfig config)
        {
            this.vm = vm;
            this.config = config;
            var settings = vm.Settings;
            var color = PetWindow.MetricBrush(config.Color, settings.LightTheme);
            value = new TextBlock
            {
                Foreground = color,
                FontSize = settings.CompactMode ? Math.Min(config.FontSize,14) : config.FontSize,
                TextWrapping = TextWrapping.Wrap,
            };
            var title = new TextBlock { Text = config.Name, FontSize = 11, TextWrapping = TextWrapping.Wrap };
            var column = new StackPanel { Spacing = 4, Children = { title } };
            if (config.Kind == WidgetKind.QuotaRing)
            {
                gauge = new QuotaGaugeView();
                column.Children.Add(gauge);
            }
            else column.Children.Add(value);
            if (config.Kind == WidgetKind.Progress)
            {
                bar = new ProgressBar { Minimum = 0, Maximum = 100, Height = 5, Foreground = color };
                column.Children.Add(bar);
            }
            if (config.Kind == WidgetKind.Sparkline)
            {
                sparkline = new() { Height = 30, Stroke = color, StrokeThickness = 2 };
                column.Children.Add(sparkline);
            }
            MinHeight = settings.CompactMode ? 40 : config.Height;
            MaxWidth = config.Width + 16;
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
            Padding = new(8);
            CornerRadius = new(8);
            Background = Brush.Parse(settings.LightTheme ? "#E8EFF6" : "#243247");
            Child = column;
        }

        public void Update(DateTimeOffset now, bool force)
        {
            if (!force && now < due) return;
            due = now.AddSeconds(config.Kind is WidgetKind.Countdown or WidgetKind.QuotaRing ? 1 : config.RefreshSeconds);
            if (gauge is not null)
            {
                gauge.Update(vm, config, now);
                return;
            }
            vm.Metrics.TryGetValue(config.Metric, out var metric);
            var text = metric?.Status ?? "暂无数据 / Unavailable";
            if (config.Kind == WidgetKind.Countdown)
                text = metric?.ResetAt is {} reset && reset > now ? (reset-now).ToString(@"d\.hh\:mm\:ss") : "—";
            else if (metric?.Value is double number)
            {
                try { text = number.ToString(config.Format) + " " + metric.Unit; }
                catch (FormatException) { text = number.ToString("0.0") + " " + metric.Unit; }
            }
            if (value.Text != text) value.Text = text;
            if (bar is not null)
            {
                bar.IsVisible = metric?.Value is double;
                if (metric?.Value is double percent) bar.Value = percent;
            }
            if (sparkline is not null && vm.History.TryGetValue(config.Metric, out var history) && history.Count > 1)
            {
                var maximum = Math.Max(1, history.Max());
                var width = Math.Min(config.Width, Math.Max(1, Bounds.Width - 16));
                sparkline.Points = new Avalonia.Collections.AvaloniaList<Point>(
                    history.Select((n,i) => new Point(i*width/(history.Count-1),30-n/maximum*28)));
            }
        }
    }
}
