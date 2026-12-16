using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>Shared Codex-style quota ring gauge for the hover dashboard, widget preview, and AI settings.</summary>
public sealed class QuotaGaugeView : StackPanel
{
    readonly Dictionary<string, GroupView> groups = new(StringComparer.Ordinal);
    readonly Border statusPill;
    readonly Ellipse statusDot;
    readonly TextBlock statusText;
    readonly EmptyStateView emptyView;

    /// <summary>When true (e.g. on Settings → AI), also displays the green Connected pill.</summary>
    public bool ShowConnectedBadge { get; set; }

    /// <summary>Optional tighter layout used inside the compact hover dashboard.</summary>
    public bool Compact { get; set; }
    public bool FrameGroups { get; set; }

    public QuotaGaugeView()
    {
        Spacing = 8;
        statusDot = new Ellipse
        {
            Width = 7,
            Height = 7,
            VerticalAlignment = VerticalAlignment.Center,
        };
        statusText = new TextBlock
        {
            FontSize = 11,
            FontWeight = FontWeight.Medium,
            TextWrapping = TextWrapping.Wrap,
        };
        statusPill = new Border
        {
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(8, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { statusDot, statusText },
            },
        };
        emptyView = new EmptyStateView { IsVisible = false };
        Children.Add(statusPill);
        Children.Add(emptyView);
    }

    public static string StatusText(QuotaStatus status, bool english) => status switch
    {
        QuotaStatus.Available => english ? "Connected" : "已连接 / Connected",
        QuotaStatus.Stale => english ? "Stale" : "数据过期 / Stale",
        QuotaStatus.LoginRequired => english ? "Sign in to CLI" : "请登录 CLI / Sign in",
        QuotaStatus.Unsupported => english ? "Unsupported" : "不支持的响应 / Unsupported",
        QuotaStatus.Failed => english ? "Unavailable" : "获取失败 / Unavailable",
        QuotaStatus.Disabled => english ? "Not configured" : "未配置 / Not configured",
        _ => english ? "Not refreshed" : "尚未刷新 / Not refreshed",
    };

    public static QuotaStatus ResolveProviderStatus(
        bool enabled, AiUsageSnapshot? snapshot, IReadOnlyList<QuotaWindow> windows)
    {
        if (!enabled) return QuotaStatus.Disabled;
        var providerStatus = snapshot?.QueryStatus ?? QuotaStatus.NotFetched;
        if (providerStatus == QuotaStatus.Available && windows.Count > 0 && windows.All(w => w.Status == QuotaStatus.Stale))
            return QuotaStatus.Stale;
        return providerStatus;
    }

    public static (IBrush Foreground, IBrush Background) StatusColors(
        QuotaStatus status, bool querying, UiPalette palette)
    {
        if (querying) return (palette.AccentBright, palette.AccentSoftBg);
        return status switch
        {
            QuotaStatus.Available => (palette.Success, palette.SuccessSoftBg),
            QuotaStatus.Stale => (palette.Warning, palette.WarningSoftBg),
            QuotaStatus.LoginRequired => (palette.Warning, palette.WarningSoftBg),
            QuotaStatus.Failed or QuotaStatus.Unsupported => (palette.Danger, palette.DangerSoftBg),
            _ => (palette.TextMuted, palette.ElevatedBg),
        };
    }

    public void Update(MonitorViewModel vm, WidgetConfig config, DateTimeOffset now)
    {
        var provider = config.Metric.Split('.')[0];
        var enabled = vm.IsProviderEnabled(provider);
        var snapshot = vm.AiSnapshots.GetValueOrDefault(provider);
        var windows = vm.QuotaWindows(config, now);
        var querying = vm.AiRefreshing.Contains(provider);
        var providerStatus = ResolveProviderStatus(enabled, snapshot, windows);
        var light = vm.Settings.LightTheme;
        var english = vm.Settings.Language == "en";
        var palette = UiPalette.For(light);

        var (fg, bg) = StatusColors(providerStatus, querying, palette);
        statusDot.Fill = fg;
        statusText.Foreground = fg;
        statusPill.Background = bg;
        var nextStatus = querying
            ? (english ? "Querying…" : "查询中 / Querying…")
            : StatusText(providerStatus, english);
        if (statusText.Text != nextStatus) statusText.Text = nextStatus;
        statusPill.IsVisible = ShowConnectedBadge || querying || providerStatus != QuotaStatus.Available;

        var byGroup = windows.GroupBy(w => w.GroupId).ToArray();
        if (!byGroup.Select(g => g.Key).SequenceEqual(groups.Keys))
        {
            while (Children.Count > 2) Children.RemoveAt(Children.Count - 1);
            groups.Clear();
            foreach (var group in byGroup)
            {
                var view = new GroupView();
                groups.Add(group.Key, view);
                Children.Add(view);
            }
        }

        if (byGroup.Length == 0)
        {
            emptyView.IsVisible = true;
            emptyView.Update(provider, providerStatus, querying, config, palette, english);
            return;
        }

        emptyView.IsVisible = false;
        var multiGroup = FrameGroups || byGroup.Length > 1;
        foreach (var group in byGroup)
            groups[group.Key].Update(group.ToArray(), config, palette, english, now, Compact, multiGroup);
    }

    /// <summary>Placeholder dashed ring when no quota data has been fetched or retrieval failed (never shows fake 0%).</summary>
    sealed class EmptyStateView : StackPanel
    {
        readonly RingDrawing ring = new();
        readonly TextBlock title = new() { FontSize = 11, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock marker = new() { FontSize = 14, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center, Text = "—" };
        readonly Grid plot = new() { HorizontalAlignment = HorizontalAlignment.Center };
        readonly TextBlock hint = new() { FontSize = 11, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };

        public EmptyStateView()
        {
            Spacing = 6;
            HorizontalAlignment = HorizontalAlignment.Stretch;
            plot.Children.Add(ring);
            plot.Children.Add(new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 2,
                IsHitTestVisible = false,
                Children = { title, marker },
            });
            Children.Add(plot);
            Children.Add(hint);
        }

        public void Update(string provider, QuotaStatus status, bool querying, WidgetConfig config, UiPalette palette, bool english)
        {
            var diameter = Math.Clamp(config.GaugeSize * 0.85, 72, 132);
            plot.Width = plot.Height = diameter;
            title.MaxWidth = Math.Max(42, diameter - 2 * config.GaugeThickness - 14);
            title.Text = provider.Equals("codex", StringComparison.OrdinalIgnoreCase) ? "CODEX" : "ANTIGRAVITY";
            title.Foreground = palette.TextMuted;
            title.IsVisible = config.ShowProviderName;
            marker.Text = querying ? "…" : "—";
            marker.Foreground = status is QuotaStatus.Failed or QuotaStatus.Unsupported ? palette.Danger : palette.TextSubtle;
            ring.Update([], config, palette, dashedEmpty: true);

            hint.Foreground = palette.TextMuted;
            var message = status switch
            {
                QuotaStatus.Disabled => english ? "Enable provider in Settings → AI" : "请在 设置 → AI 中启用 / Enable in Settings → AI",
                QuotaStatus.LoginRequired => english ? "Sign in via CLI, then refresh" : "请先登录官方 CLI 后刷新 / Sign in via CLI",
                QuotaStatus.Failed or QuotaStatus.Unsupported => english ? "Quota unavailable (not 0%)" : "无法获取额度（非 0%） / Quota unavailable",
                _ when querying => english ? "Fetching quota…" : "正在查询额度…",
                _ => english ? "Click Refresh to check quota" : "点击刷新查询额度 / Click Refresh",
            };
            if (hint.Text != message) hint.Text = message;
        }
    }

    sealed class GroupView : Border
    {
        readonly RingDrawing ring = new();
        readonly TextBlock providerLabel = new() { FontSize = 10, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock groupLabel = new() { FontSize = 11, FontWeight = FontWeight.SemiBold, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock centerValue = new() { FontSize = 15, FontWeight = FontWeight.Bold, TextAlignment = TextAlignment.Center };
        readonly Grid plot = new() { HorizontalAlignment = HorizontalAlignment.Center };
        readonly StackPanel rows = new() { Spacing = 4 };
        readonly StackPanel container = new() { Spacing = 8 };

        public GroupView()
        {
            plot.Children.Add(ring);
            plot.Children.Add(new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Spacing = 1,
                IsHitTestVisible = false,
                Children = { providerLabel, groupLabel, centerValue },
            });
            container.Children.Add(plot);
            container.Children.Add(rows);
            Child = container;
        }

        public void Update(
            IReadOnlyList<QuotaWindow> windows,
            WidgetConfig config,
            UiPalette palette,
            bool english,
            DateTimeOffset now,
            bool compact,
            bool multiGroup)
        {
            if (multiGroup)
            {
                Background = palette.ElevatedBg;
                BorderBrush = palette.ElevatedBorder;
                BorderThickness = new Thickness(1);
                CornerRadius = new CornerRadius(10);
                Padding = compact ? new Thickness(8, 8) : new Thickness(10, 10);
            }
            else
            {
                Background = Brushes.Transparent;
                BorderBrush = Brushes.Transparent;
                BorderThickness = new Thickness(0);
                CornerRadius = new CornerRadius(0);
                Padding = new Thickness(0);
            }

            var first = windows[0];
            var arcs = QuotaRing.Select(windows, config.RingMode);
            var maxFit = Math.Max(72, (compact ? Math.Min(config.Width, 240) : config.Width) - 24);
            var desired = compact ? Math.Min(config.GaugeSize, 118) : config.GaugeSize;
            var diameter = Math.Clamp(Math.Min(desired, maxFit), 72, 220);
            plot.Width = plot.Height = diameter;

            var innerWidth = Math.Max(42, diameter - 2 * config.GaugeThickness - 16);
            providerLabel.MaxWidth = groupLabel.MaxWidth = centerValue.MaxWidth = innerWidth;

            var providerTitle = first.ProviderId.Equals("codex", StringComparison.OrdinalIgnoreCase) ? "CODEX" : "ANTIGRAVITY";
            var distinctGroup = !string.IsNullOrWhiteSpace(first.GroupName) &&
                                !first.GroupName.Equals(first.ProviderId, StringComparison.OrdinalIgnoreCase) &&
                                !first.GroupName.Equals(providerTitle, StringComparison.OrdinalIgnoreCase);

            providerLabel.Text = providerTitle;
            providerLabel.Foreground = palette.TextMuted;
            providerLabel.IsVisible = config.ShowProviderName;

            groupLabel.Text = first.GroupName;
            groupLabel.Foreground = palette.TextPrimary;
            groupLabel.IsVisible = config.ShowModelGroup && (distinctGroup || !config.ShowProviderName);

            // Show bold center percentage for single-window full rings, or a subtle "5h · 7d" / "—" indicator
            if (arcs.Count == 1 && arcs[0].Window.HasValue && config.ShowRemainingPercent)
            {
                centerValue.Text = $"{arcs[0].Window.RemainingPercent!.Value:0.#}%";
                centerValue.Foreground = RingDrawing.WindowBrush(arcs[0].Window, config.WarningThreshold, config.Color, palette);
                centerValue.FontSize = diameter >= 120 ? 17 : 13;
                centerValue.IsVisible = true;
            }
            else if (arcs.All(a => !a.Window.HasValue))
            {
                centerValue.Text = "—";
                centerValue.Foreground = palette.TextSubtle;
                centerValue.FontSize = 15;
                centerValue.IsVisible = true;
            }
            else
            {
                centerValue.IsVisible = false;
            }

            ring.Update(arcs, config, palette, dashedEmpty: arcs.All(a => !a.Window.HasValue));

            var ordered = windows
                .OrderBy(w => w.DurationMinutes switch { 300 => 0, 10080 => 1, _ => 2 })
                .ToArray();

            while (rows.Children.Count < ordered.Length)
                rows.Children.Add(new LegendRow());
            while (rows.Children.Count > ordered.Length)
                rows.Children.RemoveAt(rows.Children.Count - 1);

            var rowFont = Math.Clamp(compact ? Math.Min(config.FontSize, 12) : Math.Min(config.FontSize, 13), 10, 15);
            for (var i = 0; i < ordered.Length; i++)
            {
                ((LegendRow)rows.Children[i]).Update(ordered[i], config, palette, english, now, rowFont);
            }
        }
    }

    sealed class LegendRow : Grid
    {
        readonly Ellipse dot;
        readonly TextBlock name;
        readonly TextBlock countdown;
        readonly TextBlock percent;

        public LegendRow()
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto");
            ColumnSpacing = 6;
            VerticalAlignment = VerticalAlignment.Center;

            dot = new Ellipse { Width = 7, Height = 7, VerticalAlignment = VerticalAlignment.Center };
            name = new TextBlock { FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var left = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { dot, name },
            };

            countdown = new TextBlock
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            percent = new TextBlock
            {
                FontWeight = FontWeight.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 36,
                TextAlignment = TextAlignment.Right,
            };

            Children.Add(left);
            SetColumn(countdown, 1);
            Children.Add(countdown);
            SetColumn(percent, 2);
            Children.Add(percent);
        }

        public void Update(QuotaWindow window, WidgetConfig config, UiPalette palette, bool english, DateTimeOffset now, double fontSize)
        {
            var brush = RingDrawing.WindowBrush(window, config.WarningThreshold, config.Color, palette);
            dot.Fill = brush;

            var labelText = window.Label;
            if (window.Status == QuotaStatus.Stale)
                labelText += english ? " (stale)" : " (过期)";
            if (name.Text != labelText) name.Text = labelText;
            name.FontSize = fontSize;
            name.Foreground = palette.TextPrimary;

            var cdText = config.ShowResetCountdown && window.HasValue
                ? UiTheme.FormatCountdown(window, now)
                : window.Status != QuotaStatus.Available && !window.HasValue
                    ? StatusText(window.Status, english)
                    : "";
            if (countdown.Text != cdText) countdown.Text = cdText;
            countdown.FontSize = Math.Max(10, fontSize - 1);
            countdown.Foreground = window.Status is QuotaStatus.Failed or QuotaStatus.Unsupported
                ? palette.Danger
                : palette.TextMuted;
            countdown.IsVisible = !string.IsNullOrEmpty(cdText);

            var pctText = !config.ShowRemainingPercent
                ? ""
                : window.HasValue
                    ? $"{window.RemainingPercent!.Value:0.#}%"
                    : "—";
            if (percent.Text != pctText) percent.Text = pctText;
            percent.FontSize = fontSize;
            percent.Foreground = brush;
            percent.IsVisible = config.ShowRemainingPercent;
        }
    }

    internal sealed class RingDrawing : Control
    {
        public string? MiniWeeklyColor { get; init; }
        const double AnimationMs = 220;
        readonly DispatcherTimer animTimer = new() { Interval = TimeSpan.FromMilliseconds(20) };
        IReadOnlyList<QuotaArc> arcs = [];
        double[] startFills = [];
        double[] currentFills = [];
        double[] targetFills = [];
        long animStart;
        bool animating;
        bool attached;
        double thickness = 9;
        double threshold = 10;
        string accent = "#2DD4BF";
        UiPalette palette = UiPalette.Dark;
        bool dashedEmpty;

        public RingDrawing()
        {
            RenderOptions.SetEdgeMode(this, EdgeMode.Antialias);
            animTimer.Tick += OnAnimationTick;
            AttachedToVisualTree += (_, _) => attached = true;
            DetachedFromVisualTree += (_, _) =>
            {
                attached = false;
                StopAnimation();
            };
        }

        public void Update(IReadOnlyList<QuotaArc> next, WidgetConfig config, UiPalette nextPalette, bool dashedEmpty)
        {
            var sameArcs = arcs.SequenceEqual(next);
            if (sameArcs &&
                Math.Abs(thickness - config.GaugeThickness) < 0.01 &&
                Math.Abs(threshold - config.WarningThreshold) < 0.01 &&
                accent == config.Color &&
                ReferenceEquals(palette, nextPalette) &&
                this.dashedEmpty == dashedEmpty)
                return;

            var nextTargets = next.Select(a => a.Fill).ToArray();
            var sameLayout = arcs.Count == next.Count && arcs.Zip(next).All(pair =>
                pair.First.Start == pair.Second.Start && pair.First.Span == pair.Second.Span &&
                pair.First.Window.WindowId == pair.Second.Window.WindowId &&
                pair.First.Window.HasValue && pair.Second.Window.HasValue &&
                pair.Second.Window.Status == QuotaStatus.Available);
            var canAnimate = attached && IsEffectivelyVisible && sameLayout && nextTargets.Length > 0 &&
                             !currentFills.SequenceEqual(nextTargets);

            arcs = next;
            thickness = config.GaugeThickness;
            threshold = config.WarningThreshold;
            accent = config.Color;
            palette = nextPalette;
            this.dashedEmpty = dashedEmpty;
            targetFills = nextTargets;

            if (canAnimate)
            {
                startFills = (double[])currentFills.Clone();
                animStart = System.Diagnostics.Stopwatch.GetTimestamp();
                animating = true;
                animTimer.Start();
            }
            else
            {
                StopAnimation();
                currentFills = (double[])nextTargets.Clone();
            }

            InvalidateVisual();
        }

        void OnAnimationTick(object? sender, EventArgs e)
        {
            if (!animating || !attached || !IsEffectivelyVisible)
            {
                StopAnimation();
                return;
            }
            var t = Math.Clamp(System.Diagnostics.Stopwatch.GetElapsedTime(animStart).TotalMilliseconds / AnimationMs, 0, 1);
            var eased = 1 - Math.Pow(1 - t, 3); // cubic ease-out
            for (var i = 0; i < targetFills.Length; i++)
                currentFills[i] = startFills[i] + (targetFills[i] - startFills[i]) * eased;
            InvalidateVisual();
            if (t >= 1) StopAnimation();
        }

        void StopAnimation()
        {
            animating = false;
            animTimer.Stop();
            if (currentFills.Length == targetFills.Length)
                targetFills.CopyTo(currentFills, 0);
        }

        public static IBrush WindowBrush(QuotaWindow window, double threshold, string accent, UiPalette palette)
        {
            if (!window.HasValue || window.Status is QuotaStatus.Failed or QuotaStatus.Unsupported)
                return palette.RingMuted;
            if (window.Status != QuotaStatus.Available)
                return palette.RingMuted;
            if (window.RemainingPercent < threshold)
                return palette.Warning;
            if (window.DurationMinutes == 10080)
                return palette.RingWeekly;
            if (window.DurationMinutes == 300)
                return accent.Equals("#7BD3CF", StringComparison.OrdinalIgnoreCase)
                    ? palette.Ring5h
                    : UiTheme.ResolveMetricBrush(accent, palette.IsLight);
            return UiTheme.ResolveMetricBrush(accent, palette.IsLight);
        }

        static IBrush TrackBrush(QuotaArc arc, int totalArcs, UiPalette palette)
        {
            if (totalArcs == 2)
                return arc.Window.DurationMinutes == 10080 ? palette.RingWeeklyTrack : palette.Ring5hTrack;
            return palette.RingFullTrack;
        }

        public override void Render(DrawingContext context)
        {
            var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
            var radius = Math.Min(center.X, center.Y) - thickness / 2 - 2;
            if (radius <= 2) return;

            if (dashedEmpty || arcs.Count == 0)
            {
                var emptyPen = new Pen(palette.RingFullTrack, thickness, new DashStyle([3, 3], 0), PenLineCap.Flat);
                context.DrawEllipse(null, emptyPen, center, radius, radius);
                return;
            }

            // 1. Draw each segment's independent unfilled track
            if (arcs.Count == 1)
            {
                context.DrawEllipse(null, new Pen(palette.RingFullTrack, thickness), center, radius, radius);
            }
            else
            {
                foreach (var arc in arcs)
                {
                    var trackPen = new Pen(TrackBrush(arc, arcs.Count, palette), thickness, lineCap: PenLineCap.Flat);
                    DrawArc(context, center, radius, arc.Start, arc.Span, trackPen);
                }
            }

            // 2. Center the animated fill on the 12 or 6 o'clock axis.
            for (var i = 0; i < arcs.Count; i++)
            {
                var arc = arcs[i];
                var fill = i < currentFills.Length ? currentFills[i] : arc.Fill;
                if (fill <= 0.05) continue;
                var color=MiniWeeklyColor!=null && arc.Window.Status==QuotaStatus.Available
                    ? UiTheme.ResolveMetricBrush(arc.Window.DurationMinutes==10080?MiniWeeklyColor:accent,false)
                    : WindowBrush(arc.Window,threshold,accent,palette);
                var pen = new Pen(color, thickness, lineCap: PenLineCap.Flat);
                if (fill >= 359.95)
                    context.DrawEllipse(null, pen, center, radius, radius);
                else
                    DrawArc(context, center, radius, arc.FillStart(fill), fill, pen);
            }

            // 3. Mirror the dividers at 10 and 2 o'clock.
            if (arcs.Count == 2)
            {
                var divider = new Pen(palette.RingDivider, 2.5);
                foreach (var arc in arcs)
                {
                    var inner = At(center, arc.Start, radius - thickness / 2 - 1);
                    var outer = At(center, arc.Start, radius + thickness / 2 + 1);
                    context.DrawLine(divider, inner, outer);
                }
            }
        }

        static void DrawArc(DrawingContext context, Point center, double radius, double startDeg, double sweepDeg, IPen pen)
        {
            if (sweepDeg <= 0.05) return;
            if (sweepDeg >= 359.95)
            {
                context.DrawEllipse(null, pen, center, radius, radius);
                return;
            }
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(At(center, startDeg, radius), isFilled: false);
                ctx.ArcTo(At(center, startDeg + sweepDeg, radius), new Size(radius, radius), 0, sweepDeg > 180, SweepDirection.Clockwise);
                ctx.EndFigure(false);
            }
            context.DrawGeometry(null, pen, geometry);
        }

        static Point At(Point center, double degrees, double radius)
        {
            var radians = degrees * Math.PI / 180;
            return new Point(center.X + radius * Math.Cos(radians), center.Y + radius * Math.Sin(radians));
        }
    }
}
