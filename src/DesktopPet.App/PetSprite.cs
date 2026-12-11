using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>Keeps the last bitmap live until its replacement is decoded off the UI thread.</summary>
sealed class PetSprite : IDisposable
{
    readonly Image image;
    readonly ScaleTransform scale = new();
    readonly TranslateTransform offset = new();
    PetAssets? assets;
    PetAssets.FrameLease? frames;
    CancellationTokenSource? pending;
    string? requested;
    string? displayed;
    int index;
    public bool HasFrame => image.Source is not null;
    public long PresentedFrames {get;private set;}
    public string? Error {get;private set;}
    public event Action? Changed;

    public PetSprite(Image image)
    {
        this.image=image;
        image.RenderTransform=new TransformGroup {Children={scale,offset}};
    }

    public void Use(PetAssets next)
    {
        requested=displayed=null;
        pending?.Cancel();
        pending=null;
        assets?.Dispose();
        assets=next;
    }

    public void Update(AnimationPlayer player)
    {
        if(assets is null||player.FramePath is null)return;
        index=player.FrameIndex;
        if(displayed==player.Action)
        {
            if(requested!=displayed)
            {
                pending?.Cancel();
                pending=null;
                requested=displayed;
            }
            Present();
        }
        else if(requested!=player.Action)
        {
            pending?.Cancel();
            requested=player.Action;
            LoadAction(assets,requested);
        }
    }

    async void LoadAction(PetAssets asset,string action)
    {
        using var request=new CancellationTokenSource();
        pending=request;
        try
        {
            var next=await asset.AcquireActionAsync(action,request.Token);
            if(request.IsCancellationRequested){next.Dispose();return;}
            var previous=frames;
            frames=next;
            displayed=action;
            var manifest=asset.Manifest;
            var spec=manifest.Actions[action];
            scale.ScaleX=scale.ScaleY=manifest.DefaultScale*spec.Scale;
            offset.X=manifest.OffsetX+spec.OffsetX;
            offset.Y=manifest.OffsetY+spec.OffsetY;
            image.RenderTransformOrigin=new RelativePoint(manifest.AnchorX,manifest.AnchorY,RelativeUnit.Relative);
            Error=null;
            Present();
            previous?.Dispose();
        }
        catch(OperationCanceledException) when(request.IsCancellationRequested) { }
        catch(Exception e)
        {
            if(!request.IsCancellationRequested)
            {
                Error="PNG frame load failed: "+e.GetType().Name;
                Changed?.Invoke();
            }
        }
        finally { if(pending==request)pending=null; }
    }

    void Present()
    {
        if(frames?.Frames is not {Count:>0} bitmaps)return;
        var next=bitmaps[Math.Min(index,bitmaps.Count-1)];
        if(ReferenceEquals(image.Source,next))return;
        image.Source=next;
        PresentedFrames++;
        Changed?.Invoke();
    }

    public void Dispose()
    {
        pending?.Cancel();
        pending=null;
        image.Source=null;
        frames?.Dispose();
        assets?.Dispose();
        frames=null;
        assets=null;
    }
}
