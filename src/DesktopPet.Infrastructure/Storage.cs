using System.Text.Json;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;
public sealed class SettingsStore
{
    public static readonly JsonSerializerOptions Json = new() { WriteIndented=true,PropertyNameCaseInsensitive=true };
    public string Root { get; }
    public string Pets => Path.Combine(Root,"pets");
    public SettingsStore(string? root=null)
    {
        Root=root??Environment.GetEnvironmentVariable("DESKTOPPET_DATA_DIR")??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"DesktopPetMonitor");
        Directory.CreateDirectory(Pets);
    }
    public AppSettings Load()
    {
        var path=Path.Combine(Root,"settings.json");
        if(!File.Exists(path)) {var defaults=new AppSettings{TaskbarItems=TaskbarLayout.Defaults()};Normalize(defaults);return defaults;}
        try { var s=JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path),Json)??new(); Normalize(s); return s; }
        catch(Exception e) when(e is JsonException or IOException) { Log("Settings load: "+e.GetType().Name); File.Copy(path,path+".invalid",true); return new(); }
    }
    public void Save(AppSettings s)
    {
        Normalize(s);
        var path=Path.Combine(Root,"settings.json");
        File.WriteAllText(path+".tmp",JsonSerializer.Serialize(s,Json));
        File.Move(path+".tmp",path,true);
    }
    public static void Normalize(AppSettings s)
    {
        s.Scale=double.IsFinite(s.Scale)?Math.Clamp(s.Scale,.25,3):1;
        s.Opacity=double.IsFinite(s.Opacity)?Math.Clamp(s.Opacity,.2,1):1;
        s.Speed=double.IsFinite(s.Speed)?Math.Clamp(s.Speed,.1,4):1;
        s.Fps=Math.Clamp(s.Fps,1,60); s.SampleSeconds=Math.Clamp(s.SampleSeconds,1,60);
        s.SleepAfterSeconds=Math.Clamp(s.SleepAfterSeconds,10,86400);
        s.DockAfterSeconds=Math.Clamp(s.DockAfterSeconds,5,86400);
        s.DockPositionPercent=Math.Clamp(s.DockPositionPercent,0,100);
        s.DockSizePercent=Math.Clamp(s.DockSizePercent,25,90);
        s.TaskbarPositionPercent=Math.Clamp(s.TaskbarPositionPercent,0,100);
        TaskbarLayout.Normalize(s);
        if(string.IsNullOrWhiteSpace(s.TaskbarAction))s.TaskbarAction="Idle";
        if(!Enum.IsDefined(s.DockEdge))s.DockEdge=DockEdge.Bottom;
        s.PanelHideMilliseconds=Math.Clamp(s.PanelHideMilliseconds,100,5000);
        s.PanelWidth=Math.Clamp(s.PanelWidth,240,380);
        s.Widgets??=[]; s.Presets??=[]; s.Rules??=[];
        s.Widgets.RemoveAll(w=>w is null);s.Rules.RemoveAll(r=>r is null);
        var ids=new HashSet<string>();foreach(var w in s.Widgets){if(string.IsNullOrWhiteSpace(w.Id)||!ids.Add(w.Id)){w.Id=Guid.NewGuid().ToString("N");ids.Add(w.Id);}w.Metric??="cpu";w.Name??="Metric";w.Color??="#7BD3CF";w.Format??="0.0";}
        s.QuietStart=Math.Clamp(s.QuietStart,0,23);s.QuietEnd=Math.Clamp(s.QuietEnd,0,23);
        if(s.AntigravityPath=="agy")
        {
            var installed=OperatingSystem.IsWindows()?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"agy","bin","agy.exe"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local","bin","agy");
            if(File.Exists(installed))s.AntigravityPath=installed;
        }
        foreach(var w in s.Widgets)
        {
            w.FontSize=double.IsFinite(w.FontSize)?Math.Clamp(w.FontSize,10,48):14;
            w.Width=double.IsFinite(w.Width)?Math.Clamp(w.Width,120,600):220;
            w.Height=double.IsFinite(w.Height)?Math.Clamp(w.Height,48,300):72;
            w.RefreshSeconds=Math.Clamp(w.RefreshSeconds,1,3600);
            w.GaugeSize=double.IsFinite(w.GaugeSize)?Math.Clamp(w.GaugeSize,64,220):132;
            w.GaugeThickness=double.IsFinite(w.GaugeThickness)?Math.Clamp(w.GaugeThickness,3,24):9;
            w.WarningThreshold=double.IsFinite(w.WarningThreshold)?Math.Clamp(w.WarningThreshold,0,100):10;
            QuotaWidgets.Upgrade(w);
        }
    }
    public void Log(string message)
    {
        try { var p=Path.Combine(Root,"diagnostic.log"); if(File.Exists(p)&&new FileInfo(p).Length>1024*1024) File.Move(p,p+".1",true); File.AppendAllText(p,$"{DateTimeOffset.Now:O} {message}\n"); } catch(IOException) { }
    }
}
public sealed class PetLibrary(SettingsStore store)
{
    public static string SafePath(string root,string relative)
    {
        var prefix=Path.GetFullPath(root)+Path.DirectorySeparatorChar;
        var path=Path.GetFullPath(Path.Combine(root,relative));
        if(Path.IsPathRooted(relative)||!path.StartsWith(prefix,OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal)) throw new InvalidDataException("Resource path escapes pet directory.");
        var item=new FileInfo(path);
        for(FileSystemInfo? p=item;p!=null && p.FullName.TrimEnd(Path.DirectorySeparatorChar)!=root.TrimEnd(Path.DirectorySeparatorChar);p=(p as FileInfo)?.Directory??(p as DirectoryInfo)?.Parent)
            if(p.Exists && (p.Attributes&FileAttributes.ReparsePoint)!=0) throw new InvalidDataException("Linked resources are not supported.");
        return path;
    }
    public static PetManifest Read(string directory) => PetManifestCodec.Read(directory);
    public string Import(string source) => new PetResourceService(store).ImportFolderAsync(source).GetAwaiter().GetResult().Directory;
    public IEnumerable<string> List() => Directory.GetDirectories(store.Pets).Where(d=>!Path.GetFileName(d).StartsWith('.')&&File.Exists(Path.Combine(d,"pet.json")));
    public void Remove(string path) => new PetResourceService(store).DeleteAsync(path).GetAwaiter().GetResult();
}
