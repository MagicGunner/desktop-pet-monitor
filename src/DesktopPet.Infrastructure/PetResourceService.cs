using System.IO.Compression;
using System.Text.Json;
using DesktopPet.Core;
using SkiaSharp;

namespace DesktopPet.Infrastructure;
public sealed class PetResourceService(SettingsStore store) : IPetResourceService
{
    const long MaxBytes=256L*1024*1024;
    readonly SemaphoreSlim writes=new(1,1);
    public Task<PetResource> LoadAsync(string directory,CancellationToken token=default)=>Task.Run(()=>Load(directory,token),token);
    public Task<IReadOnlyList<PetSummary>> ListAsync(CancellationToken token=default)=>Task.Run<IReadOnlyList<PetSummary>>(()=>{
        var list=new List<PetSummary>();
        foreach(var dir in Directory.GetDirectories(store.Pets).Where(d=>!Path.GetFileName(d).StartsWith('.')))
        {
            token.ThrowIfCancellationRequested();try{var m=PetManifestCodec.Read(dir);var thumbnail=m.Actions.Values.SelectMany(a=>a.Frames).Select(f=>PetLibrary.SafePath(dir,f)).FirstOrDefault(File.Exists);list.Add(new(dir,m.Id,m.Name,m.Actions.Count,thumbnail));}catch(Exception e) when(e is IOException or InvalidDataException or JsonException or ArgumentException or InvalidOperationException){store.Log("Library entry: "+e.GetType().Name);}
        }
        return list;
    },token);
    public Task<PetResource> ImportFolderAsync(string folder,CancellationToken token=default)=>Write(()=>ImportFolder(folder,token),token);
    PetResource ImportFolder(string folder,CancellationToken token)
    {
        var resource=Load(folder,token);var m=resource.Manifest;m.Id=Guid.NewGuid().ToString("N");
        return CommitNew(m,resource,token);
    }
    PetResource CommitNew(PetManifest m,PetResource source,CancellationToken token)
    {
        var stage=Path.Combine(store.Pets,".stage-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        var destination=Path.Combine(store.Pets,m.Id);
        try
        {
            long total=0;
            foreach(var pair in m.Actions)
            {
                var valid=source.Frames.GetValueOrDefault(pair.Key)??[];pair.Value.Frames=[];
                var actionDir="frames/"+Guid.NewGuid().ToString("N");pair.Value.FrameDirectory=actionDir;
                // Held poses repeat frame references. Keep their timing without copying or decoding duplicates.
                var copied=new Dictionary<string,string>(StringComparer.Ordinal);
                for(int i=0;i<valid.Count;i++)
                {
                    token.ThrowIfCancellationRequested();
                    if(copied.TryGetValue(valid[i].Path,out var existing)){pair.Value.Frames.Add(existing);continue;}
                    var relative=$"{actionDir}/{i+1:0000}.png";var target=PetLibrary.SafePath(stage,relative);Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    var original=PetLibrary.SafePath(source.Directory,valid[i].Path);total+=new FileInfo(original).Length;if(total>MaxBytes)throw new InvalidDataException("Character exceeds 256 MB");
                    File.Copy(original,target);pair.Value.Frames.Add(relative);
                    copied.Add(valid[i].Path,relative);
                }
            }
            WriteManifest(stage,m);token.ThrowIfCancellationRequested();Directory.Move(stage,destination);
            var result=Load(destination,token);return result with {Issues=source.Issues.Concat(result.Issues).Distinct().ToArray()};
        }
        catch{if(Directory.Exists(stage))Directory.Delete(stage,true);throw;}
    }
    public Task<PetResource> ImportFramesAsync(IEnumerable<string> files,string name,string action="Idle",CancellationToken token=default)
    {
        var inputs=files.ToArray();return Write(()=>{
            var stage=StageFiles(inputs,token);try{var m=new PetManifest{Name=name,DefaultState=PetManifestCodec.CanonicalAction(action),Actions=new(){[PetManifestCodec.CanonicalAction(action)]=new(){Frames=PetManifestCodec.PngFiles(stage).Select(Path.GetFileName).OfType<string>().ToList(),Priority=PetManifestCodec.DefaultPriority(action)}}};
                WriteManifest(stage,m);var loaded=Load(stage,token);var first=loaded.Frames.Values.SelectMany(f=>f).First();m.Width=first.Width;m.Height=first.Height;loaded=loaded with {Manifest=m};return CommitNew(m,loaded,token);
            }finally{Directory.Delete(stage,true);}
        },token);
    }
    public Task<PetResource> ReplaceActionAsync(string directory,string action,IEnumerable<string> files,CancellationToken token=default)
    {
        var inputs=files.ToArray();return Write(()=>{
            Own(directory);var current=PetManifestCodec.Read(directory);action=PetManifestCodec.CanonicalAction(action);
            var stage=StageFiles(inputs,token);
            try
            {
                var m=new PetManifest{Actions=new(){[action]=new(){Frames=PetManifestCodec.PngFiles(stage).Select(Path.GetFileName).OfType<string>().ToList()}}};WriteManifest(stage,m);
                var inspected=Load(stage,token);var valid=inspected.Frames[action];
                var relative="frames/"+Guid.NewGuid().ToString("N");var dest=PetLibrary.SafePath(directory,relative);Directory.CreateDirectory(dest);
                try
                {
                    var spec=current.Actions.GetValueOrDefault(action)??new(){Fps=current.DefaultFps,Priority=PetManifestCodec.DefaultPriority(action)};
                    spec.Frames=[];spec.FrameDirectory=relative;
                    for(int i=0;i<valid.Count;i++){token.ThrowIfCancellationRequested();var target=$"{relative}/{i+1:0000}.png";File.Copy(PetLibrary.SafePath(stage,valid[i].Path),PetLibrary.SafePath(directory,target));spec.Frames.Add(target);}
                    current.Actions[action]=spec;ValidateBudget(directory,current);WriteManifest(directory,current);
                }catch{Directory.Delete(dest,true);throw;}
                var result=Load(directory,token);return result with{Issues=inspected.Issues.Concat(result.Issues).Distinct().ToArray()};
            }finally{Directory.Delete(stage,true);}
        },token);
    }
    public Task<PetResource> SaveAsync(string directory,PetManifest manifest,CancellationToken token=default)
    {
        var copy=JsonSerializer.Deserialize<PetManifest>(JsonSerializer.Serialize(manifest,SettingsStore.Json),SettingsStore.Json)!;
        return Write(()=>{Own(directory);var original=PetManifestCodec.Read(directory);copy.Id=original.Id;PetManifestCodec.Validate(copy);ValidateBudget(directory,copy);
            var inspected=Inspect(directory,copy,token);WriteManifest(directory,copy);return inspected;},token);
    }
    public Task<PetResource> DeleteActionAsync(string directory,string action,CancellationToken token=default)=>Write(()=>{
        Own(directory);var m=PetManifestCodec.Read(directory);m.Actions.Remove(action);PetManifestCodec.Validate(m);var inspected=Inspect(directory,m,token);WriteManifest(directory,m);return inspected;
    },token);
    public async Task DeleteAsync(string directory,CancellationToken token=default){await writes.WaitAsync(token);try{Own(directory);await Task.Run(()=>Directory.Delete(directory,true),token);}finally{writes.Release();}}
    public Task<PetResource> ImportZipAsync(string zip,CancellationToken token=default)=>Write(()=>{
        var stage=Path.Combine(store.Root,".zip-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        try
        {
            using var archive=ZipFile.OpenRead(zip);if(archive.Entries.Count>2048)throw new InvalidDataException("ZIP has too many entries");long total=0;
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var entry in archive.Entries)
            {
                token.ThrowIfCancellationRequested();var name=entry.FullName.Replace('\\','/');
                if(name.Contains(':')||((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new InvalidDataException("ZIP links/absolute paths are forbidden");
                var target=PetLibrary.SafePath(stage,name.TrimEnd('/'));if(!seen.Add(target))throw new InvalidDataException("Duplicate ZIP entry");
                if(name.EndsWith('/')){Directory.CreateDirectory(target);continue;}
                if(!name.EndsWith(".png",StringComparison.OrdinalIgnoreCase)&&!Path.GetFileName(name).Equals("pet.json",StringComparison.OrdinalIgnoreCase))continue;
                total+=entry.Length;if(total>MaxBytes||entry.Length>8*1024*1024)throw new InvalidDataException("ZIP exceeds resource limits");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);using var input=entry.Open();using var output=File.Create(target);var buffer=new byte[81920];long written=0;int count;
                while((count=input.Read(buffer))>0){token.ThrowIfCancellationRequested();written+=count;if(written>entry.Length)throw new InvalidDataException("ZIP length mismatch");output.Write(buffer,0,count);}
            }
            var manifests=Directory.GetFiles(stage,"pet.json",SearchOption.AllDirectories);
            string folder=stage;
            if(manifests.Length>1)throw new InvalidDataException("ZIP must contain one character");
            if(manifests.Length==1)folder=Path.GetDirectoryName(manifests[0])!;
            else if(!PetManifestCodec.PngFiles(stage).Any()&&Directory.GetDirectories(stage) is {Length:1} dirs)folder=dirs[0];
            return ImportFolder(folder,token);
        }finally{Directory.Delete(stage,true);}
    },token);
    string StageFiles(string[] files,CancellationToken token)
    {
        if(files.Length is 0 or >512)throw new InvalidDataException("Select 1–512 PNG files");var stage=Path.Combine(store.Root,".files-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        try{long bytes=0;int index=0;foreach(var file in files.Distinct().OrderBy(f=>Path.GetFileName(f)!,NaturalFileComparer.Instance).ThenBy(f=>f,NaturalFileComparer.Instance)){token.ThrowIfCancellationRequested();if(!file.EndsWith(".png",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Only PNG files are supported");var info=new FileInfo(file);bytes+=info.Length;if(info.Length>8*1024*1024||bytes>MaxBytes)throw new InvalidDataException("PNG import exceeds resource limits");File.Copy(file,Path.Combine(stage,$"{++index:0000}-{Path.GetFileName(file)}"));}return stage;}catch{Directory.Delete(stage,true);throw;}
    }
    public static PetResource Load(string directory,CancellationToken token=default)=>Inspect(directory,PetManifestCodec.Read(directory),token);
    static PetResource Inspect(string directory,PetManifest m,CancellationToken token)
    {
        ValidateBudget(directory,m);var issues=new List<ResourceIssue>();var actions=new Dictionary<string,IReadOnlyList<FrameInfo>>(StringComparer.OrdinalIgnoreCase);
        var decoded=new Dictionary<string,FrameInfo>();
        foreach(var (name,spec) in m.Actions)
        {
            var frames=new List<FrameInfo>();actions[name]=frames;
            foreach(var path in spec.Frames)
            {
                token.ThrowIfCancellationRequested();try
                {
                    var file=PetManifestCodec.ValidateFramePath(directory,path);
                    if(!decoded.TryGetValue(path,out var frame))
                    {
                        using var codec=SKCodec.Create(file)??throw new InvalidDataException("Cannot decode PNG");var info=codec.Info;
                        if(codec.EncodedFormat!=SKEncodedImageFormat.Png||info.Width<1||info.Height<1||info.Width>4096||info.Height>4096)throw new InvalidDataException("Invalid PNG or dimensions exceed 4096");
                        using var pixels=new SKBitmap(new SKImageInfo(info.Width,info.Height,SKColorType.Rgba8888,SKAlphaType.Premul));
                        if(codec.GetPixels(pixels.Info,pixels.GetPixels())!=SKCodecResult.Success)throw new InvalidDataException("Corrupt/incomplete PNG pixels");
                        decoded[path]=frame=new(path,info.Width,info.Height,info.AlphaType!=SKAlphaType.Opaque);
                    }
                    frames.Add(frame);
                }
                catch(Exception e) when(e is IOException or InvalidDataException or ArgumentException){issues.Add(new(path,e.Message));}
            }
            if(frames.Select(f=>(f.Width,f.Height)).Distinct().Count()>1)issues.Add(new(name,"Mixed canvas sizes: frames will be centered and fitted without stretching / 帧尺寸不同，将居中适配"));
        }
        if(!actions.Values.Any(f=>f.Count>0))throw new InvalidDataException("No usable PNG frames / 没有可播放的 PNG 帧: "+string.Join("; ",issues.Select(i=>i.Path+": "+i.Message)));
        return new(directory,m,actions,issues);
    }
    static void ValidateBudget(string directory,PetManifest m)
    {
        if(m.Actions.Values.Sum(a=>a.Frames.Count)>512)throw new InvalidDataException("Maximum 512 frames");long bytes=0;
        foreach(var f in m.Actions.Values.SelectMany(a=>a.Frames).Distinct()){var path=PetManifestCodec.ValidateFramePath(directory,f);if(File.Exists(path))bytes+=new FileInfo(path).Length;}
        if(bytes>MaxBytes)throw new InvalidDataException("Character exceeds 256 MB");
    }
    static void WriteManifest(string directory,PetManifest m){PetManifestCodec.Validate(m);var path=Path.Combine(directory,"pet.json");File.WriteAllText(path+".tmp",JsonSerializer.Serialize(m,SettingsStore.Json));File.Move(path+".tmp",path,true);}
    void Own(string directory)
    {
        var full=Path.GetFullPath(directory);var root=Path.GetFullPath(store.Pets);var comparison=OperatingSystem.IsWindows()?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal;
        if(!string.Equals(Path.GetDirectoryName(full),root,comparison)||Path.GetFileName(full).StartsWith('.'))throw new InvalidOperationException("Only imported characters may be edited");
        PetLibrary.SafePath(root,Path.GetFileName(full)+"/pet.json");if(!File.Exists(Path.Combine(full,"pet.json")))throw new DirectoryNotFoundException();
    }
    async Task<PetResource> Write(Func<PetResource> action,CancellationToken token){await writes.WaitAsync(token);try{return await Task.Run(action,token);}finally{writes.Release();}}
}


