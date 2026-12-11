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
