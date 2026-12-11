using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using DesktopPet.Core;

namespace DesktopPet.App;
/// <summary>Reusable transparent preview backed by the same AnimationPlayer as the desktop pet.</summary>
public sealed class AnimationPreview : Image, IDisposable
{
    readonly AnimationPlayer player=new();
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1d/60)};
    readonly Stopwatch clock=Stopwatch.StartNew();
    TimeSpan last;
    PetAssets? assets;int version;bool disposed;
    public int FrameIndex=>player.FrameIndex;
    public bool IsPaused=>player.IsPaused;
    public string CurrentAction=>player.Action;
    public string? Error {get;private set;}
    public event Action? FrameChanged;
    public AnimationPreview(){Stretch=Stretch.Uniform;timer.Tick+=(_,_)=>{var now=clock.Elapsed;player.Advance(now-last);last=now;ShowFrame();};AttachedToVisualTree+=(_,_)=>{last=clock.Elapsed;timer.Start();};DetachedFromVisualTree+=(_,_)=>timer.Stop();}
    public async Task LoadAsync(string directory,string action="Idle")
    {
        var current=++version;PetAssets next;
        try{next=await Task.Run(()=>PetAssets.Load(directory));}catch(Exception e){if(current==version){Error=e.Message;FrameChanged?.Invoke();}return;}
        if(disposed||current!=version){next.Dispose();return;}
        var previous=assets;assets=next;player.Load(next.Manifest);player.Select(action);Error=null;last=clock.Elapsed;ShowFrame();previous?.Dispose();
    }
    public void SelectAction(string action){player.Select(action);last=clock.Elapsed;ShowFrame();}
    public void Pause()=>player.Pause();
    public void Resume(){last=clock.Elapsed;player.Resume();}
    public void Restart(){last=clock.Elapsed;player.Restart();ShowFrame();}
    public void Seek(int index){player.Seek(index);ShowFrame();}
    void ShowFrame()
    {
        if(assets?.Frames.TryGetValue(player.Action,out var frames)==true&&frames.Count>0)
        {Source=frames[Math.Min(player.FrameIndex,frames.Count-1)];var spec=player.Current!;RenderTransform=new TransformGroup{Children={new ScaleTransform(assets.Manifest.DefaultScale*spec.Scale,assets.Manifest.DefaultScale*spec.Scale),new TranslateTransform(assets.Manifest.OffsetX+spec.OffsetX,assets.Manifest.OffsetY+spec.OffsetY)}};}
        FrameChanged?.Invoke();
    }
    public void Dispose(){disposed=true;version++;timer.Stop();Source=null;assets?.Dispose();assets=null;}
}
