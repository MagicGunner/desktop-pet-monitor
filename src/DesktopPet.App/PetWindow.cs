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
    PetManifest manifest=new(); PetState state; int frame; double elapsed;
    DateTimeOffset interactionUntil;
    SettingsWindow? settings;
    Border panel;
    public PetWindow(MonitorViewModel vm)
    {
        this.vm=vm;DataContext=vm;vm.Store.Log("Window constructor begin");
        Title="DesktopPet Monitor";WindowDecorations=WindowDecorations.None;Background=Brushes.Transparent;
        TransparencyLevelHint=[WindowTransparencyLevel.Transparent];CanResize=false;ShowInTaskbar=true;Width=480;Height=280;
        var column=new StackPanel{Spacing=8};column.Children.Add(status);column.Children.Add(widgets);
        var buttons=new StackPanel{Orientation=Orientation.Horizontal,Spacing=6};buttons.Children.Add(Button("⚙",()=>OpenSettings()));buttons.Children.Add(Button("−",()=>{vm.Settings.PanelVisible=false;Apply();vm.Save();}));column.Children.Add(buttons);
        panel=new Border{Background=Brush.Parse("#EE202737"),CornerRadius=new CornerRadius(16),Padding=new Thickness(16),Child=column,VerticalAlignment=VerticalAlignment.Center};
        body.Children.Add(pet);body.Children.Add(panel);Content=body;
        pet.PointerPressed+=(_,e)=>{if(e.GetCurrentPoint(pet).Properties.IsRightButtonPressed){OpenSettings();return;}interactionUntil=DateTimeOffset.Now.AddSeconds(3);SetState(PetState.Interaction);if(!vm.Settings.Locked&&e.GetCurrentPoint(pet).Properties.IsLeftButtonPressed)BeginMoveDrag(e);};
        var context=new ContextMenu();context.Items.Add(new MenuItem{Header="设置 / Settings",Command=new CommunityToolkit.Mvvm.Input.RelayCommand(OpenSettings)});ContextMenu=context;
        PositionChanged+=(_,_)=>{savePosition.Stop();savePosition.Start();};
        savePosition.Tick+=(_,_)=>{savePosition.Stop();ClampPosition();vm.Settings.X=Position.X;vm.Settings.Y=Position.Y;vm.Save();};
        timer.Tick+=(_,_)=>Animate();timer.Interval=TimeSpan.FromSeconds(1d/vm.Settings.Fps);
        vm.Updated+=RenderWidgets;vm.StateChanged+=(s,notify)=>{if(DateTimeOffset.Now>interactionUntil)SetState(s);if(notify)Notify(s);};
        vm.Store.Log("Building tray");BuildTray();vm.Store.Log("Tray ready");Opened+=(_,_)=>{vm.Store.Log("Window opened");Apply();Position=new(vm.Settings.X,vm.Settings.Y);ClampPosition();timer.Start();vm.Start();};
        Closed+=(_,_)=>{timer.Stop();savePosition.Stop();vm.Dispose();foreach(var b in frames.Values.SelectMany(x=>x).Distinct())b.Dispose();};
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
        SettingsStore.Normalize(vm.Settings);Topmost=vm.Settings.Topmost;Opacity=vm.Settings.Opacity;
        Application.Current!.RequestedThemeVariant=vm.Settings.LightTheme?Avalonia.Styling.ThemeVariant.Light:Avalonia.Styling.ThemeVariant.Dark;
        pet.Width=manifest.Width*vm.Settings.Scale;pet.Height=manifest.Height*vm.Settings.Scale;
        Width=pet.Width+(vm.Settings.PanelVisible?vm.Settings.Widgets.Where(w=>w.Enabled).Select(w=>w.Width).DefaultIfEmpty(220).Max()+42:0);
        Height=Math.Max(pet.Height,vm.Settings.PanelVisible?vm.Settings.Widgets.Where(w=>w.Enabled).Sum(w=>w.FontSize+45+(w.Kind==WidgetKind.Sparkline?36:0))+110:0);
        pet.RenderTransform=new TranslateTransform(manifest.OffsetX,manifest.OffsetY);
        panel.IsVisible=vm.Settings.PanelVisible;body.Children.Clear();if(vm.Settings.PanelLeft){body.Children.Add(panel);body.Children.Add(pet);}else{body.Children.Add(pet);body.Children.Add(panel);}
        timer.Interval=TimeSpan.FromSeconds(1d/vm.Settings.Fps);PlatformWindow.SetClickThrough(this,vm.Settings.ClickThrough);RenderWidgets();ClampPosition();
    }
    public void ReloadPet()
    {
        pet.Source=null;foreach(var b in frames.Values.SelectMany(x=>x).Distinct())b.Dispose();frames.Clear();
        var path=string.IsNullOrWhiteSpace(vm.Settings.PetDirectory)?Path.Combine(AppContext.BaseDirectory,"assets/pets/orbit"):vm.Settings.PetDirectory;
        try{Load(path);}catch(Exception e){vm.Store.Log("Pet fallback: "+e.GetType().Name);foreach(var b in frames.Values.SelectMany(x=>x).Distinct())b.Dispose();frames.Clear();Load(Path.Combine(AppContext.BaseDirectory,"assets/pets/orbit"));}
        vm.Store.Log("Pet decoded");SetState(PetState.Idle,true);Apply();vm.Store.Log("Pet applied");
        void Load(string dir)
        {
            manifest=PetLibrary.Read(dir);
            var decoded=new Dictionary<string,Bitmap>();
            foreach(var (key,spec) in manifest.Actions)
            {
                var list=new List<Bitmap>();frames[key]=list;
                foreach(var f in spec.Frames)
                {
                    var file=PetLibrary.SafePath(dir,f);if(!File.Exists(file))continue;
                    if(decoded.TryGetValue(file,out var existing)){list.Add(existing);continue;}
                    using var stream=File.OpenRead(file);
                    using(var codec=SkiaSharp.SKCodec.Create(stream)){if(codec is null||codec.Info.Width>4096||codec.Info.Height>4096||codec.Info.Width<=0||codec.Info.Height<=0)throw new InvalidDataException("Image dimensions exceed 4096 pixels");}
                    using var decode=File.OpenRead(file);var b=Bitmap.DecodeToWidth(decode,256);list.Add(b);decoded[file]=b;
                }
            }
            if(!frames.Values.Any(x=>x.Count>0))throw new InvalidDataException("No decodable frame");
        }
    }
    public void SetState(PetState next,bool force=false){if(state==next&&!force)return;state=next;frame=0;elapsed=0;Animate();}
    void Animate()
    {
        if(!IsVisible)return;
        var key=frames.TryGetValue(state.ToString(),out var found)&&found.Count>0?state.ToString():frames.TryGetValue("Idle",out var idle)&&idle.Count>0?"Idle":frames.FirstOrDefault(x=>x.Value.Count>0).Key;
        if(key is null)return;
        var list=frames[key];var spec=manifest.Actions[key];elapsed+=timer.Interval.TotalSeconds*vm.Settings.Speed;
        if(elapsed>=1/spec.Fps){elapsed=0;frame++;if(frame>=list.Count){if(spec.Loop)frame=0;else{SetState(PetState.Idle,true);return;}}}
        pet.Source=list[Math.Min(frame,list.Count-1)];
    }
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
    void RenderWidgets()
    {
        widgets.Children.Clear();
        foreach(var w in vm.Settings.Widgets.Where(w=>w.Enabled))
        {
            var fingerprint=System.Text.Json.JsonSerializer.Serialize(w);
            if(cache.TryGetValue(w.Id,out var cached)&&cached.Config==fingerprint&&(DateTimeOffset.Now-cached.Time).TotalSeconds<w.RefreshSeconds){widgets.Children.Add(cached.View);continue;}
            var block=new StackPanel{Width=w.Width,Spacing=4};IBrush color;try{color=Brush.Parse(w.Color);}catch{color=Brushes.White;}
            block.Children.Add(new TextBlock{Text=w.Name,FontSize=11,Foreground=Brush.Parse("#A6B2C8")});
            vm.Metrics.TryGetValue(w.Metric,out var value);value??=new(null,"","暂无数据 / Unavailable");
            string text;
            if(w.Kind==WidgetKind.Countdown)text=value.ResetAt is {} reset?(reset>DateTimeOffset.Now?(reset-DateTimeOffset.Now).ToString(@"d\.hh\:mm\:ss"):"等待刷新 / Refresh pending"):"暂无重置时间 / No reset time";
            else if(value.Value is double n){try{text=n.ToString(w.Format)+" "+value.Unit;}catch(FormatException){text=n.ToString("0.0")+" "+value.Unit;}}
            else text=value.Status??"暂无数据 / Unavailable";
            block.Children.Add(new TextBlock{Text=text,FontSize=w.FontSize,Foreground=color,TextWrapping=TextWrapping.Wrap});
            if(w.Kind==WidgetKind.Progress&&value.Value is double percent)block.Children.Add(new ProgressBar{Minimum=0,Maximum=100,Value=percent,Height=5,Foreground=color});
            if(w.Kind==WidgetKind.Sparkline&&vm.History.TryGetValue(w.Metric,out var q)&&q.Count>1)
            {var data=q.ToArray();var max=Math.Max(1,data.Max());block.Children.Add(new Avalonia.Controls.Shapes.Polyline{Height=36,Width=w.Width,Stroke=color,StrokeThickness=2,Points=new Avalonia.Collections.AvaloniaList<Point>(data.Select((n,i)=>new Point(i*w.Width/(data.Length-1),36-n/max*34)))});}
            cache[w.Id]=(DateTimeOffset.Now,fingerprint,block);widgets.Children.Add(block);
        }
        foreach(var key in cache.Keys.Where(k=>!vm.Settings.Widgets.Any(w=>w.Id==k)).ToArray())cache.Remove(key);
    }
}

