namespace DesktopPet.Core;

public static class QuotaWidgets
{
    public static bool IsUsage(string metric) =>
        (metric.StartsWith("codex.", StringComparison.Ordinal) ||
         metric.StartsWith("antigravity.", StringComparison.Ordinal)) &&
        metric is not ("codex.status" or "antigravity.status");

    public static void Upgrade(WidgetConfig widget)
    {
        if (IsUsage(widget.Metric) && widget.Kind is WidgetKind.Value or WidgetKind.Percent or WidgetKind.Progress)
            widget.Kind = WidgetKind.QuotaRing;
    }

    public static string Title(WidgetConfig widget) =>
        widget.Kind == WidgetKind.QuotaRing && widget.Name == widget.Metric
            ? widget.Metric.StartsWith("codex.", StringComparison.Ordinal) ? "Codex" : "Antigravity"
            : widget.Name;

    // Legacy metrics name one window. Its sibling belongs on the same gauge even
    // before the first provider response, or if only one of the windows exists.
    public static string Family(string metric)
    {
        if (metric.StartsWith("codex.", StringComparison.Ordinal))
        {
            if (metric.EndsWith(".primary", StringComparison.Ordinal) ||
                metric.EndsWith(".secondary", StringComparison.Ordinal))
                return metric[..metric.LastIndexOf('.')];
        }
        else if (metric.StartsWith("antigravity.", StringComparison.Ordinal))
        {
            if (metric.EndsWith("-5h", StringComparison.Ordinal) ||
                metric.EndsWith("-weekly", StringComparison.Ordinal))
                return metric[..metric.LastIndexOf('-')];
        }
        return metric;
    }

    // Project the saved list, preserving IDs, visibility, ordering and editable
    // duplicates. A provider-wide card already contains all of its model groups.
    public static IEnumerable<WidgetConfig> Visible(IEnumerable<WidgetConfig> widgets)
    {
        var active = widgets.Where(w => w.Enabled).ToArray();
        var all = active.Where(w => w.Kind == WidgetKind.QuotaRing && w.QuotaGroupId == null &&
                w.Metric.EndsWith(".quota", StringComparison.Ordinal))
            .Select(w => w.Metric.Split('.')[0]).ToHashSet();
        var shown = new HashSet<(string Provider, string? Group, string? Alias)>();
        foreach (var w in active)
        {
            if (w.Kind == WidgetKind.QuotaRing && IsUsage(w.Metric))
            {
                var provider = w.Metric.Split('.')[0];
                var alias = w.QuotaGroupId == null && w.Metric != provider + ".quota" ? Family(w.Metric) : null;
                if (all.Contains(provider) && (w.QuotaGroupId != null || alias != null)) continue;
                if (!shown.Add((provider, w.QuotaGroupId, alias))) continue;
            }
            yield return w;
        }
    }
}
