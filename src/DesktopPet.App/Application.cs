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
            desktop.Exit+=(_,_)=>host.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
