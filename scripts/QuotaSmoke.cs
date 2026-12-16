#:project ../src/DesktopPet.App/DesktopPet.App.csproj
#:property PublishAot=false
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DesktopPet.App;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using System.Reflection;
using System.Runtime.InteropServices;

sealed class CountingProvider(string id) : IAiUsageProvider
{
    public string ProviderId => id;
    public int Calls { get; private set; }
    public AiUsageSnapshot? Sample { get; set; }
    public Task<AiUsageSnapshot> GetUsageAsync(CancellationToken token)
    {
        Calls++;
        return Task.FromResult(Sample ?? throw new InvalidOperationException("Unexpected automatic query"));
    }
}

sealed class QuotaSmoke : Application
{
    static string output="";
    static string? petZip;
    static readonly CountingProvider codex=new("codex"), agy=new("antigravity");
    [STAThread] public static int Main(string[] args)
    {
        output=Path.GetFullPath(args[0]);
        petZip=args.Skip(1).FirstOrDefault(a=>a!="--network");
        Directory.CreateDirectory(output);
        return AppBuilder.Configure<QuotaSmoke>().UsePlatformDetect().StartWithClassicDesktopLifetime([]);
    }

    public override void Initialize(){Styles.Add(new FluentTheme());UiTheme.Register(this);}
    public override void OnFrameworkInitializationCompleted()
    {
        var root=Directory.CreateTempSubdirectory("assistant-check-");
        var store=new SettingsStore(root.FullName);
        var settings=new AppSettings{RulesEnabled=false,CodexEnabled=true,AntigravityEnabled=true,
            AntigravityPath="agy (fixture)",CodexPath="codex (fixture)",PanelWidth=280,CompactMode=true,
            Widgets=new[]{"cpu","memory","codex.primary","codex.primary","antigravity.gemini-5h","antigravity.gemini-weekly"}
                .Select(id=>new WidgetConfig{Metric=id,Name=id switch {"cpu"=>"CPU","memory"=>"Memory",_=>id},
                    Kind=id=="memory"?WidgetKind.Progress:WidgetKind.Percent}).ToList()};
        SettingsStore.Normalize(settings);

        var vm=new MonitorViewModel(store,new PetLibrary(store),new SystemMetrics(),settings,[codex,agy]);
        if(ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime app)throw new InvalidOperationException();
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        var pet=new PetWindow(vm);
        app.MainWindow=pet;
        pet.Opened+=Start;
        void Start(object? sender,EventArgs args)
        {
            pet.Opened-=Start;
            DispatcherTimer.RunOnce(async ()=>{
            try
            {
                await Exercise(pet,vm,app);
                if(petZip!=null)await ExerciseDock(pet,vm,app,petZip);
                app.Shutdown(0);
            }
            catch(Exception e){Console.Error.WriteLine(e);app.Shutdown(2);}
        },TimeSpan.FromSeconds(2));
        }
        app.Exit+=(_,_)=>{try{root.Delete(true);}catch(IOException){}};
        base.OnFrameworkInitializationCompleted();
    }

    static void Capture(Window w,string name)
    {
        var content=(Control)w.Content!;
        var dpi=96*w.RenderScaling;
        using var bitmap=new RenderTargetBitmap(PixelSize.FromSize(content.Bounds.Size,w.RenderScaling),new Vector(dpi,dpi));
        bitmap.Render(content);
        bitmap.Save(Path.Combine(output,name+".png"),PngBitmapEncoderOptions.Default);
    }

    static async Task ExerciseDock(PetWindow pet,MonitorViewModel vm,IClassicDesktopStyleApplicationLifetime app,string zip)
    {
        var resource=await new PetResourceService(vm.Store).ImportZipAsync(zip);
        if(resource.Issues.Count!=0 || PetDock.Action(resource.Manifest)!="Hidden")
            throw new InvalidDataException("Expected a clean ZIP with animated Hidden frames");
        Console.WriteLine($"Imported {resource.Manifest.Actions.Count} actions, {resource.Frames["Hidden"].Count} Hidden frames");
        var s=vm.Settings;
        s.PetDirectory=resource.Directory;
        s.DockAfterSeconds=5;
        s.DockEdge=DockEdge.Bottom;
        s.AutoDock=true;
        vm.Save();
        pet.ReloadPet();
        await Task.Delay(1600);
        var home=pet.Position;
        var size=pet.ClientSize;
        Capture(pet,"normal");
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var hover=typeof(PetWindow).GetMethod("OnPetPointer",flags)!;
        hover.Invoke(pet,[false]);
        await Task.Delay(5600);
        var player=(AnimationPlayer)typeof(PetWindow).GetField("player",flags)!.GetValue(pet)!;
        if(!pet.IsDocked || player.Action!="Hidden" || pet.ClientSize.Width>=size.Width)
        {
            object? Field(string name)=>typeof(PetWindow).GetField(name,flags)?.GetValue(pet);
            throw new InvalidOperationException($"Dock check: visible={pet.IsVisible}, docked={pet.IsDocked}, action={player.Action}, size={size}->{pet.ClientSize}, last={Field("lastInteraction"):O}, now={DateTimeOffset.Now:O}, pet={Field("pointerOnPet")}, panel={Field("pointerOnDashboard")}, moving={Field("moveRequested")}, settings={Field("settings")!=null}, timer={((DispatcherTimer)Field("timer")!).IsEnabled}");
        }
        var area=pet.Screens.ScreenFromPoint(home)!.WorkingArea;
        var bottom=pet.Position.Y+PixelSize.FromSize(pet.ClientSize,pet.RenderScaling).Height;
        if(Math.Abs(bottom-area.Bottom)>1)throw new InvalidOperationException($"Expected bottom {area.Bottom}, got {bottom}");
        var shown=pet.PresentedFrames;
        Capture(pet,"docked");
        await Task.Delay(2600);
        Capture(pet,"asleep");
        if(pet.PresentedFrames==shown)throw new InvalidOperationException("Hidden pose did not animate");
        vm.Save();
        var saved=vm.Store.Load();
        if(saved.X!=home.X||saved.Y!=home.Y)throw new InvalidOperationException("Dock position persisted");
        Console.WriteLine($"Docked {size} -> {pet.ClientSize} at {pet.Position}. Frames advanced {pet.PresentedFrames-shown}");
        hover.Invoke(pet,[true]);
        await Task.Delay(800);
        if(pet.IsDocked||pet.Position!=home||pet.ClientSize!=size||player.Action=="Hidden")
            throw new InvalidOperationException("Failed to wake at original position");
        foreach(var edge in Enum.GetValues<DockEdge>().Where(e=>e!=DockEdge.Bottom))
        {
            s.DockEdge=edge;
            typeof(PetWindow).GetMethod("DockPet",flags)!.Invoke(pet,null);
            await Task.Delay(450);
            var px=PixelSize.FromSize(pet.ClientSize,pet.RenderScaling);
            var (x,y)=PetDock.Position(edge,s.DockPositionPercent,area.X,area.Y,area.Width,area.Height,px.Width,px.Height);
            if(Math.Abs(pet.Position.X-x)>1 || Math.Abs(pet.Position.Y-y)>1)
                throw new InvalidOperationException($"Wrong {edge} position: {pet.Position}");
            Capture(pet,edge.ToString());
            typeof(PetWindow).GetMethod("WakePet",flags)!.Invoke(pet,null);
            await Task.Delay(400);
            if(pet.Position!=home)throw new InvalidOperationException("Drift after repeated docking");
        }
        s.DockEdge=DockEdge.Bottom;
        if(OperatingSystem.IsWindows())
        {
            s.TaskbarMode=true;
            s.TaskbarAction="Sleep";
            s.ShowUploadSpeed=s.ShowDownloadSpeed=false;
            s.TaskbarItems=TaskbarLayout.Defaults();
            s.TaskbarAnchor=TaskbarAnchor.Center;
            vm.AiSnapshots.Clear();
            pet.Apply();
            await Task.Delay(1100);
            var screen=pet.Screens.ScreenFromPoint(home)!;
            var box=new PixelRect(pet.Position,PixelSize.FromSize(pet.ClientSize,pet.RenderScaling));
            Console.WriteLine($"Taskbar {box}, desktop {screen.Bounds}, work {area}, action {player.Action}");
            if(!pet.OnTaskbar||pet.IsDocked||player.Action!="Sleep"||pet.ShowInTaskbar||pet.ClientSize.Height>72||!screen.Bounds.Contains(box))
                throw new InvalidOperationException("Taskbar sizing, mode or animation failed");
            if(screen.Bounds.Bottom-area.Bottom>=24*screen.Scaling && box.Y<area.Bottom-1)
                throw new InvalidOperationException("Pet is above the visible taskbar");
            Capture(pet,"taskbar-empty");
            var before=pet.PresentedFrames;
            hover.Invoke(pet,[true]);
            await Task.Delay(1600);
            if(pet.PresentedFrames<=before)throw new InvalidOperationException("Taskbar animation did not advance");
            if(!pet.OnTaskbar||pet.Position!=box.Position)throw new InvalidOperationException("Hover displaced taskbar pet");
            hover.Invoke(pet,[false]);
            CheckCalls(2);
            var requested=0;
            vm.TrafficRequested+=()=>requested++;
            vm.Metrics["network.total"]=new(null);
            var image=pet.GetVisualDescendants().OfType<Image>().Single();
            var mouse=new Avalonia.Input.Pointer(100,PointerType.Mouse,true);
            image.RaiseEvent(new PointerPressedEventArgs(image,mouse,pet,new Point(12,12),1,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton,PointerUpdateKind.LeftButtonPressed),KeyModifiers.None,1));
            await Task.Delay(850);
            CheckCalls(3);
            if(requested!=1||vm.Metrics["network.total"].Value==null||app.Windows.OfType<SettingsWindow>().Any())
                throw new InvalidOperationException("Pet click must refresh traffic in place");
            var labels=pet.GetVisualDescendants().OfType<TextBlock>().Select(t=>t.Text??"").ToArray();
            if(!new[]{"CPU ","RAM ","↓ ","↑ ","60%","40%","16.8%"}.All(prefix=>labels.Any(l=>l.StartsWith(prefix)))||
               pet.GetVisualDescendants().Count(c=>c.GetType().Name=="RingDrawing")!=3)
                throw new InvalidOperationException("Missing taskbar readings or quota groups");
            Capture(pet,"taskbar");
            foreach(var anchor in Enum.GetValues<TaskbarAnchor>())
            {
                s.TaskbarAnchor=anchor;
                s.TaskbarPositionPercent=36;
                pet.Apply();
                await Task.Delay(250);
                var extent=PixelSize.FromSize(pet.ClientSize,pet.RenderScaling);
                var x=screen.Bounds.X+(screen.Bounds.Width-extent.Width)*TaskbarLayout.Position(anchor,36)/100d;
                if(screen.Bounds.Bottom>area.Bottom && Math.Abs(pet.Position.X-x)>2)
                    throw new InvalidOperationException("Taskbar alignment failed for "+anchor);
            }
            Console.WriteLine("Taskbar click refreshed traffic and both providers once. Three rings and all anchors verified.");
            vm.Save();
            var stored=vm.Store.Load();
            if(!stored.TaskbarMode||stored.TaskbarAction!="Sleep"||stored.X!=home.X||stored.Y!=home.Y)
                throw new InvalidOperationException("Taskbar mode overwrote the home location");
            s.TaskbarMode=false;
            pet.Apply();
            await Task.Delay(650);
            if(pet.OnTaskbar||pet.Position!=home||pet.ClientSize!=size)throw new InvalidOperationException("Taskbar restore failed");
        }
        pet.OpenSettings();
        await Task.Delay(600);
        var settings=app.Windows.OfType<SettingsWindow>().Single();
        Capture(settings,"docking-settings");
        if(OperatingSystem.IsWindows())
        {
            typeof(SettingsWindow).GetMethod("ShowPage",flags)!.Invoke(settings,["Taskbar"]);
            await Task.Delay(400);
            Capture(settings,"taskbar-settings");
            Click(settings,"EarlierCodex");
            if(s.TaskbarItems[3].Metric!=TaskbarMetric.Codex)throw new InvalidOperationException("Taskbar reorder failed");
            await Task.Delay(250);
            var controls=settings.GetVisualDescendants().ToArray();
            controls.OfType<TextBox>().Single(c=>c.Name=="TaskbarWeeklyColor").Text="#FBA142";
            controls.OfType<CheckBox>().Single(c=>c.Name=="ShowMemory").IsChecked=false;
            controls.OfType<NumericUpDown>().Single(c=>c.Maximum==18).Value=15;
            await Task.Delay(400);
            if(s.TaskbarItems[3].WeeklyColor!="#FBA142"||s.TaskbarItems[3].FontSize!=15||
                s.TaskbarItems.Single(i=>i.Metric==TaskbarMetric.Memory).Enabled||s.ShowDownloadSpeed||s.ShowUploadSpeed)
                throw new InvalidOperationException("Taskbar style or visibility was not independent");
            Capture(settings,"taskbar-style");
            s.Language="en";
            typeof(SettingsWindow).GetMethod("BuildShell",flags)!.Invoke(settings,null);
            settings.Width=640;settings.Height=500;
            await Task.Delay(400);
            Capture(settings,"taskbar-small");
        }
        settings.Close();
        CheckCalls(OperatingSystem.IsWindows()?3:2);
        Console.WriteLine("Restored home and size. No automatic quota queries.");
    }
    [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")]
    static extern nint GetStyle(nint handle,int index);
    [DllImport("user32.dll")]
    static extern nint GetWindow(nint handle,uint command);
    static void CheckTrayOnly(Window window)
    {
        if(window.ShowInTaskbar || TrayIcon.GetIcons(Current!)?.Count!=1)
            throw new InvalidOperationException("Expected one tray icon and no taskbar entry");
        if(!OperatingSystem.IsWindows())return;
        var hwnd=window.TryGetPlatformHandle()!.Handle;
        long ex=GetStyle(hwnd,-20);
        var owner=GetWindow(hwnd,4);
        Console.WriteLine($"{window.GetType().Name} ex={ex:X} owned={owner!=0}");
        if((ex & 0x40000)!=0 || ((ex & 0x80)==0 && owner==0))
            throw new InvalidOperationException("Unexpected Windows taskbar style");
    }
    static void CheckCalls(int expected)
    {
        if(codex.Calls!=expected || agy.Calls!=expected)
            throw new InvalidOperationException($"Expected {expected} requests per provider, got {codex.Calls} / {agy.Calls}");
    }
    static void Click(Window w,string name) => w.GetVisualDescendants().OfType<Button>()
        .Single(b=>b.Name==name).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    static async Task Exercise(PetWindow pet,MonitorViewModel vm,IClassicDesktopStyleApplicationLifetime app)
    {
        CheckTrayOnly(pet);
        CheckCalls(0);
        var now=DateTimeOffset.UtcNow;
        QuotaWindow Window(string group,string key,int minutes,double remaining)=>new("antigravity",group,group,key,
            minutes==300?"5h":"Weekly",minutes,remaining,now.AddMinutes(minutes),now,QuotaStatus.Available);
        codex.Sample=new("codex",now,"Fixture",new Dictionary<string,MetricValue>()){
            QueryStatus=QuotaStatus.Available,Windows=[new("codex","codex","Codex","primary","Weekly",10080,100,now.AddDays(7),now,QuotaStatus.Available)]};
        agy.Sample=new("antigravity",now,"Fixture",new Dictionary<string,MetricValue>()){
            QueryStatus=QuotaStatus.Available,Windows=[Window("Gemini Models","gemini-5h",300,60),Window("Gemini Models","gemini-weekly",10080,40),
            Window("Claude and GPT models","3p-5h",300,100),Window("Claude and GPT models","3p-weekly",10080,16.8)]};
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var hover=typeof(PetWindow).GetMethod("OnPetPointer",flags)!;
        hover.Invoke(pet,[true]);
        await Task.Delay(800);
        var panel=app.Windows.OfType<DashboardWindow>().Single();
        CheckTrayOnly(panel);
        CheckCalls(0);
        Capture(panel,"before-refresh");
        Click(panel,"RefreshQuota");
        await Task.Delay(1300);
        CheckCalls(1);
        if(panel.GetVisualDescendants().OfType<QuotaGaugeView>().Count()!=2) throw new InvalidOperationException("Expected exactly two gauges");
        Capture(panel,"hover");
        hover.Invoke(pet,[false]);
        await Task.Delay(750);
        hover.Invoke(pet,[true]);
        await Task.Delay(500);
        CheckCalls(1);
        hover.Invoke(pet,[false]);
        hover.Invoke(pet,[true]);
        Click(panel,"QueryTraffic");
        var settings=app.Windows.OfType<SettingsWindow>().Single();
        await Task.Delay(750);
        Click(settings,"QueryApps");
        await Task.Delay(750);
        var traffic=await vm.Traffic.QueryAsync();
        Console.WriteLine($"Traffic mode {traffic.Mode}, rows {traffic.Apps.Length}, proxy known {traffic.HasProxy}, error {traffic.Error}");
        if(traffic.Mode is TrafficMode.Unavailable or TrafficMode.Starting || !vm.Metrics.ContainsKey("network.total"))
            throw new InvalidOperationException("Traffic query unavailable");
        CheckCalls(1);
        Capture(settings,"traffic");
        if(Environment.GetCommandLineArgs().Contains("--network"))
        {
            var test=settings.GetVisualDescendants().OfType<Button>().Single(b=>b.Name=="TestSpeed");
            var lookup=settings.GetVisualDescendants().OfType<Button>().Single(b=>b.Name=="PublicIP");
            Click(settings,"PublicIP");
            Click(settings,"TestSpeed");
            for(int i=0;i<270 && (!test.IsEnabled||!lookup.IsEnabled);i++)await Task.Delay(250);
            await Task.Delay(300);
            var labels=settings.GetVisualDescendants().OfType<TextBlock>().Select(t=>t.Text??"").ToArray();
            if(labels.Count(l=>l.EndsWith(" Mbps"))!=2 || !labels.Any(l=>l.EndsWith(" ms")) ||
                !labels.Any(l=>l.Contains("公网出口 IP")||l=="Public IP"))
                throw new InvalidOperationException("Missing speed or public IP results");
            Console.WriteLine("Both rates, latency and public IP shown. Address omitted.");
            settings.Width=640;
            settings.Height=500;
            await Task.Delay(500);
            Capture(settings,"small-traffic");
            CheckCalls(1);
        }
        hover.Invoke(pet,[false]);
        CheckTrayOnly(settings);
        settings.Width=1120;
        settings.Height=1080;
        foreach(var name in new[]{"AI","Widgets","Pets"})
        {
            typeof(SettingsWindow).GetMethod("ShowPage",flags)!.Invoke(settings,[name]);
            await Task.Delay(600);
            if(name=="Pets")
            {
                var editor=vm.PetEditor;
                for(int i=0;i<100 && editor.IsBusy;i++)await Task.Delay(100);
                if(!editor.LastOperationSucceeded || editor.Pets.Count(p=>p.IsReadOnly)!=3)
                    throw new InvalidOperationException("Missing bundled pets: "+editor.Status);
                foreach(var key in new[]{"aozaki-aoko-edge","ryoma-echizen"})
                {
                    var entry=editor.Pets.Single(p=>p.Id==key);
                    await editor.SelectPetAsync(entry.Directory);
                    await editor.ActivateAsync();
                    editor.SelectAction("Hidden");
                    await Task.Delay(850);
                    if(editor.ActiveDirectory!=entry.Directory || editor.Issues.Count!=0 || editor.SelectedAction!="Hidden")
                        throw new InvalidOperationException("Failed to switch to "+key);
                    Capture(settings,key);
                }
                Console.WriteLine("Both included pets selected and activated, Hidden preview selected");
            }
            Capture(settings,name);
            if(name=="AI")
            {
                CheckCalls(1);
                Click(settings,"RefreshAllQuotas");
                await Task.Delay(300);
                CheckCalls(2);
            }
        }
        Console.WriteLine("Native ring checks passed");
        settings.Close();
        pet.Hide();
        await Task.Delay(1000);
        pet.Show();
        CheckTrayOnly(pet);
        CheckCalls(2);
        Console.WriteLine("Startup and hover 0, dashboard click 1, AI click 2. No automatic queries.");
    }
}
