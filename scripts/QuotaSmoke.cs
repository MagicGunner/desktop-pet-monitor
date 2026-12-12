#:project ../src/DesktopPet.App/DesktopPet.App.csproj
#:property PublishAot=false
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DesktopPet.App;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using System.Reflection;

sealed class QuotaSmoke : Application
{
    static string output="";
    [STAThread] public static int Main(string[] args)
    {
        output=Path.GetFullPath(args[0]);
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

        var vm=new MonitorViewModel(store,new PetLibrary(store),new SystemMetrics(),settings,[]);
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
    static async Task Exercise(PetWindow pet,MonitorViewModel vm,IClassicDesktopStyleApplicationLifetime app)
    {
        var now=DateTimeOffset.UtcNow;
        QuotaWindow Window(string group,string key,int minutes,double remaining)=>new("antigravity",group,group,key,
            minutes==300?"5h":"Weekly",minutes,remaining,now.AddMinutes(minutes),now,QuotaStatus.Available);
        vm.AiSnapshots["codex"]=new("codex",now,"Fixture",new Dictionary<string,MetricValue>()){
            QueryStatus=QuotaStatus.Available,Windows=[new("codex","codex","Codex","primary","Weekly",10080,100,now.AddDays(7),now,QuotaStatus.Available)]};
        vm.AiSnapshots["antigravity"]=new("antigravity",now,"Fixture",new Dictionary<string,MetricValue>()){
            QueryStatus=QuotaStatus.Available,Windows=[Window("Gemini Models","gemini-5h",300,60),Window("Gemini Models","gemini-weekly",10080,40),
            Window("Claude and GPT models","3p-5h",300,100),Window("Claude and GPT models","3p-weekly",10080,16.8)]};
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        var hover=typeof(PetWindow).GetMethod("OnPetPointer",flags)!;
        hover.Invoke(pet,[true]);
        await Task.Delay(800);
        var panel=app.Windows.OfType<DashboardWindow>().Single();
        if(panel.GetVisualDescendants().OfType<QuotaGaugeView>().Count()!=2) throw new InvalidOperationException("Expected exactly two gauges");
        Capture(panel,"hover");
        hover.Invoke(pet,[false]);
        await Task.Delay(750);
        pet.OpenSettings();
        var settings=app.Windows.OfType<SettingsWindow>().Single();
        settings.Width=1120;
        settings.Height=1080;
        foreach(var name in new[]{"AI","Widgets"})
        {
            typeof(SettingsWindow).GetMethod("ShowPage",flags)!.Invoke(settings,[name]);
            await Task.Delay(600);
            Capture(settings,name);
        }
        Console.WriteLine("Native ring checks passed");
        settings.Close();
    }
}
