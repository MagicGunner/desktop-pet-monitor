using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using DesktopPet.Core;
using DesktopPet.Infrastructure;

namespace DesktopPet.App;
/// <summary>UI contract: call on the UI thread. All file work is asynchronous. Exceptions are shown in Status.</summary>
public sealed class PetEditorViewModel : ObservableObject
{
    readonly IPetResourceService resources;
    readonly MonitorViewModel owner;
    public ObservableCollection<PetSummary> Pets {get;}=[];
    public PetResource? Resource {get;private set;}
    public string SelectedAction {get;private set;}="Idle";
    public AnimationSpec? Action=>Resource?.Manifest.Actions.GetValueOrDefault(SelectedAction);
    public IReadOnlyList<string> Actions=>Resource?.Manifest.Actions.Keys.ToArray()??[];
    public IReadOnlyList<FrameInfo> Frames=>Resource?.Frames.GetValueOrDefault(SelectedAction)??[];
    public IReadOnlyList<ResourceIssue> Issues=>Resource?.Issues??[];
    public bool IsBusy {get;private set;}
    public bool LastOperationSucceeded {get;private set;}
    public string Status {get;private set;}="";
    public bool CanEdit=>Resource is {} r&&Pets.Any(p=>p.Directory==r.Directory&&!p.IsReadOnly);
    public string ActiveDirectory=>string.IsNullOrEmpty(owner.Settings.PetDirectory)?BundledDirectory:owner.Settings.PetDirectory;
    public static string BundledDirectory=>Path.Combine(AppContext.BaseDirectory,"assets/pets/orbit");
    public event Action? Changed;
    public event Action? ResourceChanged;
    public event Action? ActivePetChanged;
    public PetEditorViewModel(MonitorViewModel owner){this.owner=owner;resources=new PetResourceService(owner.Store);}
    public Task InitializeAsync()=>Run(async()=>{await RefreshList();await Select(ActiveDirectory);});
    async Task RefreshList()
    {
        var imported=await resources.ListAsync();Pets.Clear();
        var demo=PetManifestCodec.Read(BundledDirectory);Pets.Add(new(BundledDirectory,demo.Id,demo.Name,demo.Actions.Count,Path.Combine(BundledDirectory,demo.Actions.Values.First().Frames[0]),true));
        foreach(var item in imported)Pets.Add(item);
    }
    public Task SelectPetAsync(string directory)=>Run(()=>Select(directory));
    async Task Select(string directory){Resource=await resources.LoadAsync(directory);SelectedAction=Resource.Manifest.Actions.ContainsKey(SelectedAction)?SelectedAction:Resource.Manifest.Actions.Keys.First();ResourceChanged?.Invoke();}
    public void SelectAction(string action){if(Resource?.Manifest.Actions.ContainsKey(action)!=true)return;SelectedAction=action;Notify();ResourceChanged?.Invoke();}
    public Task ImportFolderAsync(string folder)=>Import(()=>resources.ImportFolderAsync(folder));
    public Task ImportZipAsync(string zip)=>Import(()=>resources.ImportZipAsync(zip));
    public Task ImportFramesAsync(IEnumerable<string> files,string name,string action="Idle")=>Import(()=>resources.ImportFramesAsync(files,name,action));
    Task Import(Func<Task<PetResource>> work)=>Run(async()=>{Resource=await work();await RefreshList();SelectedAction=Resource.Manifest.Actions.Keys.First();ResourceChanged?.Invoke();});
    public Task ReplaceActionAsync(string action,IEnumerable<string> files)=>Run(()=>ReplaceAction(action,files));
    async Task ReplaceAction(string action,IEnumerable<string> files){RequireEditable();Resource=await resources.ReplaceActionAsync(Resource!.Directory,action,files);SelectedAction=PetManifestCodec.CanonicalAction(action);await RefreshList();ResourceChanged?.Invoke();ReloadActive();}
    public Task ImportActionFolderAsync(string action,string folder)=>Run(async()=>{var files=await Task.Run(()=>PetManifestCodec.PngFiles(folder).ToArray());await ReplaceAction(action,files);});
    public Task SaveAsync()=>Run(async()=>{RequireEditable();Resource=await resources.SaveAsync(Resource!.Directory,Resource.Manifest);await RefreshList();ResourceChanged?.Invoke();ReloadActive();});
    public Task MoveFrameAsync(int from,int to)=>Run(async()=>{RequireEditable();if(Action is not {} a||from<0||to<0||from>=Frames.Count||to>=Frames.Count)return;var ordered=Frames.Select(f=>f.Path).ToList();var frame=ordered[from];ordered.RemoveAt(from);ordered.Insert(to,frame);a.Frames=ordered;Resource=await resources.SaveAsync(Resource!.Directory,Resource.Manifest);ResourceChanged?.Invoke();ReloadActive();});
    public Task DeleteActionAsync()=>Run(async()=>{RequireEditable();Resource=await resources.DeleteActionAsync(Resource!.Directory,SelectedAction);SelectedAction=Resource.Manifest.Actions.Keys.First();await RefreshList();ResourceChanged?.Invoke();ReloadActive();});
    public Task DeletePetAsync()=>Run(async()=>{RequireEditable();var dir=Resource!.Directory;await resources.DeleteAsync(dir);if(ActiveDirectory==dir){owner.Settings.PetDirectory="";owner.Save();ActivePetChanged?.Invoke();}await RefreshList();await Select(ActiveDirectory);});
    public Task ActivateAsync()=>Run(()=>{if(Resource is null)return Task.CompletedTask;owner.Settings.PetDirectory=Resource.Directory;owner.Save();ActivePetChanged?.Invoke();ResourceChanged?.Invoke();return Task.CompletedTask;});
    void ReloadActive(){if(Resource?.Directory==ActiveDirectory)ActivePetChanged?.Invoke();}
    void RequireEditable(){if(!CanEdit)throw new InvalidOperationException("Import a copy to edit / 请先导入副本再编辑");}
    async Task Run(Func<Task> work)
    {
        if(IsBusy)return;IsBusy=true;LastOperationSucceeded=false;Status="处理中 / Working…";Notify();
        try{await work();LastOperationSucceeded=true;Status=Issues.Count>0?string.Join("\n",Issues.Select(i=>i.Path+": "+i.Message)):"已完成 / Done";}
        catch(Exception e){Status="失败 / Failed: "+e.Message;owner.Store.Log("Pet editor: "+e.GetType().Name);}
        finally{IsBusy=false;Notify();}
    }
    void Notify(){OnPropertyChanged(string.Empty);Changed?.Invoke();}
}
