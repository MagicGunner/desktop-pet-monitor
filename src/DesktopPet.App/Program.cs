using Avalonia;
namespace DesktopPet.App;
internal static class EntryPoint
{
    [STAThread]
    public static void Main(string[] args)
    {
        if(args.FirstOrDefault()=="--traffic-helper")
        {
            Environment.ExitCode=DesktopPet.Infrastructure.TrafficMonitor.RunHelper(args);
            return;
        }
        if(args.Contains("--self-test"))
        {
            var sampler=new DesktopPet.Infrastructure.SystemMetrics();sampler.SampleAsync(CancellationToken.None).GetAwaiter().GetResult();Thread.Sleep(300);
            var sample=sampler.SampleAsync(CancellationToken.None).GetAwaiter().GetResult();
            if(sample["cpu"].Value is null||sample["memory"].Value is null)Environment.Exit(2);
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(sample));return;
        }
        if(args.Contains("--probe-codex"))
        {
            var path=args.SkipWhile(x=>x!="--probe-codex").Skip(1).FirstOrDefault()??"codex";
            var result=new DesktopPet.Infrastructure.CodexUsageProvider(()=>path).GetUsageAsync(CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(result));return;
        }
        if(args.Contains("--probe-antigravity"))
        {
            var path=args.SkipWhile(x=>x!="--probe-antigravity").Skip(1).FirstOrDefault()??"agy";
            var result=new DesktopPet.Infrastructure.AntigravityUsageProvider(()=>path).GetUsageAsync(CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(result));return;
        }
        AppBuilder.Configure<PetApplication>().UsePlatformDetect().LogToTrace().StartWithClassicDesktopLifetime(args);
    }
}
