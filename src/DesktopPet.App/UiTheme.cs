using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>Shared immutable color palette for dark and light themes.</summary>
public sealed class UiPalette
{
    public static readonly UiPalette Dark = new(
        isLight: false,
        windowBg: "#0B111B",
        surfaceBg: "#131C2B",
        surfaceBorder: "#223047",
        elevatedBg: "#1A2538",
        elevatedBorder: "#2A3B54",
        panelBg: "#F5121B29",
        panelBorder: "#30425E",
        accent: "#0EA5E9",
        accentBright: "#38BDF8",
        accentSoftBg: "#173248",
        accentBorder: "#296992",
        textPrimary: "#F1F5F9",
        textMuted: "#94A3B8",
        textSubtle: "#64748B",
        success: "#34D399",
        successSoftBg: "#12322A",
        warning: "#F59E0B",
        warningSoftBg: "#362712",
        danger: "#F87171",
        dangerSoftBg: "#381B22",
        ring5h: "#2DD4BF",
        ring5hTrack: "#1B3B40",
        ringWeekly: "#818CF8",
        ringWeeklyTrack: "#252B4D",
        ringFullTrack: "#263449",
        ringMuted: "#64748B",
        ringDivider: "#131C2B",
        checkerA: "#162030",
        checkerB: "#1E2B40");

    public static readonly UiPalette Light = new(
        isLight: true,
        windowBg: "#F1F5F9",
        surfaceBg: "#FFFFFF",
        surfaceBorder: "#DCE4EF",
        elevatedBg: "#F8FAFC",
        elevatedBorder: "#E2E8F0",
        panelBg: "#F7F8FAFC",
        panelBorder: "#CBD5E1",
        accent: "#0284C7",
        accentBright: "#0369A1",
        accentSoftBg: "#E0F2FE",
        accentBorder: "#7DD3FC",
        textPrimary: "#0F172A",
        textMuted: "#475569",
        textSubtle: "#64748B",
        success: "#059669",
        successSoftBg: "#DCFCE7",
        warning: "#D97706",
        warningSoftBg: "#FEF3C7",
        danger: "#DC2626",
        dangerSoftBg: "#FEE2E2",
        ring5h: "#0D9488",
        ring5hTrack: "#CBECE8",
        ringWeekly: "#4F46E5",
        ringWeeklyTrack: "#DDE0FA",
        ringFullTrack: "#D8E1EC",
        ringMuted: "#64748B",
        ringDivider: "#FFFFFF",
        checkerA: "#EDF2F7",
        checkerB: "#E2E8F0");

    public static UiPalette For(bool light) => light ? Light : Dark;

    public bool IsLight { get; }
    public IBrush WindowBg { get; }
    public IBrush SurfaceBg { get; }
    public IBrush SurfaceBorder { get; }
    public IBrush ElevatedBg { get; }
    public IBrush ElevatedBorder { get; }
    public IBrush PanelBg { get; }
    public IBrush PanelBorder { get; }
    public IBrush Accent { get; }
    public IBrush AccentBright { get; }
    public IBrush AccentSoftBg { get; }
    public IBrush AccentBorder { get; }
    public IBrush TextPrimary { get; }
    public IBrush TextMuted { get; }
    public IBrush TextSubtle { get; }
    public IBrush Success { get; }
    public IBrush SuccessSoftBg { get; }
    public IBrush Warning { get; }
    public IBrush WarningSoftBg { get; }
    public IBrush Danger { get; }
    public IBrush DangerSoftBg { get; }
    public IBrush Ring5h { get; }
    public IBrush Ring5hTrack { get; }
    public IBrush RingWeekly { get; }
    public IBrush RingWeeklyTrack { get; }
    public IBrush RingFullTrack { get; }
    public IBrush RingMuted { get; }
    public IBrush RingDivider { get; }
    public IBrush CheckerA { get; }
    public IBrush CheckerB { get; }

    UiPalette(
        bool isLight,
        string windowBg, string surfaceBg, string surfaceBorder,
        string elevatedBg, string elevatedBorder, string panelBg, string panelBorder,
        string accent, string accentBright, string accentSoftBg, string accentBorder,
        string textPrimary, string textMuted, string textSubtle,
        string success, string successSoftBg, string warning, string warningSoftBg,
        string danger, string dangerSoftBg,
        string ring5h, string ring5hTrack, string ringWeekly, string ringWeeklyTrack,
        string ringFullTrack, string ringMuted, string ringDivider,
        string checkerA, string checkerB)
    {
        IsLight = isLight;
        WindowBg = Solid(windowBg);
        SurfaceBg = Solid(surfaceBg);
        SurfaceBorder = Solid(surfaceBorder);
        ElevatedBg = Solid(elevatedBg);
        ElevatedBorder = Solid(elevatedBorder);
        PanelBg = Solid(panelBg);
        PanelBorder = Solid(panelBorder);
        Accent = Solid(accent);
        AccentBright = Solid(accentBright);
        AccentSoftBg = Solid(accentSoftBg);
        AccentBorder = Solid(accentBorder);
        TextPrimary = Solid(textPrimary);
        TextMuted = Solid(textMuted);
        TextSubtle = Solid(textSubtle);
        Success = Solid(success);
        SuccessSoftBg = Solid(successSoftBg);
        Warning = Solid(warning);
        WarningSoftBg = Solid(warningSoftBg);
        Danger = Solid(danger);
        DangerSoftBg = Solid(dangerSoftBg);
        Ring5h = Solid(ring5h);
        Ring5hTrack = Solid(ring5hTrack);
        RingWeekly = Solid(ringWeekly);
        RingWeeklyTrack = Solid(ringWeeklyTrack);
        RingFullTrack = Solid(ringFullTrack);
        RingMuted = Solid(ringMuted);
        RingDivider = Solid(ringDivider);
        CheckerA = Solid(checkerA);
        CheckerB = Solid(checkerB);
    }

    static ImmutableSolidColorBrush Solid(string hex) => new(Color.Parse(hex));
}

/// <summary>Global Avalonia style registration and reusable UI helpers.</summary>
public static class UiTheme
{
    static readonly Dictionary<string, IBrush> BrushCache = new(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] ColorSwatches =
    [
        "#38BDF8", // Sky Cyan
        "#2DD4BF", // Teal
        "#818CF8", // Indigo
        "#34D399", // Emerald
        "#F59E0B", // Amber
        "#FB7185", // Rose
    ];

    public static void Register(Application app)
    {
        var resources = new ResourceDictionary();
        var dark = new ResourceDictionary
        {
            ["UiControlBg"] = SolidBrush("#1A2538"),
            ["UiControlBgHover"] = SolidBrush("#23324B"),
            ["UiControlBgPressed"] = SolidBrush("#152031"),
            ["UiControlBorder"] = SolidBrush("#2C3E58"),
            ["UiControlBorderHover"] = SolidBrush("#3B5578"),
            ["UiControlFg"] = SolidBrush("#F1F5F9"),
            ["UiPrimaryBg"] = SolidBrush("#0EA5E9"),
            ["UiPrimaryBgHover"] = SolidBrush("#38BDF8"),
            ["UiPrimaryBgPressed"] = SolidBrush("#0284C7"),
            ["UiPrimaryFg"] = SolidBrush("#FFFFFF"),
            ["UiDangerBg"] = SolidBrush("#381B22"),
            ["UiDangerBgHover"] = SolidBrush("#4E222C"),
            ["UiDangerBorder"] = SolidBrush("#7F2B38"),
            ["UiDangerFg"] = SolidBrush("#FCA5A5"),
            ["UiInputBg"] = SolidBrush("#0F1724"),
            ["UiListBg"] = SolidBrush("#0F1724"),
            ["UiAccentSoftBg"] = SolidBrush("#173248"),
            ["UiAccentBorder"] = SolidBrush("#38BDF8"),
            ["UiAccentFg"] = SolidBrush("#38BDF8"),
        };
        var light = new ResourceDictionary
        {
            ["UiControlBg"] = SolidBrush("#F1F5F9"),
            ["UiControlBgHover"] = SolidBrush("#E2E8F0"),
            ["UiControlBgPressed"] = SolidBrush("#CBD5E1"),
            ["UiControlBorder"] = SolidBrush("#CBD5E1"),
            ["UiControlBorderHover"] = SolidBrush("#94A3B8"),
            ["UiControlFg"] = SolidBrush("#0F172A"),
            ["UiPrimaryBg"] = SolidBrush("#0284C7"),
            ["UiPrimaryBgHover"] = SolidBrush("#0369A1"),
            ["UiPrimaryBgPressed"] = SolidBrush("#075985"),
            ["UiPrimaryFg"] = SolidBrush("#FFFFFF"),
            ["UiDangerBg"] = SolidBrush("#FEE2E2"),
            ["UiDangerBgHover"] = SolidBrush("#FECACA"),
            ["UiDangerBorder"] = SolidBrush("#FCA5A5"),
            ["UiDangerFg"] = SolidBrush("#B91C1C"),
            ["UiInputBg"] = SolidBrush("#FFFFFF"),
            ["UiListBg"] = SolidBrush("#F8FAFC"),
            ["UiAccentSoftBg"] = SolidBrush("#E0F2FE"),
            ["UiAccentBorder"] = SolidBrush("#0284C7"),
            ["UiAccentFg"] = SolidBrush("#0369A1"),
        };
        resources.ThemeDictionaries[ThemeVariant.Dark] = dark;
        resources.ThemeDictionaries[ThemeVariant.Light] = light;
        app.Resources.MergedDictionaries.Add(resources);

        // Base button refinement
        app.Styles.Add(MakeStyle(x => x.OfType<Button>(),
            (TemplatedControl.CornerRadiusProperty, new CornerRadius(8)),
            (TemplatedControl.BorderThicknessProperty, new Thickness(1)),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiControlBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiControlBorder")),
            (TemplatedControl.ForegroundProperty, DynamicBrush("UiControlFg")),
            (InputElementCursorProperty, new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand))));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class(":pointerover").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>(),
            (Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, DynamicBrush("UiControlBgHover")),
            (Avalonia.Controls.Presenters.ContentPresenter.BorderBrushProperty, DynamicBrush("UiControlBorderHover"))));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class(":pressed").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>(),
            (Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, DynamicBrush("UiControlBgPressed"))));

        // Primary CTA button
        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("primary"),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiPrimaryBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiPrimaryBg")),
            (TemplatedControl.ForegroundProperty, DynamicBrush("UiPrimaryFg")),
            (TemplatedControl.FontWeightProperty, FontWeight.SemiBold)));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("primary").Class(":pointerover").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>(),
            (Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, DynamicBrush("UiPrimaryBgHover")),
            (Avalonia.Controls.Presenters.ContentPresenter.BorderBrushProperty, DynamicBrush("UiPrimaryBgHover")),
            (Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, DynamicBrush("UiPrimaryFg"))));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("primary").Class(":pressed").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>(),
            (Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, DynamicBrush("UiPrimaryBgPressed")),
            (Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, DynamicBrush("UiPrimaryFg"))));

        // Danger button
        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("danger"),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiDangerBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiDangerBorder")),
            (TemplatedControl.ForegroundProperty, DynamicBrush("UiDangerFg"))));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("danger").Class(":pointerover").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>(),
            (Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, DynamicBrush("UiDangerBgHover")),
            (Avalonia.Controls.Presenters.ContentPresenter.BorderBrushProperty, DynamicBrush("UiDangerBorder")),
            (Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, DynamicBrush("UiDangerFg"))));

        // Active / accented toggle button (nav active, pinned icon button)
        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("accent-active"),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiAccentSoftBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiAccentBorder")),
            (TemplatedControl.ForegroundProperty, DynamicBrush("UiAccentFg")),
            (TemplatedControl.FontWeightProperty, FontWeight.SemiBold)));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("accent-active").Class(":pointerover").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>(),
            (Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, DynamicBrush("UiAccentSoftBg")),
            (Avalonia.Controls.Presenters.ContentPresenter.BorderBrushProperty, DynamicBrush("UiAccentBorder")),
            (Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, DynamicBrush("UiAccentFg"))));

        // Compact icon button (dashboard toolbar)
        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("icon-btn"),
            (TemplatedControl.CornerRadiusProperty, new CornerRadius(7)),
            (TemplatedControl.PaddingProperty, new Thickness(0)),
            (Layoutable.WidthProperty, 28d),
            (Layoutable.HeightProperty, 28d),
            (ContentControl.HorizontalContentAlignmentProperty, HorizontalAlignment.Center),
            (ContentControl.VerticalContentAlignmentProperty, VerticalAlignment.Center)));

        // Subtle navigation tab
        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("nav-tab"),
            (TemplatedControl.CornerRadiusProperty, new CornerRadius(8)),
            (TemplatedControl.BorderThicknessProperty, new Thickness(1)),
            (TemplatedControl.BorderBrushProperty, Brushes.Transparent),
            (TemplatedControl.BackgroundProperty, Brushes.Transparent),
            (TemplatedControl.PaddingProperty, new Thickness(13, 7))));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("nav-tab").Class(":pointerover").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>(),
            (Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, DynamicBrush("UiControlBgHover"))));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("nav-tab").Class("accent-active"),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiAccentSoftBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiAccentBorder")),
            (TemplatedControl.ForegroundProperty, DynamicBrush("UiAccentFg")),
            (TemplatedControl.FontWeightProperty, FontWeight.SemiBold)));

        app.Styles.Add(MakeStyle(x => x.OfType<Button>().Class("nav-tab").Class("accent-active").Class(":pointerover").Template().OfType<Avalonia.Controls.Presenters.ContentPresenter>(),
            (Avalonia.Controls.Presenters.ContentPresenter.BackgroundProperty, DynamicBrush("UiAccentSoftBg")),
            (Avalonia.Controls.Presenters.ContentPresenter.BorderBrushProperty, DynamicBrush("UiAccentBorder")),
            (Avalonia.Controls.Presenters.ContentPresenter.ForegroundProperty, DynamicBrush("UiAccentFg"))));

        // Input controls refinement
        app.Styles.Add(MakeStyle(x => x.OfType<TextBox>(),
            (TemplatedControl.CornerRadiusProperty, new CornerRadius(8)),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiInputBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiControlBorder")),
            (Layoutable.MinHeightProperty, 34d)));

        app.Styles.Add(MakeStyle(x => x.OfType<NumericUpDown>(),
            (TemplatedControl.CornerRadiusProperty, new CornerRadius(8)),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiInputBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiControlBorder")),
            (Layoutable.MinHeightProperty, 34d)));

        app.Styles.Add(MakeStyle(x => x.OfType<ComboBox>(),
            (TemplatedControl.CornerRadiusProperty, new CornerRadius(8)),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiInputBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiControlBorder")),
            (Layoutable.MinHeightProperty, 34d)));

        app.Styles.Add(MakeStyle(x => x.OfType<ListBox>(),
            (TemplatedControl.CornerRadiusProperty, new CornerRadius(8)),
            (TemplatedControl.BackgroundProperty, DynamicBrush("UiListBg")),
            (TemplatedControl.BorderBrushProperty, DynamicBrush("UiControlBorder")),
            (TemplatedControl.BorderThicknessProperty, new Thickness(1)),
            (TemplatedControl.PaddingProperty, new Thickness(4))));

        app.Styles.Add(MakeStyle(x => x.OfType<ProgressBar>(),
            (TemplatedControl.CornerRadiusProperty, new CornerRadius(3))));
    }

    static AvaloniaProperty InputElementCursorProperty => Avalonia.Input.InputElement.CursorProperty;

    static ImmutableSolidColorBrush SolidBrush(string hex) => new(Color.Parse(hex));

    static object DynamicBrush(string key) => new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(key);

    static Style MakeStyle(Func<Selector?, Selector> selector, params (AvaloniaProperty Property, object? Value)[] setters)
    {
        var style = new Style(selector);
        foreach (var (property, value) in setters)
            style.Setters.Add(new Setter(property, value));
        return style;
    }

    public static IBrush ResolveMetricBrush(string color, bool light)
    {
        var effective = light && color.Equals("#7BD3CF", StringComparison.OrdinalIgnoreCase)
            ? "#0D9488"
            : light && color.Equals("#38BDF8", StringComparison.OrdinalIgnoreCase)
                ? "#0284C7"
                : color;
        lock (BrushCache)
        {
            if (BrushCache.TryGetValue(effective, out var cached)) return cached;
            try
            {
                var brush = new ImmutableSolidColorBrush(Color.Parse(effective));
                if (BrushCache.Count >= 128) BrushCache.Clear();
                BrushCache[effective] = brush;
                return brush;
            }
            catch (FormatException)
            {
                return UiPalette.For(light).TextPrimary;
            }
        }
    }

    public static string FormatCountdown(DateTimeOffset? resetAt, DateTimeOffset now)
    {
        if (resetAt is not { } target || target <= now) return "—";
        var remaining = target - now;
        if (remaining.TotalDays >= 1)
            return $"{(int)remaining.TotalDays}d {remaining.Hours:00}h {remaining.Minutes:00}m";
        if (remaining.TotalHours >= 1)
            return $"{remaining.Hours}h {remaining.Minutes:00}m {remaining.Seconds:00}s";
        if (remaining.TotalMinutes >= 1)
            return $"{remaining.Minutes}m {remaining.Seconds:00}s";
        return $"{remaining.Seconds}s";
    }

    public static string FormatCountdown(QuotaWindow window, DateTimeOffset now) =>
        FormatCountdown(window.ResetAt, now);

    public static Border Badge(string text, IBrush foreground, IBrush background, double fontSize = 11)
    {
        return new Border
        {
            Background = background,
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(8, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                FontWeight = FontWeight.Medium,
                Foreground = foreground,
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
            },
        };
    }

    public static IBrush CheckerboardBrush(bool light)
    {
        var palette = UiPalette.For(light);
        var drawing = new DrawingGroup();
        drawing.Children.Add(new GeometryDrawing { Brush = palette.CheckerA, Geometry = new RectangleGeometry(new Rect(0, 0, 16, 16)) });
        drawing.Children.Add(new GeometryDrawing { Brush = palette.CheckerB, Geometry = new RectangleGeometry(new Rect(0, 0, 8, 8)) });
        drawing.Children.Add(new GeometryDrawing { Brush = palette.CheckerB, Geometry = new RectangleGeometry(new Rect(8, 8, 8, 8)) });
        return new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            SourceRect = new RelativeRect(0, 0, 16, 16, RelativeUnit.Absolute),
            DestinationRect = new RelativeRect(0, 0, 16, 16, RelativeUnit.Absolute),
        };
    }
}
