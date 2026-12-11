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
                    var bitmap=LoadThumbnail(file);
                    list.Add(bitmap);decoded[file]=bitmap;
                }
            }
            if(!assets.Frames.Values.Any(x=>x.Count>0))throw new InvalidDataException("No decodable frames");
            return assets;
        }
        catch{assets.Dispose();throw;}
    }
    public static Bitmap LoadThumbnail(string file,int maxEdge=256)
    {
        using var pixels=PngPreviewDecoder.Decode(file,maxEdge);
        var bitmap=new WriteableBitmap(new Avalonia.PixelSize(pixels.Width,pixels.Height),new Avalonia.Vector(96,96),Avalonia.Platform.PixelFormat.Rgba8888,Avalonia.Platform.AlphaFormat.Premul);
        try{using var buffer=bitmap.Lock();var bytes=pixels.Bytes;for(var y=0;y<pixels.Height;y++)System.Runtime.InteropServices.Marshal.Copy(bytes,y*pixels.RowBytes,buffer.Address+y*buffer.RowBytes,pixels.Width*4);return bitmap;}
        catch{bitmap.Dispose();throw;}
    }
    public void Dispose(){foreach(var bitmap in Frames.Values.SelectMany(x=>x).Distinct())bitmap.Dispose();Frames.Clear();}
}
