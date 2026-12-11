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
        if(!File.Exists(path)) {var defaults=new AppSettings();Normalize(defaults);return defaults;}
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
        s.Fps=Math.Clamp(s.Fps,1,60); s.SampleSeconds=Math.Clamp(s.SampleSeconds,1,60); s.AiSeconds=Math.Clamp(s.AiSeconds,30,3600);
        s.SleepAfterSeconds=Math.Clamp(s.SleepAfterSeconds,10,86400);
        s.Widgets??=[]; s.Presets??=[]; s.Rules??=[];
        s.Widgets.RemoveAll(w=>w is null);s.Rules.RemoveAll(r=>r is null);
        var ids=new HashSet<string>();foreach(var w in s.Widgets){if(string.IsNullOrWhiteSpace(w.Id)||!ids.Add(w.Id)){w.Id=Guid.NewGuid().ToString("N");ids.Add(w.Id);}w.Metric??="cpu";w.Name??="Metric";w.Color??="#7BD3CF";w.Format??="0.0";}
        s.QuietStart=Math.Clamp(s.QuietStart,0,23);s.QuietEnd=Math.Clamp(s.QuietEnd,0,23);
        if(s.AntigravityPath=="agy")
        {
            var installed=OperatingSystem.IsWindows()?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"agy","bin","agy.exe"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".local","bin","agy");
            if(File.Exists(installed))s.AntigravityPath=installed;
        }
        foreach(var w in s.Widgets) { w.FontSize=Math.Clamp(w.FontSize,10,48); w.Width=Math.Clamp(w.Width,120,600);w.Height=double.IsFinite(w.Height)?Math.Clamp(w.Height,48,300):72; w.RefreshSeconds=Math.Clamp(w.RefreshSeconds,1,3600); }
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
    public static PetManifest Read(string directory)
    {
        var path=Path.Combine(directory,"pet.json");
        var m=File.Exists(path)?JsonSerializer.Deserialize<PetManifest>(File.ReadAllText(path),SettingsStore.Json)??new():new PetManifest{Name=Path.GetFileName(directory)};
        if(!File.Exists(path))
        {
            foreach(var state in Enum.GetNames<PetState>())
            {
                var sub=Directory.GetDirectories(directory).FirstOrDefault(d=>Path.GetFileName(d).Equals(state,StringComparison.OrdinalIgnoreCase));
                var files=Directory.GetFiles(sub??directory,"*.png").Order(StringComparer.OrdinalIgnoreCase).Select(f=>Path.GetRelativePath(directory,f)).ToList();
                if(files.Count>0) m.Actions[state]=new(){Frames=files};
            }
        }
        if(m.Actions is null || m.Actions.Count==0) throw new InvalidDataException("No PNG frames / 未找到 PNG 帧");
        if(m.Actions.Any(a=>a.Value is null||a.Value.Frames is null)||m.Actions.Sum(a=>a.Value.Frames.Count)>512) throw new InvalidDataException("Maximum 512 valid frames per pet.");
        foreach(var a in m.Actions.Values)
        {
            a.Fps=double.IsFinite(a.Fps)?Math.Clamp(a.Fps,1,60):8;
            foreach(var f in a.Frames) { var full=SafePath(directory,f); if(!f.EndsWith(".png",StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Use PNG sequences."); if(File.Exists(full)&&new FileInfo(full).Length>8*1024*1024) throw new InvalidDataException("Frame exceeds 8 MB."); }
        }
        m.Width=double.IsFinite(m.Width)?Math.Clamp(m.Width,32,512):180; m.Height=double.IsFinite(m.Height)?Math.Clamp(m.Height,32,512):180;
        m.OffsetX=double.IsFinite(m.OffsetX)?Math.Clamp(m.OffsetX,-256,256):0;m.OffsetY=double.IsFinite(m.OffsetY)?Math.Clamp(m.OffsetY,-256,256):0;
        return m;
    }
    public string Import(string source)
    {
        var m=Read(source);
        if(m.Actions.Values.SelectMany(a=>a.Frames).Distinct().Select(f=>SafePath(source,f)).Where(File.Exists).Sum(f=>new FileInfo(f).Length)>256L*1024*1024)throw new InvalidDataException("Pet pack exceeds 256 MB.");
        var dest=Path.Combine(store.Pets,Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dest);
        try
        {
            foreach(var f in m.Actions.Values.SelectMany(a=>a.Frames).Distinct())
            {
                var src=SafePath(source,f); if(!File.Exists(src)) continue;
                var dst=SafePath(dest,f); Directory.CreateDirectory(Path.GetDirectoryName(dst)!); File.Copy(src,dst);
            }
            File.WriteAllText(Path.Combine(dest,"pet.json"),JsonSerializer.Serialize(m,SettingsStore.Json)); return dest;
        }
        catch { Directory.Delete(dest,true); throw; }
    }
    public IEnumerable<string> List() => Directory.GetDirectories(store.Pets).Where(d=>File.Exists(Path.Combine(d,"pet.json")));
    public void Remove(string path)
    {
        if(!List().Contains(path)) throw new InvalidOperationException("Only imported pets may be deleted.");
        Directory.Delete(path,true);
    }
}
