using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.App;

/// <summary>A lease on immutable character metadata. Frame leases can outlive it during a transition.</summary>
public sealed class PetAssets : IDisposable
{
    static readonly object Gate = new();
    static readonly Dictionary<ResourceKey, ResourceEntry> Resources = [];
    const long SpareBytes = 8 * 1024 * 1024;
    readonly ResourceEntry entry;
    bool disposed;

    readonly record struct ResourceKey(string Directory, long Timestamp, long Length);

    sealed class ResourceEntry(ResourceKey key)
    {
        public readonly ResourceKey Key = key;
        public readonly Task<PetResource> Resource = Task.Run(() =>
        {
            var resource = PetResourceService.Load(key.Directory);
            foreach (var (action, spec) in resource.Manifest.Actions)
                spec.Frames = resource.Frames[action].Select(frame => frame.Path).ToList();
            return resource;
        });
        public int Readers;
        public readonly Dictionary<string, FrameEntry> Actions = [];
    }

    internal sealed class FrameEntry(Task<Bitmap[]> frames)
    {
        public Task<Bitmap[]> Frames = frames;
        public int Readers;
        public DateTime LastUse;
    }

    public sealed class FrameLease : IDisposable
    {
        Action? release;
        internal FrameLease(Bitmap[] frames, Action release)
        {
            Frames = frames;
            this.release = release;
        }
        public IReadOnlyList<Bitmap> Frames { get; }
        public void Dispose() => Interlocked.Exchange(ref release,null)?.Invoke();
    }

    PetAssets(ResourceEntry entry, PetResource resource)
    {
        this.entry = entry;
        Manifest = resource.Manifest;
    }

    public PetManifest Manifest { get; }

    public static async Task<PetAssets> LoadAsync(string directory, CancellationToken token = default)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        var manifest = new FileInfo(Path.Combine(full,"pet.json"));
        var key = new ResourceKey(full, manifest.Exists ? manifest.LastWriteTimeUtc.Ticks : 0,
            manifest.Exists ? manifest.Length : 0);
        ResourceEntry entry;
        lock (Gate)
        {
            if (!Resources.TryGetValue(key,out entry!)) Resources[key] = entry = new(key);
            entry.Readers++;
        }
        try { return new PetAssets(entry, await entry.Resource.WaitAsync(token).ConfigureAwait(false)); }
        catch { ReleaseResource(entry); throw; }
    }

    public async Task<FrameLease> AcquireActionAsync(string action, CancellationToken token = default)
    {
        FrameEntry frame;
        lock (Gate)
        {
            ObjectDisposedException.ThrowIf(disposed,this);
            var paths = Manifest.Actions[action].Frames;
            if (!entry.Actions.TryGetValue(action,out frame!))
                entry.Actions[action] = frame = new(Task.Run(() => Decode(entry.Key.Directory,paths)));
            frame.Readers++;
        }
        try
        {
            var bitmaps = await frame.Frames.WaitAsync(token).ConfigureAwait(false);
            return new FrameLease(bitmaps, () => ReleaseFrame(entry, frame));
        }
        catch { ReleaseFrame(entry,frame); throw; }
    }

    static Bitmap[] Decode(string root, List<string> files)
    {
        var unique = new Dictionary<string,Bitmap>(StringComparer.Ordinal);
        // Small loops can keep native 512px artwork on high-DPI screens within 8 MiB.
        // Count distinct PNGs, not repeated frames used to hold a pose.
        var maxEdge = files.Distinct(StringComparer.Ordinal).Take(9).Count() <= 8 ? 512 : 256;
        try
        {
            var result = new Bitmap[files.Count];
            for(var i=0;i<files.Count;i++)
            {
                var path=files[i];
                if(!unique.TryGetValue(path,out var bitmap))
                {
                    bitmap=LoadThumbnail(PetLibrary.SafePath(root,path),maxEdge);
                    unique.Add(path,bitmap);
                }
                result[i]=bitmap;
            }
            return result;
        }
        catch
        {
            foreach(var bitmap in unique.Values)bitmap.Dispose();
            throw;
        }
    }

    static void ReleaseResource(ResourceEntry entry)
    {
        lock(Gate)
        {
            if(--entry.Readers==0)Resources.Remove(entry.Key);
            Trim(entry);
        }
    }

    static void ReleaseFrame(ResourceEntry entry, FrameEntry frame)
    {
        lock(Gate)
        {
            frame.Readers--;
            frame.LastUse=DateTime.UtcNow;
            Trim(entry);
        }
    }

    // Retain at most one small inactive action, usually Idle during a brief interaction.
    static void Trim(ResourceEntry entry)
    {
        var unused=entry.Actions.Where(pair=>pair.Value.Readers==0).OrderByDescending(pair=>pair.Value.LastUse).ToArray();
        var keepSpare=entry.Readers>0;
        foreach(var (action,frame) in unused)
        {
            if(keepSpare&&frame.Frames.IsCompletedSuccessfully&&frame.Frames.Result.Distinct()
                .Sum(b=>(long)b.PixelSize.Width*b.PixelSize.Height*4)<=SpareBytes)
            {
                keepSpare=false;
                continue;
            }
            entry.Actions.Remove(action);
            _=DisposeFramesAsync(frame.Frames);
        }
    }

    static async Task DisposeFramesAsync(Task<Bitmap[]> pending)
    {
        Bitmap[] frames;
        try { frames=await pending.ConfigureAwait(false); }
        catch { return; }
        foreach(var bitmap in frames.Distinct())bitmap.Dispose();
    }

    public static Bitmap LoadThumbnail(string file,int maxEdge=256)
    {
        using var pixels=PngPreviewDecoder.Decode(file,maxEdge);
        var bitmap=new WriteableBitmap(new PixelSize(pixels.Width,pixels.Height),new Vector(96,96),
            PixelFormat.Rgba8888,AlphaFormat.Premul);
        try
        {
            using var buffer=bitmap.Lock();
            var bytes=pixels.Bytes;
            for(var y=0;y<pixels.Height;y++)
                System.Runtime.InteropServices.Marshal.Copy(bytes,y*pixels.RowBytes,buffer.Address+y*buffer.RowBytes,pixels.Width*4);
            return bitmap;
        }
        catch {bitmap.Dispose();throw;}
    }

    public void Dispose()
    {
        lock(Gate)
        {
            if(disposed)return;
            disposed=true;
            ReleaseResource(entry);
        }
    }
}
