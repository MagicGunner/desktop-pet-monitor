using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DesktopPet.App;
internal static class Program
{
    [STAThread]
    public static void Run(string[] args) => AppBuilder.Configure<PetApplication>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
}
public sealed class PetApplication : Application
{
    private IHost? host;
    public override void Initialize() { Styles.Add(new FluentTheme()); RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark; }
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            host = Host.CreateDefaultBuilder().ConfigureServices(s => s.AddSingleton<PetWindow>()).Build();
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.MainWindow = host.Services.GetRequiredService<PetWindow>();
            desktop.Exit += (_, _) => host.Dispose();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
public sealed class PetWindow : Window
{
    public PetWindow()
    {
        Title = "DesktopPet Monitor"; Width = 280; Height = 260;
        WindowDecorations = WindowDecorations.None; Background = Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent]; Topmost = true;
        var menu = new NativeMenu();
        var show = new NativeMenuItem("显示 / Show"); show.Click += (_, _) => Show(); menu.Add(show);
        var exit = new NativeMenuItem("退出 / Exit"); exit.Click += (_, _) => (Application.Current!.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown(); menu.Add(exit);
        var icon = new TrayIcon { ToolTipText = "DesktopPet Monitor", Menu = menu };
        using var stream = new MemoryStream(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jRZkAAAAASUVORK5CYII="));
        icon.Icon = new WindowIcon(stream); TrayIcon.SetIcons(Application.Current!, [icon]);
        Content = new Border { Background = new SolidColorBrush(Color.Parse("#E622293A")), CornerRadius = new CornerRadius(22), Padding = new Thickness(24), Child = new TextBlock { Text = "DesktopPet Monitor\n●  P1 ready\n拖动窗口 · 托盘退出", FontSize = 20 } };
        PointerPressed += (_, e) => { if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) BeginMoveDrag(e); };
    }
}

