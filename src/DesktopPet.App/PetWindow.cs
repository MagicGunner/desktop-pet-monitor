using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.App;
public sealed class PetWindow : Window
{
    readonly MonitorViewModel vm;
    readonly Image pet=new(){Stretch=Stretch.Uniform};
    readonly DashboardWindow dashboard;
    readonly DispatcherTimer hideDashboard = new();
    bool pointerOnPet;
    bool pointerOnDashboard;
    bool opened;
    bool interactive => vm.Settings.PanelVisible && vm.Settings.PanelOnHover;

    readonly Dictionary<string,List<Bitmap>> frames=[];
    readonly DispatcherTimer timer=new();
    readonly DispatcherTimer savePosition=new(){Interval=TimeSpan.FromMilliseconds(600)};
    PetManifest manifest=new();
    readonly AnimationPlayer player=new();
    readonly System.Diagnostics.Stopwatch animationClock=System.Diagnostics.Stopwatch.StartNew();
    TimeSpan lastTick;
    DateTimeOffset lastInteraction=DateTimeOffset.Now, movingUntil;
    PetState continuousState=PetState.Idle;
    SettingsWindow? settings;
    int loadVersion;bool closed;

    public bool HasLoadedPet=>frames.Values.Any(f=>f.Count>0);
    public PetWindow(MonitorViewModel vm)
    {
        this.vm=vm;DataContext=vm;vm.Store.Log("Window constructor begin");
        Title="DesktopPet Monitor";WindowDecorations=WindowDecorations.None;Background=Brushes.Transparent;
        TransparencyLevelHint=[WindowTransparencyLevel.Transparent];CanResize=false;ShowInTaskbar=true;Width=480;Height=280;
        Content=pet;
        dashboard=new DashboardWindow(vm, OpenSettings, TogglePin);
        dashboard.PointerEntered+=(_,_)=>{pointerOnDashboard=true;hideDashboard.Stop();};
        dashboard.PointerExited+=(_,_)=>{pointerOnDashboard=false;ScheduleHide();};
        PointerEntered+=(_,_)=>{pointerOnPet=true;hideDashboard.Stop();ShowDashboard();};
        PointerExited+=(_,_)=>{pointerOnPet=false;ScheduleHide();};
        hideDashboard.Tick+=(_,_)=>{
            hideDashboard.Stop();
            if(!pointerOnPet&&!pointerOnDashboard&&interactive&&!vm.Settings.PanelPinned)
                dashboard.Hide();
        };
        PropertyChanged+=(_,e)=>{
            if(e.Property==IsVisibleProperty&&!IsVisible)
            {
                pointerOnPet=pointerOnDashboard=false;
                hideDashboard.Stop();
                dashboard.Hide();
                timer.Stop();
            }
            else if(e.Property==IsVisibleProperty&&opened)
            {
                lastTick=animationClock.Elapsed;
                timer.Start();
                ShowDashboard();
            }
        };
        ScalingChanged+=(_,_)=>dashboard.Reposition(this);

        pet.PointerPressed+=(_,e)=>{lastInteraction=DateTimeOffset.Now;if(e.GetCurrentPoint(pet).Properties.IsRightButtonPressed){OpenSettings();return;}SetState(PetState.Interaction);if(!vm.Settings.Locked&&e.GetCurrentPoint(pet).Properties.IsLeftButtonPressed)BeginMoveDrag(e);};
        pet.PointerMoved+=(_,_)=>lastInteraction=DateTimeOffset.Now;
        var context=new ContextMenu();context.Items.Add(new MenuItem{Header="设置 / Settings",Command=new CommunityToolkit.Mvvm.Input.RelayCommand(OpenSettings)});ContextMenu=context;
        PositionChanged+=(_,_)=>{lastInteraction=DateTimeOffset.Now;movingUntil=lastInteraction.AddMilliseconds(500);savePosition.Stop();savePosition.Start();dashboard.Reposition(this);};
        savePosition.Tick+=(_,_)=>{savePosition.Stop();ClampPosition();vm.Settings.X=Position.X;vm.Settings.Y=Position.Y;vm.Save();};
        timer.Tick+=(_,_)=>Animate();timer.Interval=TimeSpan.FromSeconds(1d/vm.Settings.Fps);
        vm.StateChanged+=(s,notify)=>{SetState(s);if(notify)Notify(s);};
        vm.PetEditor.ActivePetChanged+=ReloadPet;
        vm.Store.Log("Building tray");BuildTray();vm.Store.Log("Tray ready");Opened+=(_,_)=>{vm.Store.Log("Window opened");opened=true;Apply();Position=new(vm.Settings.X,vm.Settings.Y);ClampPosition();timer.Start();vm.Start();};
        Closed+=(_,_)=>{closed=true;hideDashboard.Stop();dashboard.Dispose();timer.Stop();savePosition.Stop();vm.Dispose();foreach(var b in frames.Values.SelectMany(x=>x).Distinct())b.Dispose();};
        Opened+=(_,_)=>ReloadPet();vm.Store.Log("Window constructor end");
    }
    public static Button Button(string text,Action action){var b=new Button{Content=text};b.Click+=(_,_)=>action();return b;}
    void BuildTray()
    {
        var menu=new NativeMenu();
        void Item(string name,Action action){var item=new NativeMenuItem(name);item.Click+=(_,_)=>action();menu.Add(item);}
        Item("设置 / Settings",OpenSettings);Item("显示 / Show",()=>{Show();vm.Settings.ClickThrough=false;Apply();});Item("隐藏 / Hide",Hide);
        Item("面板 / Panel",()=>{vm.Settings.PanelVisible=!vm.Settings.PanelVisible;Apply();vm.Save();});
        Item("退出 / Exit",()=>{vm.Save();(Application.Current!.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();});
        var icon=new TrayIcon{ToolTipText="DesktopPet Monitor",Menu=menu,Icon=new WindowIcon(Path.Combine(AppContext.BaseDirectory,"assets/pets/orbit/Idle/000.png"))};
        icon.Clicked+=(_,_)=>OpenSettings();TrayIcon.SetIcons(Application.Current!,[icon]);
    }
    public void OpenSettings(){if(settings is null){settings=new(vm,this);settings.Closed+=(_,_)=>{settings=null;Topmost=vm.Settings.Topmost;dashboard.Topmost=Topmost;ShowDashboard();};}Topmost=false;dashboard.Topmost=false;settings.Show();settings.Activate();}
    public void Apply()
    {
        SettingsStore.Normalize(vm.Settings);Topmost=vm.Settings.Topmost&&settings?.IsVisible!=true;Opacity=vm.Settings.Opacity;
        Application.Current!.RequestedThemeVariant=vm.Settings.LightTheme?Avalonia.Styling.ThemeVariant.Light:Avalonia.Styling.ThemeVariant.Dark;
        var canvasScale=Math.Min(1,300/Math.Max(manifest.Width,manifest.Height));
        Width=manifest.Width*canvasScale*vm.Settings.Scale;
        Height=manifest.Height*canvasScale*vm.Settings.Scale;
        timer.Interval=TimeSpan.FromSeconds(1d/vm.Settings.Fps);
        PlatformWindow.SetClickThrough(this,vm.Settings.ClickThrough&&!interactive);
        dashboard.Topmost=Topmost;
        dashboard.Configure();
        ClampPosition();
        if(!vm.Settings.PanelVisible)dashboard.Hide();
        else
        {
            ShowDashboard();
            ScheduleHide();
            dashboard.Reposition(this);
        }
    }

    void TogglePin()
    {
        vm.Settings.PanelPinned=!vm.Settings.PanelPinned;
        vm.Save();
        dashboard.UpdatePin();
        if(vm.Settings.PanelPinned)ShowDashboard();
        else ScheduleHide();
    }

    void ShowDashboard()
    {
        if(!opened||!IsVisible||!vm.Settings.PanelVisible||
           (interactive&&!pointerOnPet&&!pointerOnDashboard&&!vm.Settings.PanelPinned))return;
        hideDashboard.Stop();
        if(!dashboard.IsVisible)dashboard.Reveal(this);
    }

    void ScheduleHide()
    {
        if(!dashboard.IsVisible||!interactive||vm.Settings.PanelPinned||pointerOnPet||pointerOnDashboard)return;
        hideDashboard.Stop();
        hideDashboard.Interval=TimeSpan.FromMilliseconds(vm.Settings.PanelHideMilliseconds);
        hideDashboard.Start();
    }

    public async void ReloadPet()
    {
        var version=++loadVersion;
        var path=string.IsNullOrWhiteSpace(vm.Settings.PetDirectory)?Path.Combine(AppContext.BaseDirectory,"assets/pets/orbit"):vm.Settings.PetDirectory;
        PetAssets next;
        try
        {
            try{next=await Task.Run(()=>PetAssets.Load(path));}
            catch(Exception e){vm.Store.Log("Pet fallback: "+e.GetType().Name);next=await Task.Run(()=>PetAssets.Load(Path.Combine(AppContext.BaseDirectory,"assets/pets/orbit")));}
        }
        catch(Exception e){vm.Store.Log("Pet load failed: "+e.GetType().Name);dashboard.SetStatus("角色加载失败 / Pet load failed");return;}
        if(closed||version!=loadVersion){next.Dispose();return;}
        var previous=frames.Values.SelectMany(x=>x).Distinct().ToArray();frames.Clear();
        manifest=next.Manifest;foreach(var pair in next.Frames)frames[pair.Key]=pair.Value;
        player.Load(manifest);lastTick=animationClock.Elapsed;SetState(PetState.Idle,true);Apply();foreach(var b in previous)b.Dispose();
    }
    public void SetState(PetState next,bool force=false)
    {
        if(next is PetState.Happy or PetState.Interaction)player.Trigger(next.ToString(),force);
        else{continuousState=next;player.SetPersistent(EffectiveAction());}
        DrawFrame();
    }
    void Animate()
    {
        var now=animationClock.Elapsed;var delta=now-lastTick;lastTick=now;if(!IsVisible)return;
        player.SetPersistent(EffectiveAction());player.Speed=vm.Settings.Speed;player.Advance(delta);DrawFrame();
    }
    string EffectiveAction()=>continuousState!=PetState.Idle?continuousState.ToString():DateTimeOffset.Now<movingUntil?"Walk":(DateTimeOffset.Now-lastInteraction).TotalSeconds>=vm.Settings.SleepAfterSeconds?"Sleep":manifest.DefaultState;
    void DrawFrame(){if(frames.TryGetValue(player.Action,out var list)&&list.Count>0){pet.Source=list[Math.Min(player.FrameIndex,list.Count-1)];var spec=player.Current!;pet.RenderTransform=new TransformGroup{Children={new ScaleTransform(manifest.DefaultScale*spec.Scale,manifest.DefaultScale*spec.Scale),new TranslateTransform(manifest.OffsetX+spec.OffsetX,manifest.OffsetY+spec.OffsetY)}};}}
    void ClampPosition()
    {
        var screen=Screens.ScreenFromPoint(Position)??Screens.Primary;if(screen is null)return;
        var area=screen.WorkingArea;var width=(int)(Bounds.Width*screen.Scaling);var height=(int)(Bounds.Height*screen.Scaling);
        var p=new PixelPoint(Math.Clamp(Position.X,area.X,Math.Max(area.X,area.Right-width)),Math.Clamp(Position.Y,area.Y,Math.Max(area.Y,area.Bottom-height)));
        if(p!=Position)Position=p;
    }
    void Notify(PetState s)
    {
        if(!vm.Settings.Notifications||RuleEngine.IsQuiet(DateTime.Now.Hour,vm.Settings.QuietStart,vm.Settings.QuietEnd))return;
        dashboard.SetStatus("● "+s+" · "+DateTime.Now.ToString("HH:mm:ss"));
        var toast=new Window{Title="DesktopPet Monitor · Notification",Width=320,Height=100,Topmost=true,CanResize=false,ShowInTaskbar=false,WindowDecorations=WindowDecorations.None,
            Content=new Border{Padding=new Thickness(20),Background=Brush.Parse("#202737"),Child=new TextBlock{Text="DesktopPet Monitor\n"+s,Foreground=Brushes.White,FontSize=18}}};
        toast.Show();toast.Position=new(Position.X,Math.Max(0,Position.Y-110));
        var dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};dismiss.Tick+=(_,_)=>{dismiss.Stop();toast.Close();};dismiss.Start();
        if(vm.Settings.Sound)PlatformWindow.Beep();
    }
    public static IBrush MetricBrush(string color, bool light)
    {
        try { return Brush.Parse(light && color.Equals("#7BD3CF",StringComparison.OrdinalIgnoreCase) ? "#147A78" : color); }
        catch (FormatException) { return light ? Brushes.DarkSlateGray : Brushes.White; }
    }
}
