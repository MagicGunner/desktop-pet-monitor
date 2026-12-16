using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Core;

namespace DesktopPet.App;

public sealed partial class PetWindow
{
    PixelPoint? desktopOrigin;
    public bool OnTaskbar => desktopOrigin.HasValue;
    internal event Action? TaskbarActionsChanged;
    public string[] TaskbarActions => manifest.Actions.Where(a=>a.Value.Frames.Count>0).Select(a=>a.Key).ToArray();
    readonly TextBlock speedLabel = new() { FontSize=11, Foreground=Brushes.White,
        VerticalAlignment=VerticalAlignment.Center, HorizontalAlignment=HorizontalAlignment.Center };
    readonly Border speedBadge = new() { IsVisible=false, CornerRadius=new(5),
        Background=new SolidColorBrush(Color.Parse("#E61B283D")), Margin=new(1), Padding=new(3,0) };

    void ToggleTaskbar()
    {
        Show();
        vm.Settings.TaskbarMode=!vm.Settings.TaskbarMode;
        Apply();
        vm.Save();
    }

    void SyncTaskbar()
    {
        if(vm.Settings.TaskbarMode && OperatingSystem.IsWindows() && manifest.Actions.Count>0)
        {
            if(IsDocked)WakePet();
            if(!OnTaskbar)
            {
                savePosition.Stop();
                moveRequested=false;
                desktopOrigin=Position;
                vm.Settings.X=Position.X;
                vm.Settings.Y=Position.Y;
                Screens.Changed+=ScreenLayoutChanged;
                vm.Updated+=UpdateTaskbarSpeed;
            }
            var action=PetDock.TaskbarAction(manifest,vm.Settings.TaskbarAction);
            player.Select(action);
            lastTick=animationClock.Elapsed;
            PlaceOnTaskbar();
            UpdateTaskbarSpeed();
            DrawFrame();
        }
        else if(desktopOrigin is {} origin)
        {
            DetachTaskbar();
            desktopOrigin=null;
            speedBadge.IsVisible=false;
            lastInteraction=DateTimeOffset.Now;
            movingUntil=default;
            SizePet();
            Position=origin;
            player.Select(EffectiveAction());
            DrawFrame();
        }
    }

    void DetachTaskbar()
    {
        Screens.Changed-=ScreenLayoutChanged;
        vm.Updated-=UpdateTaskbarSpeed;
    }

    void UpdateTaskbarSpeed()
    {
        if(!OnTaskbar)return;
        var value=vm.SpeedSummary("\n");
        if(speedLabel.Text!=value)speedLabel.Text=value;
    }

    void PlaceOnTaskbar()
    {
        if(desktopOrigin is not {} origin)return;
        var screen=Screens.ScreenFromPoint(origin)??Screens.Primary;
        if(screen is null)return;
        var scale=screen.Scaling;
        var strip=TaskbarStrip(screen.Bounds,screen.WorkingArea,scale);
        var horizontal=strip.Width>=strip.Height;
        var thickness=horizontal?strip.Height:strip.Width;
        var side=Math.Min(72,thickness/scale);
        var showSpeed=vm.Settings.ShowDownloadSpeed||vm.Settings.ShowUploadSpeed;
        speedBadge.IsVisible=showSpeed;
        DockPanel.SetDock(speedBadge,horizontal?Dock.Right:Dock.Bottom);
        speedBadge.Width=horizontal?96:double.NaN;
        speedBadge.Height=horizontal?double.NaN:80;
        speedLabel.FontSize=horizontal?Math.Min(11,side/3.1):10;
        speedLabel.TextWrapping=TextWrapping.Wrap;
        Width=side+(horizontal&&showSpeed?98:0);
        Height=side+(!horizontal&&showSpeed?82:0);
        var w=(int)Math.Round(Width*scale);
        var h=(int)Math.Round(Height*scale);
        var along=vm.Settings.TaskbarPositionPercent/100d;
        Position=new PixelPoint(strip.X+(int)Math.Round(Math.Max(0,strip.Width-w)*(horizontal ? along : .5)),
            strip.Y+(int)Math.Round(Math.Max(0,strip.Height-h)*(horizontal ? .5 : along)));
        dashboard.Reposition(this);
    }

    // Use the shell's real rectangle, including secondary taskbars. Never reparent into Explorer.
    internal static PixelRect TaskbarStrip(PixelRect bounds,PixelRect work,double scale)
    {
        if(OperatingSystem.IsWindows())
        {
            foreach(var cls in new[]{"Shell_TrayWnd","Shell_SecondaryTrayWnd"})
            {
                nint hwnd=0;
                while((hwnd=FindWindowEx(0,hwnd,cls,null))!=0)
                {
                    if(!GetWindowRect(hwnd,out var r))continue;
                    var left=Math.Max(bounds.X,r.Left);
                    var top=Math.Max(bounds.Y,r.Top);
                    var width=Math.Min(bounds.Right,r.Right)-left;
                    var height=Math.Min(bounds.Bottom,r.Bottom)-top;
                    if(Math.Min(width,height)>=24*scale && (width>=bounds.Width*.8||height>=bounds.Height*.8))
                        return new(left,top,width,height);
                }
            }
        }
        // Auto-hide or no shell on this display. Keep the pet reachable.
        var heightPx=Math.Min(work.Height,(int)Math.Round(44*scale));
        return new(work.X,work.Bottom-heightPx,work.Width,heightPx);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern nint FindWindowEx(nint parent,nint after,string className,string? title);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(nint hwnd,out NativeRect rect);
}
