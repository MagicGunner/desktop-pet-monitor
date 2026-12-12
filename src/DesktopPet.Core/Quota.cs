namespace DesktopPet.Core;

public enum QuotaStatus { Available, NotFetched, Failed, LoginRequired, Unsupported, Stale, Disabled }
public enum QuotaRingMode { Auto, SegmentedRing, FullRing }

public sealed record QuotaWindow(
    string ProviderId, string GroupId, string GroupName, string WindowId, string Label,
    int? DurationMinutes, double? RemainingPercent, DateTimeOffset? ResetAt,
    DateTimeOffset UpdatedAt, QuotaStatus Status)
{
    public bool HasValue => RemainingPercent is >= 0 and <= 100;

    public string Countdown(DateTimeOffset now) =>
        ResetAt is {} reset && reset > now ? (reset - now).ToString(@"d\.hh\:mm\:ss") : "—";

    public QuotaWindow At(DateTimeOffset now, TimeSpan maxAge) =>
        Status == QuotaStatus.Available && (now - UpdatedAt > maxAge || ResetAt <= now)
            ? this with { Status = QuotaStatus.Stale }
            : this;
}

public sealed record QuotaArc(QuotaWindow Window, double Start, double Span)
{
    public double Fill => Window.HasValue ? Span * Window.RemainingPercent!.Value / 100 : 0;
    // Use the instantaneous sweep during animation so both ends move together.
    public double FillStart(double sweep) => Start + (Span - sweep) / 2;
}

public static class QuotaRing
{
    public static IReadOnlyList<QuotaArc> Select(IReadOnlyList<QuotaWindow> windows, QuotaRingMode mode)
    {
        if (windows.Count == 0) return [];
        var shortWindow = windows.FirstOrDefault(w => w.DurationMinutes == 300 && w.HasValue && w.Status == QuotaStatus.Available);
        var week = windows.FirstOrDefault(w => w.DurationMinutes == 10080 && w.HasValue && w.Status == QuotaStatus.Available);
        if (mode != QuotaRingMode.FullRing && shortWindow is not null && week is not null)
            return [new(shortWindow, -150, 120), new(week, -30, 240)];
        var main = windows.FirstOrDefault(w => w.HasValue && w.Status == QuotaStatus.Available)
            ?? windows.FirstOrDefault(w => w.HasValue) ?? windows[0];
        return [new(main, -270, 360)];
    }
}

public static class QuotaCache
{
    public static IReadOnlyList<QuotaWindow> Merge(
        IReadOnlyList<QuotaWindow> previous, IReadOnlyList<QuotaWindow> incoming, QuotaStatus status)
    {
        if (status == QuotaStatus.Disabled) return [];
        var cached = previous.Where(w => w.HasValue)
            .ToDictionary(w => (w.GroupId, w.WindowId));
        var result = new List<QuotaWindow>();
        foreach (var window in incoming)
        {
            var key = (window.GroupId, window.WindowId);
            if (cached.Remove(key, out var old) && !window.HasValue)
                result.Add(old with { Status = QuotaStatus.Stale });
            else
                result.Add(window);
        }
        var returnedGroups = incoming.Select(w => w.GroupId).ToHashSet();
        result.AddRange(cached.Values.Where(w => status != QuotaStatus.Available || returnedGroups.Contains(w.GroupId))
            .Select(w => w with { Status = QuotaStatus.Stale }));
        return result;
    }
}
