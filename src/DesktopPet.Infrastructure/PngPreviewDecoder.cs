using SkiaSharp;

namespace DesktopPet.Infrastructure;
public static class PngPreviewDecoder
{
    /// <summary>Caller owns the result. Both dimensions are bounded, including very narrow/tall images.</summary>
    public static SKBitmap Decode(string path,int maxEdge=256)
    {
        if(maxEdge is <1 or >1024)throw new ArgumentOutOfRangeException(nameof(maxEdge));
        using var codec=SKCodec.Create(path)??throw new InvalidDataException("Cannot decode PNG");
        var info=codec.Info;
        if(codec.EncodedFormat!=SKEncodedImageFormat.Png||info.Width is <1 or >4096||info.Height is <1 or >4096)throw new InvalidDataException("Invalid PNG dimensions");
        using var original=new SKBitmap(new SKImageInfo(info.Width,info.Height,SKColorType.Rgba8888,SKAlphaType.Premul));
        if(codec.GetPixels(original.Info,original.GetPixels())!=SKCodecResult.Success)throw new InvalidDataException("Corrupt PNG pixels");
        var ratio=Math.Min(1,(double)maxEdge/Math.Max(info.Width,info.Height));
        var target=new SKImageInfo(Math.Max(1,(int)Math.Round(info.Width*ratio)),Math.Max(1,(int)Math.Round(info.Height*ratio)),SKColorType.Rgba8888,SKAlphaType.Premul);
        return original.Resize(target,new SKSamplingOptions(SKFilterMode.Linear))??throw new InvalidDataException("Cannot resize PNG preview");
    }
}
