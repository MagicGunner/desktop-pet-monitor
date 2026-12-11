using Avalonia.Media.Imaging;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
namespace DesktopPet.App;

// Decode off the UI thread; ownership transfers to PetWindow only after completion.
public sealed class PetAssets : IDisposable
{
    public PetManifest Manifest {get;private set;}=new();
    public Dictionary<string,List<Bitmap>> Frames {get;}=[];
    public static PetAssets Load(string directory)
    {
        var assets=new PetAssets();
        try
        {
            var resource=PetResourceService.Load(directory);
            assets.Manifest=resource.Manifest;var decoded=new Dictionary<string,Bitmap>();
            foreach(var (key,spec) in assets.Manifest.Actions)
            {
                spec.Frames=resource.Frames[key].Select(f=>f.Path).ToList();
                var list=new List<Bitmap>();assets.Frames[key]=list;
                foreach(var file in spec.Frames.Select(f=>PetLibrary.SafePath(directory,f)).Where(File.Exists))
                {
                    if(decoded.TryGetValue(file,out var existing)){list.Add(existing);continue;}
                    using var stream=File.OpenRead(file);int width;
                    using(var codec=SkiaSharp.SKCodec.Create(stream))
                    {
                        if(codec is null||codec.Info.Width>4096||codec.Info.Height>4096||codec.Info.Width<=0||codec.Info.Height<=0)throw new InvalidDataException("Image dimensions exceed 4096 pixels");
                        width=Math.Min(256,codec.Info.Width);
                    }
                    using var decode=File.OpenRead(file);var bitmap=Bitmap.DecodeToWidth(decode,width);list.Add(bitmap);decoded[file]=bitmap;
                }
            }
            if(!assets.Frames.Values.Any(x=>x.Count>0))throw new InvalidDataException("No decodable frames");
            return assets;
        }
        catch{assets.Dispose();throw;}
    }
    public void Dispose(){foreach(var bitmap in Frames.Values.SelectMany(x=>x).Distinct())bitmap.Dispose();Frames.Clear();}
}
