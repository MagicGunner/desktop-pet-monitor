using DesktopPet.App;
using DesktopPet.Core;
using Xunit;

namespace DesktopPet.Tests;

public sealed class UiTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FormatCountdownHandlesDaysHoursMinutesSecondsAndExpired()
    {
        Assert.Equal("3d 12h 05m", UiTheme.FormatCountdown(Now.AddDays(3).AddHours(12).AddMinutes(5), Now));
        Assert.Equal("4h 23m 10s", UiTheme.FormatCountdown(Now.AddHours(4).AddMinutes(23).AddSeconds(10), Now));
        Assert.Equal("12m 05s", UiTheme.FormatCountdown(Now.AddMinutes(12).AddSeconds(5), Now));
        Assert.Equal("45s", UiTheme.FormatCountdown(Now.AddSeconds(45), Now));
        Assert.Equal("—", UiTheme.FormatCountdown(Now, Now));
        Assert.Equal("—", UiTheme.FormatCountdown(Now.AddSeconds(-5), Now));
        Assert.Equal("—", UiTheme.FormatCountdown((DateTimeOffset?)null, Now));
    }

    [Fact]
    public void ResolveMetricBrushHandlesThemeContrastAndInvalidHexFallback()
    {
        var darkDefault = UiTheme.ResolveMetricBrush("#7BD3CF", light: false);
        var lightDefault = UiTheme.ResolveMetricBrush("#7BD3CF", light: true);
        Assert.NotEqual(darkDefault, lightDefault);

        var fallbackDark = UiTheme.ResolveMetricBrush("not-a-color", light: false);
        var fallbackLight = UiTheme.ResolveMetricBrush("not-a-color", light: true);
        Assert.Equal(UiPalette.Dark.TextPrimary, fallbackDark);
        Assert.Equal(UiPalette.Light.TextPrimary, fallbackLight);
    }

    [Fact]
    public void ResolveProviderStatusCoversDisabledStaleFailureAndConnected()
    {
        var fresh = new QuotaWindow("codex", "codex", "Codex", "5h", "5h", 300, 60, Now.AddHours(2), Now, QuotaStatus.Available);
        var stale = fresh with { Status = QuotaStatus.Stale };
        var okSnapshot = new AiUsageSnapshot("codex", Now, "OK", new Dictionary<string, MetricValue>())
        {
            QueryStatus = QuotaStatus.Available,
            Windows = [fresh],
        };
        var failedSnapshot = new AiUsageSnapshot("codex", Now, "CLI missing", new Dictionary<string, MetricValue>())
        {
            QueryStatus = QuotaStatus.Failed,
        };

        Assert.Equal(QuotaStatus.Disabled, QuotaGaugeView.ResolveProviderStatus(false, okSnapshot, [fresh]));
        Assert.Equal(QuotaStatus.NotFetched, QuotaGaugeView.ResolveProviderStatus(true, null, []));
        Assert.Equal(QuotaStatus.Available, QuotaGaugeView.ResolveProviderStatus(true, okSnapshot, [fresh]));
        Assert.Equal(QuotaStatus.Stale, QuotaGaugeView.ResolveProviderStatus(true, okSnapshot, [stale]));
        Assert.Equal(QuotaStatus.Failed, QuotaGaugeView.ResolveProviderStatus(true, failedSnapshot, []));
    }

    [Fact]
    public void StatusPresentationSupportsBilingualEnglishAndDistinctColors()
    {
        Assert.Contains("已连接", QuotaGaugeView.StatusText(QuotaStatus.Available, english: false));
        Assert.Equal("Connected", QuotaGaugeView.StatusText(QuotaStatus.Available, english: true));
        Assert.Contains("获取失败", QuotaGaugeView.StatusText(QuotaStatus.Failed, english: false));
        Assert.Equal("Unavailable", QuotaGaugeView.StatusText(QuotaStatus.Failed, english: true));

        foreach (var palette in new[] { UiPalette.Dark, UiPalette.Light })
        {
            var querying = QuotaGaugeView.StatusColors(QuotaStatus.NotFetched, querying: true, palette);
            var ok = QuotaGaugeView.StatusColors(QuotaStatus.Available, querying: false, palette);
            var stale = QuotaGaugeView.StatusColors(QuotaStatus.Stale, querying: false, palette);
            var failed = QuotaGaugeView.StatusColors(QuotaStatus.Failed, querying: false, palette);
            Assert.Equal(palette.AccentBright, querying.Foreground);
            Assert.Equal(palette.Success, ok.Foreground);
            Assert.Equal(palette.Warning, stale.Foreground);
            Assert.Equal(palette.Danger, failed.Foreground);
        }
    }
}
