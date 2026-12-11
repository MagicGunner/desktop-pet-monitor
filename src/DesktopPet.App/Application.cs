using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DesktopPet.App;
public sealed class PetApplication : Application
{
    IHost? host;
    public override void Initialize() { Styles.Add(new FluentTheme()); RequestedThemeVariant=Avalonia.Styling.ThemeVariant.Dark; }
    public override void OnFrameworkInitializationCompleted()
    {
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            host=Host.CreateDefaultBuilder().ConfigureServices(s=>{
                s.AddSingleton<SettingsStore>(); s.AddSingleton<PetLibrary>(); s.AddSingleton<ISystemMetrics,SystemMetrics>();
                s.AddSingleton(sp=>sp.GetRequiredService<SettingsStore>().Load());
                s.AddSingleton<IAiUsageProvider>(sp=>new CodexUsageProvider(()=>sp.GetRequiredService<AppSettings>().CodexPath));
                s.AddSingleton<IAiUsageProvider>(sp=>new AntigravityUsageProvider(()=>sp.GetRequiredService<AppSettings>().AntigravityPath));
                s.AddSingleton<MonitorViewModel>();s.AddSingleton<PetWindow>();
            }).Build();
            desktop.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            desktop.MainWindow=host.Services.GetRequiredService<PetWindow>();
            if(desktop.Args?.Contains("--smoke-ui")==true)
                desktop.MainWindow.Opened+=(_,_)=>Avalonia.Threading.DispatcherTimer.RunOnce(()=>desktop.Shutdown(((PetWindow)desktop.MainWindow).HasLoadedPet?0:2),TimeSpan.FromSeconds(3));
            else if(desktop.Args?.Contains("--settings")==true)
                desktop.MainWindow.Opened+=(_,_)=>Avalonia.Threading.DispatcherTimer.RunOnce(()=>((PetWindow)desktop.MainWindow).OpenSettings(),TimeSpan.FromMilliseconds(100));
            if(Environment.GetEnvironmentVariable("DESKTOPPET_PERFORMANCE_CSV") is {Length:>0} performanceFile)
            {
                var window=(PetWindow)desktop.MainWindow;
                var timer=new Avalonia.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};
                var clock=System.Diagnostics.Stopwatch.StartNew();
                long previousFrames=0;
                var previousTime=TimeSpan.Zero;
                File.WriteAllText(performanceFile,"Seconds,DisplayedFps,ManagedBytes,AllocatedBytes,Gen0,Gen1,Gen2\n");
                timer.Tick+=(_,_)=>{
                    var elapsed=clock.Elapsed;
                    var fps=(window.PresentedFrames-previousFrames)/(elapsed-previousTime).TotalSeconds;
                    File.AppendAllText(performanceFile,FormattableString.Invariant(
                        $"{elapsed.TotalSeconds:F2},{fps:F2},{GC.GetTotalMemory(false)},{GC.GetTotalAllocatedBytes(false)},{GC.CollectionCount(0)},{GC.CollectionCount(1)},{GC.CollectionCount(2)}\n"));
                    previousTime=elapsed;
                    previousFrames=window.PresentedFrames;
                };
                window.Opened+=(_,_)=>timer.Start();
                desktop.Exit+=(_,_)=>timer.Stop();
            }
            desktop.Exit+=(_,_)=>host.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
