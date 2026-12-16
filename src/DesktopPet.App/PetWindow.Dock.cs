using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;
using DesktopPet.Core;

namespace DesktopPet.App;

public sealed partial class PetWindow
{
    readonly RotateTransform edgeRotation = new();
    readonly DispatcherTimer wakeDelay = new() { Interval = TimeSpan.FromMilliseconds(350) };
    PixelPoint? home;
    public bool IsDocked => home.HasValue;

    void SizePet()
    {
        var s = vm.Settings;
        var scale = .75 * s.Scale * Math.Min(1, 300 / Math.Max(manifest.Width, manifest.Height));
        if (IsDocked) scale *= s.DockSizePercent / 100d;
        Width = manifest.Width * scale;
        Height = manifest.Height * scale;
    }

    void DockPet()
    {
        if (OnTaskbar || IsDocked || !HasLoadedPet || closed) return;
        savePosition.Stop();
        moveRequested = false;
        home = Position;
        // The edge is temporary. Even a save on exit must store the ordinary location.
        vm.Settings.X = Position.X;
        vm.Settings.Y = Position.Y;
        pointerOnPet = pointerOnDashboard = false;
        hideDashboard.Stop();
        dashboard.Hide();
        player.Select(PetDock.Action(manifest));
        lastTick = animationClock.Elapsed;
        SizePet();
        PlatformWindow.SetClickThrough(this, false);
        PlaceAtEdge();
        Screens.Changed += ScreenLayoutChanged;
        DrawFrame();
    }

    void ScreenLayoutChanged(object? sender, EventArgs args)
    {
        if(OnTaskbar)PlaceOnTaskbar();else PlaceAtEdge();
    }

    void PlaceAtEdge()
    {
        if (home is not { } origin) return;
        var screen = Screens.ScreenFromPoint(origin) ?? Screens.Primary;
        if (screen is null) return;
        var area = screen.WorkingArea;
        var s = vm.Settings;
        var (x,y) = PetDock.Position(s.DockEdge,s.DockPositionPercent,
            area.X,area.Y,area.Width,area.Height,
            (int)Math.Ceiling(Width * screen.Scaling),(int)Math.Ceiling(Height * screen.Scaling));
        // A dedicated square sprite rests on its lower edge. Keep fallback pets upright.
        edgeRotation.Angle = player.Action == "Hidden" && Width == Height
            ? s.DockEdge switch { DockEdge.Left => 90, DockEdge.Right => -90, DockEdge.Top or DockEdge.TopLeft or DockEdge.TopRight => 180, _ => 0 }
            : 0;
        Position = new PixelPoint(x,y);
    }

    void WakePet()
    {
        lastInteraction = DateTimeOffset.Now;
        if (home is not { } origin) return;
        Screens.Changed -= ScreenLayoutChanged;
        wakeDelay.Stop();
        pointerOnPet = false;
        edgeRotation.Angle = 0;
        home = null;
        SizePet();
        Position = origin;
        ClampPosition();
        PlatformWindow.SetClickThrough(this,vm.Settings.ClickThrough && !HoverEnabled);
        player.Select(EffectiveAction());
        lastTick = animationClock.Elapsed;
        DrawFrame();
        ShowDashboard();
        dashboard.Reposition(this);
    }
}
