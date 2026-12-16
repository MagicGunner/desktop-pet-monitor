using DesktopPet.Core;
using DesktopPet.Infrastructure;
using SkiaSharp;
using System.IO.Compression;
using System.Text.Json;

namespace DesktopPet.Tests;
public sealed class AnimationTests : IDisposable
{
    readonly string root=Path.Combine(Path.GetTempPath(),"PetAnimation-"+Guid.NewGuid());
    PetResourceService Service=>new(new SettingsStore(Path.Combine(root,"data")));
    [Fact] public void TaskbarLoopsSelectedPoseWithoutEditingTheCharacter()
    {
        var manifest=new PetManifest();
        manifest.Actions["Idle"]=new(){Frames=["idle.png"]};
        manifest.Actions["Wave"]=new(){Loop=false,Fps=8,Frames=["one.png","two.png"]};
        manifest.Actions["Empty"]=new();
        Assert.Equal("Idle",PetDock.TaskbarAction(manifest,"Missing"));
        Assert.Equal("Idle",PetDock.TaskbarAction(manifest,"Empty"));
        var player=new AnimationPlayer();
        player.Load(manifest);
        player.Select(PetDock.TaskbarAction(manifest,"Wave"));
        player.Advance(TimeSpan.FromMilliseconds(250),true);
        Assert.Equal("one.png",player.FramePath);
        player.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal("two.png",player.FramePath);
        Assert.False(manifest.Actions["Wave"].Loop);
    }

    [Fact] public void TaskbarPreferencesSurviveRestart()
    {
        var store=new SettingsStore(Path.Combine(root,"data"));
        store.Save(new AppSettings{TaskbarMode=true,TaskbarPositionPercent=39,TaskbarAction="Sleep",
            ShowUploadSpeed=true,ShowDownloadSpeed=false,DockEdge=DockEdge.BottomRight});
        var s=store.Load();
        Assert.True(s.TaskbarMode&&s.ShowUploadSpeed&&!s.ShowDownloadSpeed);
        Assert.Equal(("Sleep",39,DockEdge.BottomRight),(s.TaskbarAction,s.TaskbarPositionPercent,s.DockEdge));
        s.TaskbarPositionPercent=110;
        s.TaskbarAction="";
        SettingsStore.Normalize(s);
        Assert.Equal(("Idle",100),(s.TaskbarAction,s.TaskbarPositionPercent));
    }
    [Fact] public async Task HiddenPoseKeepsTimingAndSharesFilesAfterImport()
    {
        Png("hidden/1.png");Png("hidden/2.png");Png("idle/1.png");
        var input=Path.Combine(root,"input");
        File.WriteAllText(Path.Combine(input,"pet.json"),"""
            {"actions":{"hidden":{"fps":10,"frames":["hidden/1.png","hidden/1.png","hidden/2.png"]},
                        "Idle":{"frameDirectory":"idle"}}}
            """);
        var imported=await Service.ImportFolderAsync(input);
        var pet=(await Service.LoadAsync(imported.Directory)).Manifest;
        Assert.Equal("Hidden",PetDock.Action(pet));
        Assert.Equal(2,pet.Actions["Hidden"].Frames.Distinct().Count());
        Assert.Equal(3,Directory.GetFiles(imported.Directory,"*.png",SearchOption.AllDirectories).Length);
        var player=new AnimationPlayer();
        player.Load(pet);player.Select(PetDock.Action(pet));
        var first=player.FramePath;
        player.Advance(TimeSpan.FromMilliseconds(110));Assert.Equal(first,player.FramePath);
        player.Advance(TimeSpan.FromMilliseconds(100));Assert.NotEqual(first,player.FramePath);
        player.Advance(TimeSpan.FromMilliseconds(100));Assert.Equal(first,player.FramePath);
        pet.Actions["Hidden"].Frames.Clear();
        Assert.Equal("Idle",PetDock.Action(pet));
        pet.Actions["Sleep"]=new(){Frames=["sleep.png"]};
        Assert.Equal("Sleep",PetDock.Action(pet));
    }

    [Theory]
    [InlineData(DockEdge.Bottom,50,-1050,800)]
    [InlineData(DockEdge.Left,100,-2000,800)]
    [InlineData(DockEdge.Top,0,-2000,-100)]
    [InlineData(DockEdge.Right,50,-100,350)]
    [InlineData(DockEdge.TopLeft,87,-2000,-100)]
    [InlineData(DockEdge.TopRight,5,-100,-100)]
    [InlineData(DockEdge.BottomLeft,63,-2000,800)]
    [InlineData(DockEdge.BottomRight,8,-100,800)]
    public void DockUsesRemainingSpaceWithinMonitor(DockEdge edge,int percent,int x,int y)
    {
        Assert.Equal((x,y),PetDock.Position(edge,percent,-2000,-100,2000,1000,100,100));
        Assert.Equal((-2000,-100),PetDock.Position(edge,percent,-2000,-100,50,50,100,100));
    }

    [Fact] public void DockSettingsPersistAndInvalidValuesAreClamped()
    {
        var store=new SettingsStore(Path.Combine(root,"profile"));
        var s=store.Load();
        Assert.True(s.AutoDock);
        s.AutoDock=false;s.DockEdge=DockEdge.Right;s.DockAfterSeconds=25;s.DockPositionPercent=57;s.DockSizePercent=40;
        store.Save(s);
        s=store.Load();
        Assert.Equal((false,DockEdge.Right,25,57,40),(s.AutoDock,s.DockEdge,s.DockAfterSeconds,s.DockPositionPercent,s.DockSizePercent));
        s.DockEdge=(DockEdge)99;s.DockPositionPercent=-7;s.DockSizePercent=250;s.DockAfterSeconds=0;
        SettingsStore.Normalize(s);
        Assert.Equal((DockEdge.Bottom,0,90,5),(s.DockEdge,s.DockPositionPercent,s.DockSizePercent,s.DockAfterSeconds));
    }
    string Png(string name,int width=16,int height=16)
    {
        var file=Path.Combine(root,"input",name);Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using var bitmap=new SKBitmap(width,height,SKColorType.Rgba8888,SKAlphaType.Premul);bitmap.Erase(new SKColor(40,90,200,100));
        using var image=SKImage.FromBitmap(bitmap);using var bytes=image.Encode(SKEncodedImageFormat.Png,100);using var stream=File.Create(file);bytes.SaveTo(stream);return file;
    }
    [Fact] public async Task ImportCopiesAlphaAndNaturallySortsAndSurvivesSourceDeletion()
    {
        var ten=Png("10.png",10);var one=Png("1.png",1);var two=Png("2.png",2);
        var result=await Service.ImportFramesAsync([ten,one,two],"Alpha");
        Assert.Equal(new[]{1,2,10},result.Frames["Idle"].Select(f=>f.Width));Assert.All(result.Frames["Idle"],f=>Assert.True(f.HasAlpha));
        var target=Path.Combine(result.Directory,result.Frames["Idle"][0].Path);Assert.Equal(File.ReadAllBytes(one),File.ReadAllBytes(target));
        Directory.Delete(Path.Combine(root,"input"),true);Assert.Equal(3,(await Service.LoadAsync(result.Directory)).Frames["Idle"].Count);
        Assert.Contains(result.Issues,i=>i.Message.Contains("Mixed canvas"));
    }
    [Fact] public async Task DuplicateImportsAreIndependentAndStaticImageWorks()
    {
        var file=Png("single.png");var a=await Service.ImportFramesAsync([file],"A");var b=await Service.ImportFramesAsync([file],"A");Assert.NotEqual(a.Manifest.Id,b.Manifest.Id);
        var player=new AnimationPlayer();player.Load(a.Manifest);player.Advance(TimeSpan.FromDays(1));Assert.Equal(0,player.FrameIndex);Assert.NotNull(player.FramePath);
    }
    [Fact] public async Task CorruptFrameIsReportedAndHealthyFrameRemains()
    {
        var good=Png("1.png");var bad=Path.Combine(root,"input","2.png");File.WriteAllText(bad,"bad PNG");
        var result=await Service.ImportFolderAsync(Path.GetDirectoryName(good)!);Assert.Single(result.Frames["Idle"]);Assert.Contains(result.Issues,i=>i.Path=="2.png");
        await Assert.ThrowsAsync<InvalidDataException>(()=>Service.ImportFramesAsync([bad],"Bad"));
    }
    [Fact] public async Task ReplaceAddDeleteAndRestartPreserveOrderSettingsAndSelection()
    {
        var a=await Service.ImportFramesAsync([Png("1.png")],"A");
        a=await Service.ReplaceActionAsync(a.Directory,"walk",[Png("2.png",20),Png("10.png",30)]);
        Assert.Equal(2,a.Manifest.Actions.Count);var walk=a.Manifest.Actions["Walk"];walk.Fps=24;walk.Loop=false;walk.Speed=1.5;walk.Frames.Reverse();
        await Service.SaveAsync(a.Directory,a.Manifest);
        var store=new SettingsStore(Path.Combine(root,"data"));store.Save(new(){PetDirectory=a.Directory});
        var restored=await Service.LoadAsync(store.Load().PetDirectory);Assert.Equal(24,restored.Manifest.Actions["Walk"].Fps);Assert.Equal(30,restored.Frames["Walk"][0].Width);
        var replaced=await Service.ReplaceActionAsync(a.Directory,"Idle",[Png("new.png",40)]);Assert.Equal(40,replaced.Frames["Idle"][0].Width);
        var removed=await Service.DeleteActionAsync(a.Directory,"Walk");Assert.Single(removed.Manifest.Actions);
        await Assert.ThrowsAsync<InvalidDataException>(()=>Service.DeleteActionAsync(a.Directory,"Idle"));Assert.Single((await Service.LoadAsync(a.Directory)).Manifest.Actions);
    }
    [Fact] public async Task DirectoryManifestAndZipImportAndLegacyDefaults()
    {
        var file=Png("idle/10.png");Png("idle/2.png");
        File.WriteAllText(Path.Combine(root,"input","pet.json"),"""{"name":"Legacy","defaultFps":12,"actions":{"idle":{"frameDirectory":"idle"}}}""");
        var zip=Path.Combine(root,"pet.zip");ZipFile.CreateFromDirectory(Path.Combine(root,"input"),zip);
        var result=await Service.ImportZipAsync(zip);Assert.Equal(2,result.Manifest.SchemaVersion);Assert.Equal(12,result.Manifest.Actions["Idle"].Fps);Assert.Equal(2,result.Frames["Idle"].Count);
    }
    [Fact] public async Task ZipTraversalAndInvalidManifestRejectedWithoutPartialPet()
    {
        Png("a.png");var zip=Path.Combine(root,"bad.zip");using(var archive=ZipFile.Open(zip,ZipArchiveMode.Create)){using var writer=new StreamWriter(archive.CreateEntry("../escape.png").Open());writer.Write("bad");}
        await Assert.ThrowsAsync<InvalidDataException>(()=>Service.ImportZipAsync(zip));Assert.Empty(await Service.ListAsync());
        File.WriteAllText(Path.Combine(root,"input","pet.json"),"""{"schemaVersion":999,"actions":{"Idle":{"frames":["a.png"]}}}""");
        await Assert.ThrowsAsync<InvalidDataException>(()=>Service.ImportFolderAsync(Path.Combine(root,"input")));Assert.Empty(await Service.ListAsync());
    }
    [Fact]
    public async Task LegacyStatesMigratesWithoutRewritingSource()
    {
        Png("iDLE/10.png",10);Png("iDLE/2.png",2);Png("iDLE/1.png",1);Png("WORKING/0001.png");
        var source=Path.Combine(root,"input");
        var manifest=Path.Combine(source,"pet.json");
        const string legacy="""
        {"name":"Legacy PNG","canvasSize":[512,384],"anchor":"bottom_center",
         "defaultScale":0.8,"defaultFps":11,"offset":{"x":-4,"y":9},
         "states":{"idle":{"frames":3,"fps":18,"loop":false,"offsetX":6},"working":{"frames":1}}}
        """;
        File.WriteAllText(manifest,legacy);
        var result=await Service.ImportFolderAsync(source);
        Assert.Equal(legacy,File.ReadAllText(manifest));
        Assert.Equal(2,result.Manifest.SchemaVersion);
        Assert.Equal(512,result.Manifest.Width);Assert.Equal(384,result.Manifest.Height);
        Assert.Equal(.8,result.Manifest.DefaultScale);Assert.Equal(1,result.Manifest.AnchorY);
        Assert.Equal(-4,result.Manifest.OffsetX);Assert.Equal(9,result.Manifest.OffsetY);
        var idle=result.Manifest.Actions["Idle"];
        Assert.Equal(18,idle.Fps);Assert.False(idle.Loop);Assert.Equal(6,idle.OffsetX);
        Assert.Equal(11,result.Manifest.Actions["Working"].Fps);
        Assert.Equal(new[]{1,2,10},result.Frames["Idle"].Select(f=>f.Width));
        var reloaded=await Service.LoadAsync(result.Directory);
        Assert.Equal(1,reloaded.Manifest.AnchorY);
    }
    [Fact]
    public async Task LegacyCountMismatchExplainsActionAndLeavesLibraryUntouched()
    {
        Png("idle/1.png");
        var source=Path.Combine(root,"input");
        File.WriteAllText(Path.Combine(source,"pet.json"),"""{"canvasSize":512,"states":{"idle":{"frames":2}}}""");
        var error=await Assert.ThrowsAsync<InvalidDataException>(()=>Service.ImportFolderAsync(source));
        Assert.Contains("idle: expected 2 PNG frames, found 1",error.Message);
        Assert.Empty(await Service.ListAsync());
    }
    static PetManifest Character()=>new(){Actions=new(StringComparer.OrdinalIgnoreCase){["Idle"]=new(){Frames=["1","2","3"],Fps=10,Priority=0},["Working"]=new(){Frames=["w1","w2"],Fps=10,Priority=40},["Interaction"]=new(){Frames=["i1","i2"],Fps=10,Priority=60},["Warning"]=new(){Frames=["x"],Priority=100}}};
    [Fact] public void PlaybackFpsSpeedPauseSeekLoopAndSingleShot()
    {
        var m=Character();var p=new AnimationPlayer();p.Load(m);p.Advance(TimeSpan.FromMilliseconds(100));Assert.Equal(1,p.FrameIndex);
        p.Pause();p.Advance(TimeSpan.FromSeconds(1));Assert.Equal(1,p.FrameIndex);p.Resume();m.Actions["Idle"].Fps=20;p.Advance(TimeSpan.FromMilliseconds(50));Assert.Equal(2,p.FrameIndex);
        p.Advance(TimeSpan.FromMilliseconds(50));Assert.Equal(0,p.FrameIndex);m.Actions["Idle"].Loop=false;p.Advance(TimeSpan.FromSeconds(1));Assert.Equal(2,p.FrameIndex);
        p.Restart();p.Speed=2;p.Advance(TimeSpan.FromMilliseconds(25));Assert.Equal(1,p.FrameIndex);p.Seek(100);Assert.True(p.IsPaused);Assert.Equal(2,p.FrameIndex);
    }
    [Fact] public void TransientReturnsPreviousStatePriorityFallbackAndCharacterSwitch()
    {
        var p=new AnimationPlayer();p.Load(Character());p.SetPersistent("Working");Assert.True(p.Trigger("Interaction"));p.Advance(TimeSpan.FromSeconds(.2));Assert.Equal("Working",p.Action);
        p.SetPersistent("Warning");Assert.False(p.Trigger("Interaction"));Assert.Equal("Warning",p.Action);p.SetPersistent("Sleep");Assert.Equal("Idle",p.Action);
        p.Load(new(){Actions=new(){["Idle"]=new(){Frames=["new"]}}});Assert.Equal("new",p.FramePath);Assert.Equal(0,p.FrameIndex);
    }
    [Fact]
    public void RenderCadenceLeavesHeadroomWithoutExceedingCap()
    {
        var player=new AnimationPlayer();
        var character=Character();
        character.Actions["Idle"].Fps=8;
        player.Load(character);
        Assert.Equal(TimeSpan.FromMilliseconds(100),player.RenderInterval(30));
        Assert.Equal(TimeSpan.FromMilliseconds(125),player.RenderInterval(8));
        player.Select("Warning");
        Assert.Equal(TimeSpan.FromMilliseconds(250),player.RenderInterval(30));
    }
    [Fact] public void NaturalSortingHandlesLargeNumbersWithoutOverflow()=>Assert.Equal(new[]{"1.png","2.png","10.png","100000000000000000000.png"},new[]{"10.png","100000000000000000000.png","2.png","1.png"}.Order(NaturalFileComparer.Instance));
    [Fact] public async Task BrokenLibraryEntryDoesNotHideHealthyCharacters()
    {
        await Service.ImportFramesAsync([Png("a.png")],"Good");var broken=Path.Combine(root,"data","pets","broken");Directory.CreateDirectory(broken);File.WriteAllText(Path.Combine(broken,"pet.json"),"""{"schemaVersion":9}""");
        Assert.Single(await Service.ListAsync());
    }
    [Theory][InlineData(1,4096)][InlineData(256,4096)][InlineData(4096,1)][InlineData(512,512)]
    public void PreviewDecodeBoundsBothEdgesAndRetainsTransparency(int width,int height)
    {
        using var pixels=PngPreviewDecoder.Decode(Png("tall.png",width,height));Assert.InRange(pixels.Width,1,256);Assert.InRange(pixels.Height,1,256);Assert.InRange(pixels.GetPixel(0,0).Alpha,90,110);
    }
    [Fact] public async Task FailedReplacementAndInvalidSettingsKeepPreviousFiles()
    {
        var resource=await Service.ImportFramesAsync([Png("a.png")],"Good");var before=File.ReadAllText(Path.Combine(resource.Directory,"pet.json"));
        var bad=Path.Combine(root,"input","broken.png");File.WriteAllText(bad,"bad");await Assert.ThrowsAsync<InvalidDataException>(()=>Service.ReplaceActionAsync(resource.Directory,"Idle",[bad]));
        resource.Manifest.Actions["Idle"].Fps=0;await Assert.ThrowsAsync<InvalidDataException>(()=>Service.SaveAsync(resource.Directory,resource.Manifest));Assert.Equal(before,File.ReadAllText(Path.Combine(resource.Directory,"pet.json")));
    }
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}
}
