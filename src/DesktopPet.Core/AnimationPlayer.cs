namespace DesktopPet.Core;

/// <summary>Deterministic, allocation-free playback. Caller provides monotonic elapsed time; no UI or timer dependency.</summary>
public sealed class AnimationPlayer
{
    PetManifest manifest = new();
    string persistent = "Idle";
    string? transient;
    double frameRemainder;
    public string Action { get; private set; } = "Idle";
    public int FrameIndex { get; private set; }
    public bool IsPaused { get; private set; }
    public double Speed { get; set; } = 1;
    public AnimationSpec? Current => manifest.Actions.GetValueOrDefault(Action);
    public string? FramePath => Current is { Frames.Count: > 0 } a ? a.Frames[Math.Clamp(FrameIndex,0,a.Frames.Count-1)] : null;
    public void Load(PetManifest character)
    {
        manifest=character; persistent=Resolve(character.DefaultState);transient=null;IsPaused=false;Switch(persistent,true);
    }
    public string Resolve(string requested)
    {
        bool Has(string key)=>manifest.Actions.TryGetValue(key,out var a)&&a.Frames.Count>0;
        return Has(requested)?requested:Has(manifest.FallbackState)?manifest.FallbackState:Has("Idle")?"Idle":manifest.Actions.FirstOrDefault(p=>p.Value.Frames.Count>0).Key??"Idle";
    }
    public void SetPersistent(string requested)
    {
        persistent=Resolve(requested);
        if(transient is null || Priority(persistent)>Priority(transient)){transient=null;Switch(persistent);}
    }
    public bool Trigger(string requested,bool force=false)
    {
        var next=Resolve(requested);
        if(!force && Priority(next)<Priority(Action))return false;
        transient=next;Switch(next,true);return true;
    }
    public void Select(string requested){transient=null;persistent=Resolve(requested);Switch(persistent,true);}
    public void Pause()=>IsPaused=true;
    public void Resume()=>IsPaused=false;
    public void Restart(){FrameIndex=0;frameRemainder=0;IsPaused=false;}
    public void Seek(int frame){FrameIndex=Math.Clamp(frame,0,Math.Max(0,(Current?.Frames.Count??1)-1));frameRemainder=0;IsPaused=true;}
    public TimeSpan RenderInterval(int limit)
    {
        var maximum=Math.Clamp(limit,1,60);
        var minimum=Math.Min(4,maximum);
        // A little scheduling headroom lets the dispatcher present a frame before
        // the next one is due, while keeping the configured rendering cap.
        var rate=Current is {Frames.Count:>1} spec
            ? Math.Clamp(EffectiveFps(spec)*1.25,minimum,maximum)
            : minimum;
        return TimeSpan.FromSeconds(1/rate);
    }

    double EffectiveFps(AnimationSpec spec)
    {
        var fps=double.IsFinite(spec.Fps)?Math.Clamp(spec.Fps,1,60):8;
        var speed=double.IsFinite(Speed)?Math.Clamp(Speed,.1,4):1;
        var actionSpeed=double.IsFinite(spec.Speed)?Math.Clamp(spec.Speed,.1,4):1;
        return fps*speed*actionSpeed;
    }
    public void Advance(TimeSpan elapsed,bool forceLoop=false)
    {
        if(IsPaused || Current is not { Frames.Count: > 0 } spec || elapsed<=TimeSpan.Zero)return;
        frameRemainder+=Math.Min(elapsed.TotalSeconds,3600)*EffectiveFps(spec);
        var steps=(long)Math.Floor(frameRemainder);frameRemainder-=steps;
        if(steps==0)return;
        var index=FrameIndex+steps;
        if(index<spec.Frames.Count){FrameIndex=(int)index;return;}
        if(transient is not null){transient=null;Switch(persistent,true);return;}
        FrameIndex=spec.Loop||forceLoop?(int)(index%spec.Frames.Count):spec.Frames.Count-1;
    }
    int Priority(string key)=>manifest.Actions.TryGetValue(key,out var a)?a.Priority:0;
    void Switch(string key,bool force=false){if(Action==key&&!force)return;Action=key;FrameIndex=0;frameRemainder=0;}
}
