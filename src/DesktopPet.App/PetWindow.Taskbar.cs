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
    readonly TaskbarMeters meters;
    readonly Border meterBadge = new() { IsVisible=false, CornerRadius=new(6),
        Background=new SolidColorBrush(Color.Parse("#F2182539")), Margin=new(1) };
    bool refreshingTaskbar;
    async void RefreshFromTaskbar()
    {
        if(!OnTaskbar||closed||refreshingTaskbar)return;
        refreshingTaskbar=true;
        try{await vm.RefreshTaskbar();}
        catch(Exception e){vm.Store.Log("Taskbar refresh: "+e.GetType().Name);}
        finally{refreshingTaskbar=false;}
    }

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
                vm.Updated+=UpdateTaskbarMeters;
            }
            var action=PetDock.TaskbarAction(manifest,vm.Settings.TaskbarAction);
            player.Select(action);
            lastTick=animationClock.Elapsed;
            PlaceOnTaskbar();
            DrawFrame();
        }
        else if(desktopOrigin is {} origin)
        {
            DetachTaskbar();
            desktopOrigin=null;
            meterBadge.IsVisible=false;
            ToolTip.SetTip(pet,null);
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
        vm.Updated-=UpdateTaskbarMeters;
    }

    void UpdateTaskbarMeters()
    {
        if(OnTaskbar && meters.Update())PlaceOnTaskbar(false);
    }

    void PlaceOnTaskbar(bool configure=true)
    {
        if(desktopOrigin is not {} origin)return;
        var s=vm.Settings;
        var chosen=s.TaskbarScreen switch
        {
            ""=>null,"@primary"=>Screens.Primary,
            _=>Screens.All.FirstOrDefault(screen=>screen.DisplayName==s.TaskbarScreen)
        };
        var screen=chosen??Screens.ScreenFromPoint(origin)??Screens.Primary;
        if(screen is null)return;
        var scale=screen.Scaling;
        var strip=TaskbarStrip(screen.Bounds,screen.WorkingArea,scale);
        var horizontal=strip.Width>=strip.Height;
        var thickness=horizontal?strip.Height:strip.Width;
        var side=Math.Min(72,thickness/scale);
        if(configure)meters.Configure(!horizontal);
        meterBadge.IsVisible=!meters.Empty;
        ToolTip.SetTip(pet,s.Language=="en"?"Click to refresh traffic and AI quotas":"左键刷新流量和 AI 额度 · 右键设置");
        DockPanel.SetDock(meterBadge,horizontal?Dock.Right:Dock.Bottom);
        meterBadge.Padding=horizontal?new Thickness(7,1):new Thickness(1,6);
        meters.Measure(Size.Infinity);
        var extent=horizontal?meters.DesiredSize.Width:meters.DesiredSize.Height;
        var cross=horizontal?meters.DesiredSize.Height:meters.DesiredSize.Width;
        var fit=Math.Min(1,(side-4)/Math.Max(1,cross));
        var length=meters.Empty?0:Math.Clamp(Math.Ceiling(extent*fit)+16,0,Math.Max(0,Math.Max(strip.Width,strip.Height)/scale-side));
        meterBadge.Width=horizontal?Math.Max(0,length-2):double.NaN;
        meterBadge.Height=horizontal?double.NaN:Math.Max(0,length-2);
        Width=side+(horizontal?length:0);
        Height=side+(!horizontal?length:0);
        var w=(int)Math.Round(Width*scale);
        var h=(int)Math.Round(Height*scale);
        var along=TaskbarLayout.Position(s.TaskbarAnchor,s.TaskbarPositionPercent)/100d;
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
