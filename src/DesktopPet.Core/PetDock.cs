namespace DesktopPet.Core;

public enum DockEdge { Bottom, Left, Right, Top }

public static class PetDock
{
    // Stay inside the working area, including on monitors with a negative origin.
    public static (int X, int Y) Position(DockEdge edge, int percent, int x, int y,
        int width, int height, int petWidth, int petHeight)
    {
        var dx = Math.Max(0, width - petWidth);
        var dy = Math.Max(0, height - petHeight);
        var fraction = Math.Clamp(percent, 0, 100) / 100d;
        return (x + (edge switch
        {
            DockEdge.Left => 0, DockEdge.Right => dx, _ => (int)Math.Round(dx * fraction)
        }), y + (edge switch
        {
            DockEdge.Top => 0, DockEdge.Bottom => dy, _ => (int)Math.Round(dy * fraction)
        }));
    }

    public static string Action(PetManifest pet)
    {
        foreach (var name in new[] { "Hidden", "Sleep", "Idle" })
            if (pet.Actions.GetValueOrDefault(name)?.Frames.Count > 0) return name;
        return pet.DefaultState;
    }
}
