using Avalonia;
namespace DesktopPet.App;
internal static class EntryPoint
{
    [STAThread]
    public static void Main(string[] args) => AppBuilder.Configure<PetApplication>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
}
