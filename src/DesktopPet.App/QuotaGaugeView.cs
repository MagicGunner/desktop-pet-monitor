using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>Shared quota presentation for the dashboard and the settings preview.</summary>
public sealed class QuotaGaugeView : StackPanel
{
    readonly Dictionary<string, GroupView> groups = new(StringComparer.Ordinal);
    readonly TextBlock status = new() { FontSize = 11, TextWrapping = TextWrapping.Wrap };

    public QuotaGaugeView()
    {
        Spacing = 8;
        Children.Add(status);
    }

    public static string StatusText(QuotaStatus status, bool english) => status switch
    {
        QuotaStatus.Available => english ? "Connected" : "已连接 / Connected",
        QuotaStatus.Stale => english ? "Stale" : "数据过期 / Stale",
        QuotaStatus.LoginRequired => english ? "Sign in to the CLI" : "请登录 CLI / Sign in to the CLI",
        QuotaStatus.Unsupported => english ? "Unsupported response" : "不支持的响应 / Unsupported response",
        QuotaStatus.Failed => english ? "Unavailable" : "获取失败 / Unavailable",
        QuotaStatus.Disabled => english ? "Not configured" : "未配置 / Not configured",
        _ => english ? "Waiting for quota" : "等待额度 / Waiting for quota",
    };

    public void Update(MonitorViewModel vm, WidgetConfig config, DateTimeOffset now)
    {
        var provider = config.Metric.Split('.')[0];
        var enabled = vm.IsProviderEnabled(provider);
        var snapshot = vm.AiSnapshots.GetValueOrDefault(provider);
        var windows = vm.QuotaWindows(config, now);
        var providerStatus = !enabled ? QuotaStatus.Disabled : snapshot?.QueryStatus ?? QuotaStatus.NotFetched;
        if (providerStatus == QuotaStatus.Available && windows.Count > 0 && windows.All(w => w.Status == QuotaStatus.Stale))
            providerStatus = QuotaStatus.Stale;
        status.Text = vm.AiRefreshing.Contains(provider)
            ? vm.Settings.Language == "en" ? "Querying…" : "查询中 / Querying…"
            : StatusText(providerStatus, vm.Settings.Language == "en");
        status.IsVisible = providerStatus != QuotaStatus.Available || vm.AiRefreshing.Contains(provider);
        var byGroup = windows.GroupBy(w => w.GroupId).ToArray();
        if (!byGroup.Select(g => g.Key).SequenceEqual(groups.Keys))
        {
            while (Children.Count > 1) Children.RemoveAt(Children.Count - 1);
            groups.Clear();
            foreach (var group in byGroup)
            {
                var view = new GroupView();
                groups.Add(group.Key, view);
                Children.Add(view);
            }
        }
        foreach (var group in byGroup)
            groups[group.Key].Update(group.ToArray(), config, vm.Settings.LightTheme, vm.Settings.Language == "en", now);
    }

    sealed class GroupView : StackPanel
    {
        readonly RingDrawing ring = new();
        readonly TextBlock provider = new() { FontSize = 12, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock groupName = new() { FontSize = 9, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly Grid plot = new() { HorizontalAlignment = HorizontalAlignment.Center };
        readonly StackPanel rows = new() { Spacing = 4 };

        public GroupView()
        {
            Spacing = 5;
            plot.Children.Add(ring);
            plot.Children.Add(new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                IsHitTestVisible = false,
                Children = { provider, groupName },
            });
            Children.Add(plot);
            Children.Add(rows);
        }

        public void Update(IReadOnlyList<QuotaWindow> windows, WidgetConfig config, bool light, bool english, DateTimeOffset now)
        {
            var first = windows[0];
            var arcs = QuotaRing.Select(windows, config.RingMode);
            var diameter = Math.Min(config.GaugeSize, Math.Max(64, config.Width - 20));
            plot.Width = plot.Height = diameter;
            provider.MaxWidth = groupName.MaxWidth = Math.Max(38, diameter - 2 * config.GaugeThickness - 12);
            provider.Text = first.ProviderId == "codex" ? "CODEX" : "ANTIGRAVITY";
            provider.IsVisible = config.ShowProviderName;
            groupName.Text = first.GroupName;
            groupName.IsVisible = config.ShowModelGroup;
            ring.Update(arcs, config, light);
            while (rows.Children.Count < windows.Count)
                rows.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap });
            while (rows.Children.Count > windows.Count)
                rows.Children.RemoveAt(rows.Children.Count - 1);
            var ordered = windows.OrderBy(w => w.DurationMinutes switch { 300 => 0, 10080 => 1, _ => 2 }).ToArray();
            for (var i = 0; i < ordered.Length; i++)
            {
                var window = ordered[i];
                var text = (TextBlock)rows.Children[i];
                var detail = new List<string> { window.Label };
                if (config.ShowRemainingPercent && window.HasValue) detail.Add(window.RemainingPercent!.Value.ToString("0.#")+"%");
                if (config.ShowResetCountdown && window.HasValue) detail.Add(window.Countdown(now));
                if (window.Status != QuotaStatus.Available) detail.Add(StatusText(window.Status, english));
                var label = string.Join("  ·  ", detail);
                if (text.Text != label) text.Text = label;
                text.FontSize = Math.Clamp(config.FontSize, 10, 18);
                text.Foreground = RingDrawing.WindowBrush(window, config.WarningThreshold, config.Color, light);
            }
        }
    }

    sealed class RingDrawing : Control
    {
        IReadOnlyList<QuotaArc> arcs = [];
        double thickness = 9;
        double threshold = 10;
        string accent = "#7BD3CF";
        bool light;

        public void Update(IReadOnlyList<QuotaArc> next, WidgetConfig config, bool lightTheme)
        {
            if (arcs.SequenceEqual(next) && thickness == config.GaugeThickness &&
                threshold == config.WarningThreshold && accent == config.Color && light == lightTheme) return;
            arcs = next;
            thickness = config.GaugeThickness;
            threshold = config.WarningThreshold;
            accent = config.Color;
            light = lightTheme;
            InvalidateVisual();
        }

        public static IBrush WindowBrush(QuotaWindow window, double threshold, string accent, bool light) =>
            window.Status != QuotaStatus.Available ? Brush.Parse(light ? "#5D697A" : "#ADB9CB") :
            window.RemainingPercent < threshold ? Brush.Parse(light ? "#A04434" : "#FFAC89") :
            window.DurationMinutes == 10080 ? Brush.Parse(light ? "#424BA2" : "#A6B1FF") :
            PetWindow.MetricBrush(accent, light);

        public override void Render(DrawingContext context)
        {
            var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
            var radius = Math.Min(center.X, center.Y) - thickness / 2 - 1;
            if (radius <= 0) return;
            var rail = Brush.Parse(light ? "#CCD5DF" : "#415064");
            context.DrawEllipse(null, new Pen(rail, thickness), center, radius, radius);
            foreach (var arc in arcs)
            {
                if (arc.Fill <= 0) continue;
                var pen = new Pen(WindowBrush(arc.Window, threshold, accent, light), thickness, lineCap: PenLineCap.Flat);
                if (arc.Fill >= 360)
                {
                    context.DrawEllipse(null, pen, center, radius, radius);
                    continue;
                }
                var path = new StreamGeometry();
                using (var builder = path.Open())
                {
                    builder.BeginFigure(At(arc.Start, radius), isFilled: false);
                    builder.ArcTo(At(arc.Start + arc.Fill, radius), new Size(radius,radius), 0, arc.Fill > 180, SweepDirection.Clockwise);
                    builder.EndFigure(false);
                }
                context.DrawGeometry(null, pen, path);
            }
            if (arcs.Count == 2)
            {
                var separator = new Pen(Brush.Parse(light ? "#F5F7FA" : "#1D293A"), 1);
                foreach (var arc in arcs)
                    context.DrawLine(separator, At(arc.Start, radius-thickness/2), At(arc.Start, radius+thickness/2));
            }
            Point At(double degrees, double r)
            {
                var angle = degrees * Math.PI / 180;
                return new Point(center.X + r*Math.Cos(angle), center.Y + r*Math.Sin(angle));
            }
        }
    }
}
