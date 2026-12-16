namespace DesktopPet.Core;

public enum DockEdge { Bottom, Left, Right, Top, TopLeft, TopRight, BottomLeft, BottomRight }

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
            DockEdge.Left or DockEdge.TopLeft or DockEdge.BottomLeft => 0,
            DockEdge.Right or DockEdge.TopRight or DockEdge.BottomRight => dx,
            _ => (int)Math.Round(dx * fraction)
        }), y + (edge switch
        {
            DockEdge.Top or DockEdge.TopLeft or DockEdge.TopRight => 0,
            DockEdge.Bottom or DockEdge.BottomLeft or DockEdge.BottomRight => dy,
            _ => (int)Math.Round(dy * fraction)
        }));
    }

    public static string TaskbarAction(PetManifest pet,string preferred)
    {
        foreach(var name in new[]{preferred,"Idle",pet.DefaultState})
            if(pet.Actions.GetValueOrDefault(name)?.Frames.Count>0)return name;
        return Action(pet);
    }

    public static string Action(PetManifest pet)
    {
        foreach (var name in new[] { "Hidden", "Sleep", "Idle" })
            if (pet.Actions.GetValueOrDefault(name)?.Frames.Count > 0) return name;
        return pet.DefaultState;
    }
}
