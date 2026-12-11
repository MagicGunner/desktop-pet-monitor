using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DesktopPet.Core;

namespace DesktopPet.Infrastructure;
public static class PetManifestCodec
{
    public static PetManifest Read(string directory)
    {
        directory=Path.GetFullPath(directory);var file=Path.Combine(directory,"pet.json");PetManifest manifest;
        if(File.Exists(file))
        {
            PetLibrary.SafePath(directory,"pet.json");
            if(new FileInfo(file).Length>1024*1024)throw new InvalidDataException("pet.json exceeds 1 MB");
            using var doc=JsonDocument.Parse(File.ReadAllText(file));
            if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("pet.json must be a JSON object");
            manifest=JsonSerializer.Deserialize<PetManifest>(doc.RootElement,SettingsStore.Json)??throw new InvalidDataException("Empty manifest");
            if(!doc.RootElement.EnumerateObject().Any(p=>p.Name.Equals("Id",StringComparison.OrdinalIgnoreCase)))
                manifest.Id=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(directory))).ToLowerInvariant()[..32];
            foreach(var p in doc.RootElement.EnumerateObject().Where(p=>p.Name.Equals("actions",StringComparison.OrdinalIgnoreCase)))
                foreach(var action in p.Value.ValueKind==JsonValueKind.Object?p.Value.EnumerateObject():throw new InvalidDataException("Actions must be a JSON object"))
                {
                    var spec=manifest.Actions?.GetValueOrDefault(action.Name);if(spec is null)continue;
                    if(action.Value.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Action must be a JSON object");
                    bool Has(string key)=>action.Value.EnumerateObject().Any(x=>x.Name.Equals(key,StringComparison.OrdinalIgnoreCase));
                    if(!Has("fps"))spec.Fps=manifest.DefaultFps;
                    if(!Has("priority"))spec.Priority=DefaultPriority(action.Name);
                }
        }
        else
        {
            manifest=new(){Name=Path.GetFileName(directory)};
            foreach(var sub in Directory.GetDirectories(directory).Order(NaturalFileComparer.Instance))
            {
                var files=PngFiles(sub).Select(f=>Path.GetRelativePath(directory,f)).ToList();if(files.Count==0)continue;
                var action=CanonicalAction(Path.GetFileName(sub));manifest.Actions[action]=new(){Frames=files,FrameDirectory=Path.GetFileName(sub),Priority=DefaultPriority(action)};
            }
            var rootFrames=PngFiles(directory).Select(Path.GetFileName).OfType<string>().ToList();
            if(rootFrames.Count>0&&!manifest.Actions.ContainsKey("Idle"))manifest.Actions["Idle"]=new(){Frames=rootFrames,Priority=0};
        }
        Validate(manifest);
        foreach(var spec in manifest.Actions!.Values)
        {
            if(spec.Frames.Count==0&&!string.IsNullOrEmpty(spec.FrameDirectory))
            {
                var sub=PetLibrary.SafePath(directory,spec.FrameDirectory);
                if(Directory.Exists(sub))spec.Frames=PngFiles(sub).Select(f=>Path.GetRelativePath(directory,f)).ToList();
            }
            foreach(var frame in spec.Frames!)ValidateFramePath(directory,frame);
        }
        if(manifest.Actions.Values.Sum(a=>a.Frames.Count)>512)throw new InvalidDataException("Maximum 512 frame references per character");
        return manifest;
    }
    public static IEnumerable<string> PngFiles(string directory)=>Directory.GetFiles(directory).Where(f=>Path.GetExtension(f).Equals(".png",StringComparison.OrdinalIgnoreCase)).Order(NaturalFileComparer.Instance);
    public static string CanonicalAction(string action)=>Enum.TryParse<PetState>(action,true,out var state)?state.ToString():action;
    public static int DefaultPriority(string state)=>CanonicalAction(state) switch {"Warning"=>100,"Happy"=>70,"Interaction"=>60,"Working"=>40,"Thinking"=>30,"Walk"=>20,"Sleep"=>5,_=>0};
    public static void Validate(PetManifest m)
    {
        if(m.SchemaVersion is <1 or >2)throw new InvalidDataException("Unsupported pet.json schema version");m.SchemaVersion=2;
        if(string.IsNullOrWhiteSpace(m.Id)||m.Id.Length>128||string.IsNullOrWhiteSpace(m.Name)||m.Name.Length>200)throw new InvalidDataException("Character ID/name is required (maximum 128/200 characters)");
        if(string.IsNullOrWhiteSpace(m.ResourceVersion)||m.ResourceVersion.Length>80)throw new InvalidDataException("Resource version is required (maximum 80 characters)");
        if(m.Actions is null||m.Actions.Count==0||m.Actions.Count>64)throw new InvalidDataException("A character requires 1–64 actions");
        var canonical=new Dictionary<string,AnimationSpec>(StringComparer.OrdinalIgnoreCase);
        foreach(var (name,a) in m.Actions)
        {
            if(string.IsNullOrWhiteSpace(name)||name.Length>80||a is null||a.Frames is null)throw new InvalidDataException("Invalid action or frames");
            if(!canonical.TryAdd(CanonicalAction(name),a))throw new InvalidDataException("Duplicate action names differing only in case");
            ValidateNumber(a.Fps,1,60,"FPS");ValidateNumber(a.Speed,.1,4,"Speed");ValidateNumber(a.Scale,.1,4,"Scale");
            ValidateNumber(a.OffsetX,-2048,2048,"Offset X");ValidateNumber(a.OffsetY,-2048,2048,"Offset Y");
            if(a.Priority is <0 or >1000)throw new InvalidDataException("Priority must be 0–1000");
        }
        m.Actions=canonical;m.DefaultState=CanonicalAction(m.DefaultState??"Idle");m.FallbackState=CanonicalAction(m.FallbackState??"Idle");
        ValidateNumber(m.DefaultFps,1,60,"Default FPS");ValidateNumber(m.DefaultScale,.1,4,"Default scale");
        ValidateNumber(m.Width,1,4096,"Canvas width");ValidateNumber(m.Height,1,4096,"Canvas height");
        ValidateNumber(m.OffsetX,-2048,2048,"Offset X");ValidateNumber(m.OffsetY,-2048,2048,"Offset Y");
    }
    static void ValidateNumber(double value,double min,double max,string label){if(!double.IsFinite(value)||value<min||value>max)throw new InvalidDataException($"{label} must be {min}–{max}");}
    public static string ValidateFramePath(string directory,string frame)
    {
        if(string.IsNullOrWhiteSpace(frame)||!frame.EndsWith(".png",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Only PNG frames are supported");
        var file=PetLibrary.SafePath(directory,frame);if(File.Exists(file)&&new FileInfo(file).Length>8*1024*1024)throw new InvalidDataException("Frame exceeds 8 MB: "+frame);return file;
    }
}
