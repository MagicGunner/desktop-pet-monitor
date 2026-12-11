using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using DesktopPet.Core;

namespace DesktopPet.App;

/// <summary>Transparent preview using the desktop player's frame cache.</summary>
public sealed class AnimationPreview : Image, IDisposable
{
    readonly AnimationPlayer player = new();
    readonly DispatcherTimer timer = new();
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly PetSprite sprite;
    TimeSpan last;
    int version;
    bool disposed;
    bool attached;
    string? error;

    public int FrameIndex => player.FrameIndex;
    public bool IsPaused => player.IsPaused;
    public string CurrentAction => player.Action;
    public string? Error => error ?? sprite.Error;
    public event Action? FrameChanged;

    public AnimationPreview()
    {
        Stretch=Stretch.Uniform;
        sprite=new(this);
        sprite.Changed+=()=>FrameChanged?.Invoke();
        timer.Tick+=(_,_) =>
        {
            var now=clock.Elapsed;
            var previous=player.FrameIndex;
            player.Advance(now-last);
            last=now;
            if(previous!=player.FrameIndex)ShowFrame();
        };
        AttachedToVisualTree+=(_,_)=>{attached=true;UpdateTimer();};
        DetachedFromVisualTree+=(_,_)=>{attached=false;timer.Stop();};
    }

    public async Task LoadAsync(string directory,string action="Idle")
    {
        var current=++version;
        PetAssets next;
        try {next=await PetAssets.LoadAsync(directory);}
        catch(Exception e)
        {
            if(!disposed&&current==version){error=e.Message;FrameChanged?.Invoke();}
            return;
        }
        if(disposed||current!=version){next.Dispose();return;}
        sprite.Use(next);
        player.Load(next.Manifest);
        player.Select(action);
        error=null;
        UpdateTimer();
        ShowFrame();
    }

    public void SelectAction(string action){player.Select(action);UpdateTimer();ShowFrame();}
    public void Pause(){player.Pause();UpdateTimer();}
    public void Resume(){player.Resume();UpdateTimer();}
    public void Restart(){player.Restart();UpdateTimer();ShowFrame();}
    public void Seek(int index){player.Seek(index);UpdateTimer();ShowFrame();}

    void UpdateTimer()
    {
        last=clock.Elapsed;
        timer.Stop();
        if(!attached||disposed||player.IsPaused||player.Current is not {Frames.Count:>1} action)return;
        timer.Interval=TimeSpan.FromSeconds(1/Math.Clamp(action.Fps*action.Speed,1,60));
        timer.Start();
    }

    void ShowFrame()
    {
        sprite.Update(player);
        FrameChanged?.Invoke();
    }

    public void Dispose()
    {
        disposed=true;
        version++;
        timer.Stop();
        sprite.Dispose();
    }
}
