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
    readonly StackPanel widgets=new(){Spacing=8};
    readonly StackPanel body=new(){Orientation=Orientation.Horizontal,Spacing=10};
    readonly TextBlock status=new(){FontSize=11,Foreground=Brushes.White,TextWrapping=TextWrapping.Wrap,MaxWidth=220};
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
    Border panel;
    public bool HasLoadedPet=>frames.Values.Any(f=>f.Count>0);
    public PetWindow(MonitorViewModel vm)
    {
        this.vm=vm;DataContext=vm;vm.Store.Log("Window constructor begin");
        Title="DesktopPet Monitor";WindowDecorations=WindowDecorations.None;Background=Brushes.Transparent;
        TransparencyLevelHint=[WindowTransparencyLevel.Transparent];CanResize=false;ShowInTaskbar=true;Width=480;Height=280;
        var column=new StackPanel{Spacing=8};column.Children.Add(status);column.Children.Add(widgets);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};buttons.Children.Add(Button("⚙",()=>OpenSettings()));buttons.Children.Add(Button("−",()=>{vm.Settings.PanelVisible=false;Apply();vm.Save();}));buttons.Children.Add(Button("▤",()=>{vm.Settings.CompactMode=!vm.Settings.CompactMode;Apply();vm.Save();}));column.Children.Add(buttons);
        panel=new Border{Background=Brush.Parse("#EE202737"),CornerRadius=new CornerRadius(16),Padding=new Thickness(16),Child=column,VerticalAlignment=VerticalAlignment.Center};
        body.Children.Add(pet);body.Children.Add(panel);Content=body;
        pet.PointerPressed+=(_,e)=>{lastInteraction=DateTimeOffset.Now;if(e.GetCurrentPoint(pet).Properties.IsRightButtonPressed){OpenSettings();return;}SetState(PetState.Interaction);if(!vm.Settings.Locked&&e.GetCurrentPoint(pet).Properties.IsLeftButtonPressed)BeginMoveDrag(e);};
        pet.PointerMoved+=(_,_)=>lastInteraction=DateTimeOffset.Now;
        var context=new ContextMenu();context.Items.Add(new MenuItem{Header="设置 / Settings",Command=new CommunityToolkit.Mvvm.Input.RelayCommand(OpenSettings)});ContextMenu=context;
        PositionChanged+=(_,_)=>{lastInteraction=DateTimeOffset.Now;movingUntil=lastInteraction.AddMilliseconds(500);savePosition.Stop();savePosition.Start();};
        savePosition.Tick+=(_,_)=>{savePosition.Stop();ClampPosition();vm.Settings.X=Position.X;vm.Settings.Y=Position.Y;vm.Save();};
        timer.Tick+=(_,_)=>Animate();timer.Interval=TimeSpan.FromSeconds(1d/vm.Settings.Fps);
        vm.Updated+=RenderWidgets;vm.StateChanged+=(s,notify)=>{SetState(s);if(notify)Notify(s);};
        vm.PetEditor.ActivePetChanged+=ReloadPet;
        vm.Store.Log("Building tray");BuildTray();vm.Store.Log("Tray ready");Opened+=(_,_)=>{vm.Store.Log("Window opened");Apply();Position=new(vm.Settings.X,vm.Settings.Y);ClampPosition();timer.Start();vm.Start();};
        Closed+=(_,_)=>{closed=true;timer.Stop();savePosition.Stop();vm.Dispose();foreach(var b in frames.Values.SelectMany(x=>x).Distinct())b.Dispose();};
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
    public void OpenSettings(){if(settings is null){settings=new(vm,this);settings.Closed+=(_,_)=>{settings=null;Topmost=vm.Settings.Topmost;};}Topmost=false;settings.Show();settings.Activate();}
    public void Apply()
    {
        SettingsStore.Normalize(vm.Settings);Topmost=vm.Settings.Topmost&&settings?.IsVisible!=true;Opacity=vm.Settings.Opacity;
        panel.Background=Brush.Parse(vm.Settings.LightTheme?"#F5FFFFFF":"#F21C2534");status.Foreground=Brush.Parse(vm.Settings.LightTheme?"#28374A":"#C7D5EA");widgets.Spacing=vm.Settings.CompactMode?4:8;cache.Clear();
        Application.Current!.RequestedThemeVariant=vm.Settings.LightTheme?Avalonia.Styling.ThemeVariant.Light:Avalonia.Styling.ThemeVariant.Dark;
        var canvasScale=Math.Min(1,300/Math.Max(manifest.Width,manifest.Height));
        pet.Width=manifest.Width*canvasScale*vm.Settings.Scale;pet.Height=manifest.Height*canvasScale*vm.Settings.Scale;
        Width=pet.Width+(vm.Settings.PanelVisible?vm.Settings.Widgets.Where(w=>w.Enabled).Select(w=>w.Width).DefaultIfEmpty(220).Max()+58:0);
        Height=Math.Max(pet.Height,vm.Settings.PanelVisible?vm.Settings.Widgets.Where(w=>w.Enabled).Sum(w=>vm.Settings.CompactMode?60:Math.Max(w.Height,w.FontSize+45+(w.Kind==WidgetKind.Sparkline?36:0))+24)+110:0);
        pet.RenderTransform=new TranslateTransform(manifest.OffsetX,manifest.OffsetY);
        panel.IsVisible=vm.Settings.PanelVisible;body.Children.Clear();if(vm.Settings.PanelLeft){body.Children.Add(panel);body.Children.Add(pet);}else{body.Children.Add(pet);body.Children.Add(panel);}
        timer.Interval=TimeSpan.FromSeconds(1d/vm.Settings.Fps);PlatformWindow.SetClickThrough(this,vm.Settings.ClickThrough);RenderWidgets();
        if(panel.IsVisible){panel.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));Width=pet.Width+panel.DesiredSize.Width+body.Spacing;Height=Math.Max(pet.Height,panel.DesiredSize.Height);}ClampPosition();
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
        catch(Exception e){vm.Store.Log("Pet load failed: "+e.GetType().Name);status.Text="角色加载失败 / Pet load failed";return;}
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
        status.Text="● "+s+" · "+DateTime.Now.ToString("HH:mm:ss");
        var toast=new Window{Title="DesktopPet Monitor · Notification",Width=320,Height=100,Topmost=true,CanResize=false,ShowInTaskbar=false,WindowDecorations=WindowDecorations.None,
            Content=new Border{Padding=new Thickness(20),Background=Brush.Parse("#202737"),Child=new TextBlock{Text="DesktopPet Monitor\n"+s,Foreground=Brushes.White,FontSize=18}}};
        toast.Show();toast.Position=new(Position.X,Math.Max(0,Position.Y-110));
        var dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};dismiss.Tick+=(_,_)=>{dismiss.Stop();toast.Close();};dismiss.Start();
        if(vm.Settings.Sound)PlatformWindow.Beep();
    }
    readonly Dictionary<string,(DateTimeOffset Time,string Config,Control View)> cache=[];
    public static IBrush MetricBrush(string color,bool light){try{return Brush.Parse(light&&color.Equals("#7BD3CF",StringComparison.OrdinalIgnoreCase)?"#147A78":color);}catch{return light?Brushes.DarkSlateGray:Brushes.White;}}
    void RenderWidgets()
    {
        widgets.Children.Clear();
        foreach(var w in vm.Settings.Widgets.Where(w=>w.Enabled))
        {
            var fingerprint=System.Text.Json.JsonSerializer.Serialize(w);
            if(cache.TryGetValue(w.Id,out var cached)&&cached.Config==fingerprint&&(DateTimeOffset.Now-cached.Time).TotalSeconds<w.RefreshSeconds){widgets.Children.Add(cached.View);continue;}
            var block=new StackPanel{Width=w.Width,MinHeight=vm.Settings.CompactMode?40:w.Height,Spacing=4};var color=MetricBrush(w.Color,vm.Settings.LightTheme);
            block.Children.Add(new TextBlock{Text=w.Name,FontSize=11,TextWrapping=TextWrapping.Wrap,Foreground=Brush.Parse(vm.Settings.LightTheme?"#526479":"#A6B2C8")});
            vm.Metrics.TryGetValue(w.Metric,out var value);value??=new(null,"","暂无数据 / Unavailable");
            string text;
            if(w.Kind==WidgetKind.Countdown)text=value.ResetAt is {} reset?(reset>DateTimeOffset.Now?(reset-DateTimeOffset.Now).ToString(@"d\.hh\:mm\:ss"):"等待刷新 / Refresh pending"):"暂无重置时间 / No reset time";
            else if(value.Value is double n){try{text=n.ToString(w.Format)+" "+value.Unit;}catch(FormatException){text=n.ToString("0.0")+" "+value.Unit;}}
            else text=value.Status??"暂无数据 / Unavailable";
            block.Children.Add(new TextBlock{Text=text,FontSize=vm.Settings.CompactMode?Math.Min(w.FontSize,14):w.FontSize,Foreground=color,TextWrapping=TextWrapping.Wrap});
            if(w.Kind==WidgetKind.Progress&&value.Value is double percent)block.Children.Add(new ProgressBar{Minimum=0,Maximum=100,Value=percent,Height=5,Foreground=color});
            if(w.Kind==WidgetKind.Sparkline&&vm.History.TryGetValue(w.Metric,out var q)&&q.Count>1)
            {var data=q.ToArray();var max=Math.Max(1,data.Max());block.Children.Add(new Avalonia.Controls.Shapes.Polyline{Height=36,Width=w.Width,Stroke=color,StrokeThickness=2,Points=new Avalonia.Collections.AvaloniaList<Point>(data.Select((n,i)=>new Point(i*w.Width/(data.Length-1),36-n/max*34)))});}
            var card=new Border{Child=block,Padding=new Thickness(8),CornerRadius=new CornerRadius(8),Background=Brush.Parse(vm.Settings.LightTheme?"#E8EFF6":"#273347")};cache[w.Id]=(DateTimeOffset.Now,fingerprint,card);widgets.Children.Add(card);
        }
        foreach(var key in cache.Keys.Where(k=>!vm.Settings.Widgets.Any(w=>w.Id==k)).ToArray())cache.Remove(key);
    }
}



