using DesktopPet.App;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using SkiaSharp;
using System.Text.Json;

namespace DesktopPet.Tests;
public sealed class EditorTests : IDisposable
{
    readonly string root=Path.Combine(Path.GetTempPath(),"PetEditor-"+Guid.NewGuid());
    sealed class Sampler:ISystemMetrics {public Task<IReadOnlyDictionary<string,MetricValue>> SampleAsync(CancellationToken token)=>Task.FromResult<IReadOnlyDictionary<string,MetricValue>>(new Dictionary<string,MetricValue>());}
    MonitorViewModel Owner(){var s=new SettingsStore(root);return new(s,new(s),new Sampler(),new(),[]);}
    [Fact] public async Task BuiltInsAreReadyOnFirstLaunchAndHavePortableSelections()
    {
        using var owner=Owner();
        var editor=owner.PetEditor;
        await editor.InitializeAsync();
        Assert.True(editor.LastOperationSucceeded,editor.Status);
        Assert.Equal("ryoma-echizen",editor.Resource!.Manifest.Id);
        Assert.Equal(new[]{"ryoma-echizen","aozaki-aoko-edge","orbit"},editor.Pets.Select(p=>p.Id));
        foreach(var pet in editor.Pets)
        {
            Assert.True(pet.IsReadOnly);
            Assert.True(File.Exists(pet.ThumbnailPath));
            await editor.SelectPetAsync(pet.Directory);
            Assert.True(editor.LastOperationSucceeded,editor.Status);
            Assert.False(editor.CanEdit);
            await editor.ActivateAsync();
            Assert.Equal("builtin:"+pet.Id,owner.Store.Load().PetDirectory);
            Assert.Equal(pet.Directory,editor.ActiveDirectory);
            Assert.Empty(editor.Issues);
            if(pet.Id=="orbit")continue;
            foreach(var action in Enum.GetNames<PetState>().Append("Hidden"))
            {
                editor.SelectAction(action);
                Assert.Equal(action,editor.SelectedAction);
                Assert.True(editor.Frames.Select(f=>f.Path).Distinct().Count()>=2);
                Assert.All(editor.Frames,f=>Assert.True(f.HasAlpha && f.Width==512 && f.Height==512));
            }
        }
        owner.Settings.PetDirectory="";
        Assert.Equal(PetEditorViewModel.BundledDirectory,editor.ActiveDirectory);
        owner.Settings.PetDirectory="builtin:../other";
        Assert.Equal(PetEditorViewModel.BundledDirectory,editor.ActiveDirectory);
    }

    [Fact] public async Task BuiltInCopyIsIndependentAndActivationSurvivesRestart()
    {
        using var owner=Owner();
        var editor=owner.PetEditor;
        await editor.InitializeAsync();
        var aoko=editor.Pets.Single(p=>p.Id=="aozaki-aoko-edge");
        await editor.SelectPetAsync(aoko.Directory);
        await editor.ActivateAsync();
        await editor.DeletePetAsync();
        Assert.False(editor.LastOperationSucceeded);
        await editor.ImportFolderAsync(aoko.Directory);
        Assert.True(editor.CanEdit);
        Assert.NotEqual(aoko.Directory,editor.Resource!.Directory);
        await editor.DeleteActionAsync();
        Assert.Equal(8,editor.Actions.Count);
        using var again=new MonitorViewModel(owner.Store,new(owner.Store),new Sampler(),owner.Store.Load(),[]);
        await again.PetEditor.InitializeAsync();
        Assert.Equal(aoko.Directory,again.PetEditor.Resource!.Directory);
        Assert.Equal(9,again.PetEditor.Actions.Count);
    }
    string Png(string name,int width){var file=Path.Combine(root,name);using var bitmap=new SKBitmap(width,4);bitmap.Erase(SKColors.Teal);using var image=SKImage.FromBitmap(bitmap);using var data=image.Encode(SKEncodedImageFormat.Png,100);File.WriteAllBytes(file,data.ToArray());return file;}
    [Fact] public async Task ReorderingVisibleFramesIgnoresDamagedFrameIndices()
    {
        using var owner=Owner();var e=owner.PetEditor;await e.ImportFramesAsync([Png("1.png",4),Png("2.png",8)],"Editor");Assert.True(e.LastOperationSucceeded,e.Status);
        var r=e.Resource!;File.WriteAllText(Path.Combine(r.Directory,"broken.png"),"bad");r.Manifest.Actions["Idle"].Frames.Insert(1,"broken.png");File.WriteAllText(Path.Combine(r.Directory,"pet.json"),JsonSerializer.Serialize(r.Manifest,SettingsStore.Json));
        await e.SelectPetAsync(r.Directory);Assert.Equal(2,e.Frames.Count);Assert.Contains(e.Issues,i=>i.Path=="broken.png");Assert.Contains(e.Issues,i=>i.Message.Contains("Mixed canvas"));
        await e.MoveFrameAsync(1,0);Assert.True(e.LastOperationSucceeded,e.Status);Assert.Equal(new[]{8,4},e.Frames.Select(f=>f.Width));
        var saved=await new PetResourceService(owner.Store).LoadAsync(r.Directory);Assert.Equal(new[]{8,4},saved.Frames["Idle"].Select(f=>f.Width));
    }
    [Fact] public async Task MissingActionFolderReportsFailureAndActivationNotifiesAndPersists()
    {
        using var owner=Owner();var e=owner.PetEditor;await e.ImportFramesAsync([Png("1.png",4)],"Editor");Assert.True(e.LastOperationSucceeded,e.Status);
        int active=0,view=0;e.ActivePetChanged+=()=>active++;e.ResourceChanged+=()=>view++;await e.ActivateAsync();Assert.Equal(1,active);Assert.Equal(1,view);Assert.Equal(e.Resource!.Directory,owner.Store.Load().PetDirectory);
        await e.ImportActionFolderAsync("Walk",Path.Combine(root,"missing"));Assert.False(e.LastOperationSucceeded);Assert.Contains("Failed",e.Status);Assert.Single(e.Actions);
    }
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}
}
