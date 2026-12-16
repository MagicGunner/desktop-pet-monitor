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
public sealed partial class PetWindow : Window
{
    readonly MonitorViewModel vm;
    readonly Image pet=new(){Stretch=Stretch.Uniform};
    readonly DashboardWindow dashboard;
    readonly DispatcherTimer hideDashboard = new();
    bool pointerOnPet;
    bool pointerOnDashboard;
    bool opened;
    bool moveRequested;
    bool verifyingDashboard;
    bool HoverEnabled => vm.Settings.PanelVisible && vm.Settings.PanelOnHover;

    readonly PetSprite sprite;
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

    public bool HasLoadedPet=>sprite.HasFrame;
    public long PresentedFrames=>sprite.PresentedFrames;
    public PetWindow(MonitorViewModel vm)
    {
        this.vm=vm;DataContext=vm;vm.Store.Log("Window constructor begin");
        Title="DesktopPet Monitor";WindowDecorations=WindowDecorations.None;Background=Brushes.Transparent;
        TransparencyLevelHint=[WindowTransparencyLevel.Transparent];CanResize=false;ShowInTaskbar=false;Width=480;Height=280;
        sprite=new PetSprite(pet);
        meters=new TaskbarMeters(vm,RefreshFromTaskbar,OpenTraffic);
        meterBadge.Child=new Viewbox{Child=meters,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly};
        var surface=new DockPanel{Children={meterBadge,new Border{Child=pet,RenderTransform=edgeRotation}}};
        Content=surface;
        dashboard=new DashboardWindow(vm, OpenSettings, TogglePin,OpenTraffic);
        sprite.Changed+=()=>{if(sprite.Error is {} error)dashboard.SetStatus(error);};
        dashboard.PointerEntered+=(_,_)=>{if(!verifyingDashboard)OnDashboardPointer(true);};
        dashboard.PointerExited+=(_,_)=>{if(!verifyingDashboard)OnDashboardPointer(false);};
        surface.PointerEntered+=(_,_)=>{if(!verifyingDashboard)OnPetPointer(true);};
        surface.PointerExited+=(_,_)=>{if(!verifyingDashboard)OnPetPointer(false);};
        hideDashboard.Tick+=(_,_)=>{
            hideDashboard.Stop();
            if(!pointerOnPet&&!pointerOnDashboard&&HoverEnabled&&!vm.Settings.PanelPinned)
                dashboard.Hide();
        };
        PropertyChanged+=(_,e)=>{
            if(e.Property==IsVisibleProperty&&!IsVisible)
            {
                pointerOnPet=pointerOnDashboard=false;
                hideDashboard.Stop();
                dashboard.Hide();
                timer.Stop();
                wakeDelay.Stop();
            }
            else if(e.Property==IsVisibleProperty&&opened)
            {
                lastTick=animationClock.Elapsed;
                timer.Start();
                ShowDashboard();
            }
        };
        ScalingChanged+=(_,_)=>{if(OnTaskbar)PlaceOnTaskbar();else if(IsDocked)PlaceAtEdge();else dashboard.Reposition(this);};
        wakeDelay.Tick+=(_,_)=>{wakeDelay.Stop();if(pointerOnPet&&IsDocked)WakePet();};

        pet.PointerPressed+=(_,e)=>{
            lastInteraction=DateTimeOffset.Now;
            var buttons=e.GetCurrentPoint(pet).Properties;
            if(buttons.IsRightButtonPressed){OpenSettings();return;}
            if(OnTaskbar){if(buttons.IsLeftButtonPressed)RefreshFromTaskbar();return;}
            if(IsDocked){WakePet();return;}
            manualUntil=DateTimeOffset.UtcNow.AddSeconds(1);
            SetState(PetState.Interaction,true);
            if(!vm.Settings.Locked&&buttons.IsLeftButtonPressed)
            {
                moveRequested=true;
                savePosition.Stop();
                savePosition.Start();
                BeginMoveDrag(e);
            }
        };
        pet.PointerMoved+=(_,_)=>lastInteraction=DateTimeOffset.Now;
        var context=new ContextMenu();context.Items.Add(new MenuItem{Header="设置 / Settings",Command=new CommunityToolkit.Mvvm.Input.RelayCommand(OpenSettings)});ContextMenu=context;
        PositionChanged+=(_,_)=>{
            dashboard.Reposition(this);
            if(verifyingDashboard||IsDocked||OnTaskbar)return;
            if(moveRequested)
            {
                lastInteraction=DateTimeOffset.Now;
                movingUntil=lastInteraction.AddMilliseconds(500);
            }
            savePosition.Stop();
            savePosition.Start();
        };
        savePosition.Tick+=(_,_)=>{
            savePosition.Stop();
            moveRequested=false;
            if(IsDocked||OnTaskbar)return;
            ClampPosition();
            vm.Settings.X=Position.X;
            vm.Settings.Y=Position.Y;
            vm.Save();
        };
        timer.Tick+=(_,_)=>Animate();timer.Interval=TimeSpan.FromSeconds(1d/vm.Settings.Fps);
        vm.StateChanged+=(s,notify)=>{SetState(s);if(notify)Notify(s);};
        vm.PetEditor.ActivePetChanged+=ReloadPet;
        ConnectAssistant();
        vm.Store.Log("Building tray");BuildTray();vm.Store.Log("Tray ready");Opened+=(_,_)=>{if(opened)return;vm.Store.Log("Window opened");opened=true;Apply();Position=new(vm.Settings.X,vm.Settings.Y);ClampPosition();timer.Start();vm.Start();ReloadPet();};
        Closed+=(_,_)=>{closed=true;DetachTaskbar();wakeDelay.Stop();hideDashboard.Stop();dashboard.Dispose();timer.Stop();savePosition.Stop();sprite.Dispose();vm.Dispose();};
        vm.Store.Log("Window constructor end");
    }
    public static Button Button(string text,Action action){var b=new Button{Content=text};b.Click+=(_,_)=>action();return b;}
    void BuildTray()
    {
        var menu=new NativeMenu();
        void Item(string name,Action action){var item=new NativeMenuItem(name);item.Click+=(_,_)=>action();menu.Add(item);}
        Item("设置 / Settings",OpenSettings);Item("显示 / Show",()=>{Show();vm.Settings.ClickThrough=false;WakePet();Apply();});
        if(OperatingSystem.IsWindows())Item("任务栏 / 桌面 · Taskbar / Desktop",ToggleTaskbar);
        Item("立即贴边 / Dock now",()=>{Show();if(OnTaskbar)ToggleTaskbar();DockPet();});
        Item("隐藏 / Hide",Hide);
        Item("通知 / Notifications",()=>{OpenSettings();settings?.ShowPage("Notifications");});
        Item("查询流量 / Traffic",OpenTraffic);
        Item("面板 / Panel",()=>{vm.Settings.PanelVisible=!vm.Settings.PanelVisible;Apply();vm.Save();});
        Item("退出 / Exit",()=>{vm.Save();(Application.Current!.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();});
        var icon=new TrayIcon{ToolTipText="DesktopPet Monitor",Menu=menu,Icon=new WindowIcon(Path.Combine(AppContext.BaseDirectory,"assets/pets/orbit/Idle/000.png"))};
        icon.Clicked+=(_,_)=>OpenSettings();TrayIcon.SetIcons(Application.Current!,[icon]);
    }
    void OpenTraffic(){OpenSettings();settings?.ShowPage("Traffic");}
    public void OpenSettings()
    {
        WakePet();
        if(settings is null)
        {
            settings=new(vm,this);
            settings.Closed+=(_,_)=>{settings=null;lastInteraction=DateTimeOffset.Now;Topmost=OnTaskbar||vm.Settings.Topmost;dashboard.Topmost=Topmost;ShowDashboard();};
        }
        Topmost=OnTaskbar;
        dashboard.Topmost=false;
        if(settings.WindowState==WindowState.Minimized)settings.WindowState=WindowState.Normal;
        settings.Show();
        settings.Activate();
    }
    public void Apply()
    {
        SettingsStore.Normalize(vm.Settings);
        SyncTaskbar();
        Topmost=OnTaskbar||vm.Settings.Topmost&&settings?.IsVisible!=true;
        Opacity=vm.Settings.Opacity;
        Application.Current!.RequestedThemeVariant=vm.Settings.LightTheme?Avalonia.Styling.ThemeVariant.Light:Avalonia.Styling.ThemeVariant.Dark;
        if(!OnTaskbar)SizePet();
        timer.Interval=TimeSpan.FromSeconds(1d/vm.Settings.Fps);
        PlatformWindow.SetClickThrough(this,!OnTaskbar&&!IsDocked&&vm.Settings.ClickThrough&&!HoverEnabled);
        dashboard.Topmost=Topmost;
        dashboard.Configure();
        if(IsDocked)
        {
            if(!vm.Settings.AutoDock && settings?.IsVisible==true) WakePet();
            else { PlaceAtEdge(); return; }
        }
        if(!OnTaskbar)ClampPosition();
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
        if(IsDocked||!opened||!IsVisible||!vm.Settings.PanelVisible||
           (HoverEnabled&&!pointerOnPet&&!pointerOnDashboard&&!vm.Settings.PanelPinned))return;
        hideDashboard.Stop();
        if(!dashboard.IsVisible)dashboard.Reveal(this);
    }

    void ScheduleHide()
    {
        if(!dashboard.IsVisible||!HoverEnabled||vm.Settings.PanelPinned||pointerOnPet||pointerOnDashboard)return;
        hideDashboard.Stop();
        hideDashboard.Interval=TimeSpan.FromMilliseconds(vm.Settings.PanelHideMilliseconds);
        hideDashboard.Start();
    }

    void OnPetPointer(bool entered)
    {
        pointerOnPet=entered;
        if(IsDocked)
        {
            if(entered)wakeDelay.Start();else wakeDelay.Stop();
            return;
        }
        lastInteraction=DateTimeOffset.Now;
        if(entered)
        {
            hideDashboard.Stop();
            ShowDashboard();
        }
        else ScheduleHide();
    }

    void OnDashboardPointer(bool entered)
    {
        pointerOnDashboard=entered;
        lastInteraction=DateTimeOffset.Now;
        if(entered)hideDashboard.Stop();
        else ScheduleHide();
    }

    internal async Task VerifyDashboardAsync(string? capturePath)
    {
        var s=vm.Settings;
        var preferences=(s.PanelVisible,s.PanelOnHover,s.PanelPinned,s.PanelHideMilliseconds);
        var initialPosition=Position;
        verifyingDashboard=true;
        try
        {
            s.PanelVisible=s.PanelOnHover=true;
            s.PanelPinned=false;
            s.PanelHideMilliseconds=350;
            dashboard.Hide();
            pointerOnPet=pointerOnDashboard=false;
            Apply();
            Check(!dashboard.IsVisible,"Dashboard must start hidden");
            Check(!ShowInTaskbar && !dashboard.ShowInTaskbar && TrayIcon.GetIcons(Application.Current!)?.Count==1,
                "Expected tray-only windows with exactly one tray icon");
            var petSize=ClientSize;
            var petPosition=Position;
            OnPetPointer(true);
            await Task.Delay(120);
            Check(dashboard.IsVisible&&ClientSize==petSize&&Position==petPosition,"Hover must open beside an unchanged pet");
            OnPetPointer(false);
            OnDashboardPointer(true);
            await Task.Delay(500);
            Check(dashboard.IsVisible,"Moving into the dashboard must cancel hiding");
            var panelPosition=dashboard.Position;
            var screen=Screens.ScreenFromPoint(petPosition);
            if(screen is not null)
            {
                var area=screen.WorkingArea;
                var right=area.Right-PixelSize.FromSize(ClientSize,RenderScaling).Width;
                var x=petPosition.X+36<=right ? petPosition.X+36 : Math.Max(area.X,petPosition.X-36);
                Position=new PixelPoint(x,petPosition.Y);
                await Task.Delay(120);
                Check(dashboard.Position!=panelPosition,
                    $"Dashboard must follow pet position ({petPosition} → {Position}, panel {panelPosition} → {dashboard.Position})");
                Position=petPosition;
            }
            s.PanelPinned=true;
            OnDashboardPointer(false);
            await Task.Delay(500);
            Check(dashboard.IsVisible,"Pinned dashboard must stay visible");
            s.PanelPinned=false;
            ScheduleHide();
            Check(dashboard.IsVisible,"Hide must wait for the configured grace period");
            await Task.Delay(500);
            Check(!dashboard.IsVisible&&ClientSize==petSize,"Leaving both windows must hide only the dashboard");
            if(capturePath is not null)
            {
                OnPetPointer(true);
                await Task.Delay(1000);
                dashboard.Capture(capturePath);
            }
        }
        finally
        {
            dashboard.Hide();
            Position=initialPosition;
            (s.PanelVisible,s.PanelOnHover,s.PanelPinned,s.PanelHideMilliseconds)=preferences;
            verifyingDashboard=false;
        }
        static void Check(bool condition,string message)
        {
            if(!condition)throw new InvalidOperationException(message);
        }
    }

    public async void ReloadPet()
    {
        WakePet();
        var version=++loadVersion;
        var path=vm.PetEditor.ActiveDirectory;
        PetAssets next;
        try
        {
            try{next=await PetAssets.LoadAsync(path);}
            catch(Exception e){vm.Store.Log("Pet fallback: "+e.GetType().Name);next=await PetAssets.LoadAsync(PetEditorViewModel.BundledDirectory);}
        }
        catch(Exception e){vm.Store.Log("Pet load failed: "+e.GetType().Name);dashboard.SetStatus("角色加载失败 / Pet load failed");return;}
        if(closed||version!=loadVersion){next.Dispose();return;}
        manifest=next.Manifest;
        TaskbarActionsChanged?.Invoke();
        sprite.Use(next);
        player.Load(manifest);
        lastTick=animationClock.Elapsed;
        SetState(PetState.Idle,true);
        Apply();
    }
    public void SetState(PetState next,bool force=false)
    {
        if(IsDocked||OnTaskbar)
        {
            if(next is not (PetState.Happy or PetState.Interaction))continuousState=next;
            return;
        }
        if(next is PetState.Happy or PetState.Interaction)player.Trigger(next.ToString(),force);
        else{continuousState=next;player.SetPersistent(EffectiveAction());}
        DrawFrame();
    }
    void Animate()
    {
        var now=animationClock.Elapsed;var delta=now-lastTick;lastTick=now;if(!IsVisible)return;
        if(!OnTaskbar && !IsDocked && vm.Settings.AutoDock && !verifyingDashboard && !moveRequested &&
           !pointerOnPet && !pointerOnDashboard && settings?.IsVisible!=true && bubble is null &&
           (DateTimeOffset.Now-lastInteraction).TotalSeconds>=vm.Settings.DockAfterSeconds)
        {
            DockPet();
            return;
        }
        if(!OnTaskbar&&!IsDocked)player.SetPersistent(EffectiveAction());
        player.Speed=vm.Settings.Speed;player.Advance(delta,OnTaskbar);DrawFrame();
    }
    string EffectiveAction()=>continuousState!=PetState.Idle?continuousState.ToString():DateTimeOffset.Now<movingUntil?"Walk":(DateTimeOffset.Now-lastInteraction).TotalSeconds>=vm.Settings.SleepAfterSeconds?"Sleep":manifest.DefaultState;
    void DrawFrame()
    {
        var interval=player.RenderInterval(vm.Settings.Fps);
        if(timer.Interval!=interval)timer.Interval=interval;
        sprite.Update(player);
    }

    void ClampPosition()
    {
        var screen=Screens.ScreenFromPoint(Position)??Screens.Primary;if(screen is null)return;
        var area=screen.WorkingArea;var width=(int)Math.Ceiling(Width*screen.Scaling);var height=(int)Math.Ceiling(Height*screen.Scaling);
        var p=new PixelPoint(Math.Clamp(Position.X,area.X,Math.Max(area.X,area.Right-width)),Math.Clamp(Position.Y,area.Y,Math.Max(area.Y,area.Bottom-height)));
        if(p!=Position)Position=p;
    }
    void Notify(PetState s)
    {
        if(!vm.Settings.Notifications||RuleEngine.IsQuiet(DateTime.Now.Hour,vm.Settings.QuietStart,vm.Settings.QuietEnd))return;
        dashboard.SetStatus("● "+s+" · "+DateTime.Now.ToString("HH:mm:ss"));
        var palette=UiPalette.For(vm.Settings.LightTheme);
        var accent=s==PetState.Warning?palette.Warning:palette.AccentBright;
        var toast=new Window{Title="DesktopPet Monitor · Notification",Width=300,Height=84,Topmost=true,CanResize=false,ShowInTaskbar=false,WindowDecorations=WindowDecorations.None,
            Background=Brushes.Transparent,TransparencyLevelHint=[WindowTransparencyLevel.Transparent],
            Content=new Border{Padding=new Thickness(14,12),CornerRadius=new CornerRadius(12),Background=palette.PanelBg,BorderBrush=accent,BorderThickness=new Thickness(1.5),
                Child=new StackPanel{Spacing=4,Children={
                    new TextBlock{Text="DesktopPet Monitor",FontSize=11,FontWeight=FontWeight.SemiBold,Foreground=palette.TextMuted},
                    new TextBlock{Text="● "+s+"  ·  "+DateTime.Now.ToString("HH:mm:ss"),FontSize=15,FontWeight=FontWeight.SemiBold,Foreground=palette.TextPrimary}
                }}}};
        toast.Show();toast.Position=new(Position.X,Math.Max(0,Position.Y-96));
        var dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};dismiss.Tick+=(_,_)=>{dismiss.Stop();toast.Close();};dismiss.Start();
        if(vm.Settings.Sound)PlatformWindow.Beep();
    }
    public static IBrush MetricBrush(string color, bool light) => UiTheme.ResolveMetricBrush(color, light);
}
